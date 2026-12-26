using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Bostin;
namespace ColleyGate.Game;

public enum Surf : byte { Grass, Road, Pave, Drive, Yard, Path, Water, Wood, Field, Rail }

public sealed class Edge
{
    public int a { get; set; } public int b { get; set; } public float[][] p { get; set; } = []; public float w { get; set; } public string c { get; set; } = ""; public string n { get; set; } = "";
    public int o { get; set; } public float s { get; set; } public float v { get; set; } public string k { get; set; } = "";
    public Vector2[] Pts = []; public float Len; public int Rank; public bool Drivable;
}
public sealed class Building
{
    public float[] u { get; set; } = []; public float[] o { get; set; } = []; /* a row of homes: where it divides along its front, and each front door */ public float[][] p { get; set; } = []; public string k { get; set; } = ""; public int f { get; set; } public float e { get; set; } public int[] w { get; set; } = []; public int d { get; set; }
    public float[][] r { get; set; } = []; public float[]? t { get; set; } public JsonElement[][]? s { get; set; } public (string name, int edge)[] Signs = []; public int j { get; set; }
    /// Measured from LIDAR where present: main eaves height and the top of each wall, metres above sea level.
    public float? y { get; set; } public float[]? h { get; set; }
}
/// A real shopfront. Anything null is not known and gets made up.
public sealed class Look { public int? fascia { get; set; } public int? text { get; set; } public string? label { get; set; } public int? front { get; set; } public string? door { get; set; } public bool? shutter { get; set; } public bool? awning { get; set; } public bool? hanging { get; set; } public string? upper { get; set; } public int? upperColour { get; set; } public int? windows { get; set; } }
public sealed class MapJson
{
    public Dictionary<string, Look> look { get; set; } = new();
    public float[][] nodes { get; set; } = []; public Edge[] edges { get; set; } = []; public Building[] buildings { get; set; } = []; public float[][] trees { get; set; } = [];
    public Dictionary<string, float[][]> infra { get; set; } = new(); public float[][] walls { get; set; } = []; public float[][] paths { get; set; } = []; public float[][] parked { get; set; } = []; public float[][][] rail { get; set; } = [];
}
/// Owner is the building a wall belongs to, or -1.
public readonly struct Seg(Vector2 a, Vector2 b, float top, int owner = -1) { public readonly Vector2 A = a, B = b; public readonly float Top = top; public readonly int Owner = owner; }

/// Terrain, surfaces, road graph and static collision for the whole of Colley Gate.
public sealed partial class Map
{
    public readonly MapJson J; public readonly Vector2[] Nodes; public readonly Edge[] Edges; public readonly List<int>[] At;
    public float HX, HZ; readonly float[] h; readonly int gw, gh; readonly float step; public readonly float[] Far; public readonly int FarN; public readonly float FarHalf, FarStep;
    public readonly byte[] Surface; public readonly int SW, SH; public const float Kerb = .1f;
    readonly Dictionary<int, List<Seg>> segs = new(); readonly Dictionary<int, List<Vector3>> posts = new(); const float Cell = 8;

    /// How many pieces a garden wall or fence breaks into.
    public static int Panels(float kind, float len) => Math.Max(1, (int)(len / (kind == 3 ? 3.8f : 2.5f)));
    public Map()
    {
        Assets.Register(typeof(Map).Assembly);
        var b = Assets.Bytes("terrain.bin.gz"); var hd = MemoryMarshal.Cast<byte, int>(b.AsSpan(0, 20)); gw = hd[0]; gh = hd[1]; HX = hd[2]; HZ = hd[3]; step = hd[4];
        h = MemoryMarshal.Cast<byte, float>(b.AsSpan(20, gw * gh * 4)).ToArray(); int o = 20 + gw * gh * 4; hd = MemoryMarshal.Cast<byte, int>(b.AsSpan(o, 20)); FarN = hd[0]; FarHalf = hd[2]; FarStep = hd[4];
        Far = MemoryMarshal.Cast<byte, float>(b.AsSpan(o + 20)).ToArray(); var s = Assets.Bytes("surface.bin.gz"); SW = BitConverter.ToInt32(s, 0); SH = BitConverter.ToInt32(s, 4); Surface = s[8..];
        J = JsonSerializer.Deserialize<MapJson>(Assets.Bytes("map.json.gz"))!; Nodes = J.nodes.Select(n => new Vector2(n[0], n[1])).ToArray(); Edges = J.edges; At = Nodes.Select(_ => new List<int>()).ToArray();
        string[] rank = ["trunk", "primary", "secondary", "tertiary", "unclassified", "living_street", "residential"];
        for (int i = 0; i < Edges.Length; i++)
        {
            var e = Edges[i]; e.Pts = e.p.Select(q => new Vector2(q[0], q[1])).ToArray(); for (int k = 1; k < e.Pts.Length; k++) e.Len += Vector2.Distance(e.Pts[k - 1], e.Pts[k]);
            e.Rank = Array.IndexOf(rank, e.c); e.Drivable = e.Rank >= 0; if (e.Rank < 0) e.Rank = 9; if (e.Rank == 5) e.Rank = 6; At[e.a].Add(i); At[e.b].Add(i);
        }
        foreach (var q in J.buildings) if (q.s != null) q.Signs = q.s.Select(x => (x[0].GetString()!, x[1].GetInt32())).ToArray(); foreach (var (n, i) in Sim.Units) if (J.buildings[i] is { Signs.Length: 0, d: >= 0 } u) u.Signs = [(n, u.d)]; ShopNames.Fill(J.buildings);
        for (int k = 0; k < J.buildings.Length; k++) { var q = J.buildings[k]; for (int i = 0; i < q.p.Length; i++) AddSeg(new(V(q.p[i]), V(q.p[(i + 1) % q.p.Length]), 99, k)); }
        foreach (var w in J.walls)
        { // in panels, so that a car can go through one of them
            Vector2 a = new(w[0], w[1]), c = new(w[2], w[3]); float top = w[4] == 0 ? .8f : w[4] == 3 ? 1.75f : 1.2f, L = Vector2.Distance(a, c); if (L < .6f) { AddSeg(new(a, c, top)); continue; } int n = Panels(w[4], L); for (int i = 0; i < n; i++) { Vector2 p = Vector2.Lerp(a, c, (float)i / n), q = Vector2.Lerp(a, c, (i + 1f) / n); Fix(w[4] == 1 ? Fixed.Hedge : w[4] == 3 ? Fixed.Fence : Fixed.Wall, (p + q) / 2, 0, top, new Seg(p, q, top)); }
        }
        foreach (var t in J.trees) AddPost(new(t[0], t[1]), .22f * t[2]);
    }
    // Editor-placed scenery can change while the game runs, so it is kept apart from the baked map.
    readonly Dictionary<int, List<Seg>> propSegs = new(); readonly Dictionary<int, List<Vector3>> propPosts = new();
    public void SetProps(IEnumerable<Seg> walls, IEnumerable<Vector3> round) { propSegs.Clear(); propPosts.Clear(); foreach (var s in walls) Add(propSegs, s); foreach (var p in round) Add(propPosts, new(p.X, p.Y), p.Z); }
    public static Vector2 V(float[] a) => new(a[0], a[1]);
    static int Key(int x, int z) => x * 4096 + z;
    public void AddSeg(Seg s) => Add(segs, s);
    static void Add(Dictionary<int, List<Seg>> segs, Seg s)
    {
        // every cell the wall passes through, however briefly: clip the wall to each cell it might touch
        Vector2 lo = Vector2.Min(s.A, s.B), hi = Vector2.Max(s.A, s.B), d = s.B - s.A; for (int x = (int)MathF.Floor((lo.X - .01f) / Cell); x <= (int)MathF.Floor((hi.X + .01f) / Cell); x++) for (int z = (int)MathF.Floor((lo.Y - .01f) / Cell); z <= (int)MathF.Floor((hi.Y + .01f) / Cell); z++)
        {
            float t0 = 0, t1 = 1; void Clip(float a, float v, float c) { float n = c - .01f - a, f = c + Cell + .01f - a; if (MathF.Abs(v) < 1e-6f) { if (n > 0 || f < 0) t1 = -1; return; } n /= v; f /= v; t0 = MathF.Max(t0, MathF.Min(n, f)); t1 = MathF.Min(t1, MathF.Max(n, f)); }
            Clip(s.A.X, d.X, x * Cell); Clip(s.A.Y, d.Y, z * Cell); if (t0 > t1) continue; int k = Key(x, z); if (!segs.TryGetValue(k, out var l)) segs[k] = l = new(); l.Add(s);
        }
    }
    public void AddPost(Vector2 p, float r) => Add(posts, p, r);
    static void Add(Dictionary<int, List<Vector3>> posts, Vector2 p, float r) { int k = Key((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell)); if (!posts.TryGetValue(k, out var l)) posts[k] = l = new(); l.Add(new(p, r)); }

    static float Sample(float[] h, int w, int hh, float fx, float fz)
    { fx = M.Clamp(fx, 0, w - 1.001f); fz = M.Clamp(fz, 0, hh - 1.001f); int x = (int)fx, z = (int)fz; fx -= x; fz -= z; int i = z * w + x; return M.Lerp(M.Lerp(h[i], h[i + 1], fx), M.Lerp(h[i + w], h[i + w + 1], fx), fz); }
    public float Terrain(float x, float z) => Sample(h, gw, gh, (x + HX) / step, (z + HZ) / step);
    public float FarHeight(float x, float z) => Sample(Far, FarN, FarN, (x + FarHalf) / FarStep, (z + FarHalf) / FarStep);
    public Surf SurfaceAt(Vector2 p) { int x = (int)((p.X + HX) * 2), z = (int)((p.Y + HZ) * 2); return x < 0 || z < 0 || x >= SW || z >= SH ? Surf.Grass : (Surf)Surface[z * SW + x]; }
    public float Ground(Vector2 p) => Terrain(p.X, p.Y) + (SurfaceAt(p) == Surf.Road ? 0 : Kerb);
    public Vector2 Gradient(Vector2 p) => new((Terrain(p.X + 2, p.Y) - Terrain(p.X - 2, p.Y)) / 4, (Terrain(p.X, p.Y + 2) - Terrain(p.X, p.Y - 2)) / 4);
    public Vector3 On(Vector2 p, float up = 0) => new(p.X, Terrain(p.X, p.Y) + up, p.Y);

    /// Pushes a circle out of walls and posts. Returns the summed push; `clear` ignores obstacles lower than that height.
    public Vector2 Push(Vector2 c, float r, float clear = 0, int skip = -2)
    {
        var sum = Vector2.Zero; int x0 = (int)MathF.Floor((c.X - r) / Cell), x1 = (int)MathF.Floor((c.X + r) / Cell), z0 = (int)MathF.Floor((c.Y - r) / Cell), z1 = (int)MathF.Floor((c.Y + r) / Cell);
        for (int layer = 0; layer < (propSegs.Count + propPosts.Count > 0 ? 2 : 1); layer++) for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
        {
            var segs = layer == 0 ? this.segs : propSegs; var posts = layer == 0 ? this.posts : propPosts; if (segs.TryGetValue(Key(x, z), out var l)) foreach (var s in l)
            {
                if (s.Top <= clear || s.Owner == skip) continue; var ab = s.B - s.A; float t = M.Clamp(Vector2.Dot(c - s.A, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0, 1); var d = c - (s.A + ab * t); float q = d.LengthSquared();
                if (q >= r * r || q < 1e-9f) continue; q = MathF.Sqrt(q); var m = d / q * (r - q); c += m; sum += m;
            }
            if (posts.TryGetValue(Key(x, z), out var ps)) foreach (var s in ps) { var d = c - new Vector2(s.X, s.Y); float q = d.Length(), rr = r + s.Z; if (q >= rr || q < 1e-5f) continue; var m = d / q * (rr - q); c += m; sum += m; }
        }
        var e = new Vector2(M.Clamp(c.X, -HX + 6, HX - 6), M.Clamp(c.Y, -HZ + 6, HZ - 6)); return sum + e - c;
    }
    public bool Blocked(Vector2 a, Vector2 b) // line of sight against tall walls
    {
        int n = (int)(Vector2.Distance(a, b) / 2) + 1;
        for (int i = 0; i <= n; i++) { var p = Vector2.Lerp(a, b, (float)i / n); if (!segs.TryGetValue(Key((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell)), out var l)) continue;
            foreach (var s in l) if (s.Top > 5) { float d1 = M.Cross(b - a, s.A - a), d2 = M.Cross(b - a, s.B - a), d3 = M.Cross(s.B - s.A, a - s.A), d4 = M.Cross(s.B - s.A, b - s.A); if (d1 * d2 < 0 && d3 * d4 < 0) return true; } }
        return false;
    }
    /// How far a shot travels before the ground, a wall or a tree stops it.
    public float Ray(Vector3 o, Vector3 d, float max)
    {
        float best = max; for (float s = 1; s < best; s += 1) if (o.Y + d.Y * s < Terrain(o.X + d.X * s, o.Z + d.Z * s)) { float lo = s - 1, hi = s; for (int i = 0; i < 8; i++) { float m = (lo + hi) / 2; if (o.Y + d.Y * m < Terrain(o.X + d.X * m, o.Z + d.Z * m)) hi = m; else lo = m; } best = hi; break; }
        var a = new Vector2(o.X, o.Z); var v = new Vector2(d.X, d.Z); int last = int.MinValue; for (float s = 0; s <= best; s += .8f)
        {
            var p = a + v * s; int k = Key((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell)); if (k == last) continue; last = k;
            foreach (var g in new[] { segs, propSegs }) if (g.TryGetValue(k, out var l)) foreach (var w in l) { var e = w.B - w.A; float den = M.Cross(v, e); if (MathF.Abs(den) < 1e-7f) continue; float t = M.Cross(w.A - a, e) / den, u = M.Cross(w.A - a, v) / den; if (t <= 0 || t >= best || u < 0 || u > 1) continue; var hit = a + v * t; if (o.Y + d.Y * t < Terrain(hit.X, hit.Y) + MathF.Min(w.Top, 7)) best = t; }
            if (posts.TryGetValue(k, out var ps)) foreach (var q in ps) { var c = new Vector2(q.X, q.Y) - a; float t = Vector2.Dot(c, v) / MathF.Max(v.LengthSquared(), 1e-6f); if (t > 0 && t < best && (c - v * t).Length() < q.Z && o.Y + d.Y * t < Terrain(q.X, q.Y) + 4) best = t; }
        }
        return best;
    }
    public string StreetAt(Vector2 p, out float dist)
    {
        string best = ""; dist = 1e9f;
        foreach (var e in Edges) { if (e.n == "") continue; for (int i = 1; i < e.Pts.Length; i++) { var a = e.Pts[i - 1]; var ab = e.Pts[i] - a; float t = M.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0, 1); float d = Vector2.Distance(p, a + ab * t) - e.w * .4f; if (d < dist) { dist = d; best = e.n; } } }
        return best;
    }
    public (Vector2 at, Vector2 dir)? FindSign(string name) { foreach (var b in J.buildings) foreach (var g in b.Signs.Where(g => g.name == name && g.edge >= 0)) { var on = b.Signs.Where(x => x.edge == g.edge).ToList(); var a = V(b.p[g.edge]); var c = V(b.p[(g.edge + 1) % b.p.Length]); var d = M.Norm(c - a); return (Vector2.Lerp(a, c, (on.IndexOf(g) + .5f) / Math.Max(on.Count, (int)MathF.Round(Vector2.Distance(a, c) / 7f))), new(-d.Y, d.X)); } return null; }
}

/// A walkable/drivable polyline with arc-length lookup.
public sealed class Path
{
    public readonly Vector2[] P; readonly float[] s; public readonly float Len; public int Node = -1, Edge = -1, To; public bool Fwd; public float Limit = 13.4f;
    public Path(IEnumerable<Vector2> pts)
    {
        var l = new List<Vector2>(); foreach (var p in pts) if (l.Count == 0 || Vector2.DistanceSquared(l[^1], p) > 1e-4f) l.Add(p); if (l.Count == 1) l.Add(l[0] + new Vector2(.02f, 0));
        P = l.ToArray(); s = new float[P.Length]; for (int i = 1; i < P.Length; i++) s[i] = s[i - 1] + Vector2.Distance(P[i - 1], P[i]); Len = s[^1];
    }
    public Vector2 Pos(float d, out Vector2 dir)
    { int i = Array.BinarySearch(s, d); if (i < 0) i = ~i; i = Math.Clamp(i, 1, P.Length - 1); dir = M.Norm(P[i] - P[i - 1]); return P[i - 1] + dir * (d - s[i - 1]); }
    /// Sub-range [a,b] shifted `left` metres to the left of travel, mitred at bends.
    public static Path Offset(Vector2[] src, float left, float a, float b)
    {
        var q = new Path(src); b = MathF.Max(b, a + .05f); var pts = new List<Vector2> { q.Pos(a, out _) }; for (int i = 1; i < q.P.Length - 1; i++) if (q.s[i] > a + .05f && q.s[i] < b - .05f) pts.Add(q.P[i]); pts.Add(q.Pos(b, out _));
        var o = new Vector2[pts.Count];
        for (int i = 0; i < o.Length; i++) { var d0 = i > 0 ? M.Norm(pts[i] - pts[i - 1]) : M.Norm(pts[1] - pts[0]); var d1 = i < o.Length - 1 ? M.Norm(pts[i + 1] - pts[i]) : d0; var m = M.Norm(d0 + d1); o[i] = pts[i] - M.RightOf(m) * left / MathF.Max(Vector2.Dot(m, d0), .5f); }
        return new Path(o);
    }
}

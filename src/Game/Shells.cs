using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

public enum Hole { Window, Glass, Door, Roller }
/// A hole in an outside wall: a window or a door. S runs along the wall, Y is above sea level.
public sealed class Opening { public int Edge; public float S0, S1, Y0, Y1, Floor; public Hole Kind; public uint Colour; public bool IsDoor => Kind >= Hole.Door; public float Mid => (S0 + S1) / 2; public float Width => S1 - S0; }
/// What the inside of a building needs to know about its outside.
public sealed class Shell
{
    public int Id; public Building B = null!; public Vector2[] P = []; public float Floor, Storey, Eave; public readonly List<Opening> Holes = new(); public readonly List<(int edge, float s)> Cuts = new();
    /// Set by hand-made buildings: who is in each unit, left to right along the cut wall, and whether the place stands empty.
    public string[]? Names; public bool Derelict;
    public Vector2 Dir(int e) => M.Norm(P[(e + 1) % P.Length] - P[e]); public Vector2 Out(int e) { var d = Dir(e); return new(-d.Y, d.X); } public Vector2 At(int e, float s) => P[e] + Dir(e) * s; public float Len(int e) => Vector2.Distance(P[e], P[(e + 1) % P.Length]);
}
public readonly record struct DoorRef(Shell Shell, Opening Door, Vector2 At, Vector2 Out);

public sealed partial class World
{
    public readonly List<Shell> Shells = new(); readonly Dictionary<(int, int), List<DoorRef>> doorGrid = new(); readonly Dictionary<(int, int), List<Shell>> shellGrid = new(); Shell shell = null!;
    public int AddedDoors; public readonly List<Shell> Doorless = new(); const float DoorCell = 12;
    static (int, int) DK(Vector2 p) => ((int)MathF.Floor(p.X / DoorCell), (int)MathF.Floor(p.Y / DoorCell));
    void Rec(int edge, float s0, float s1, float y0, float y1, Hole k, uint col = 0, float floor = 0) { if (s1 - s0 > .2f && y1 - y0 > .2f) shell.Holes.Add(new() { Edge = edge, S0 = s0, S1 = s1, Y0 = y0, Y1 = y1, Kind = k, Colour = col, Floor = floor }); }
    void Outside(Building b, int id)
    {
        shell = new() { Id = id, B = b, P = b.p.Select(Map.V).ToArray() }; Shells.Add(shell); Build(b); Vector2 lo = new(1e9f), hi = new(-1e9f); foreach (var p in shell.P) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
        var (x0, z0) = DK(lo); var (x1, z1) = DK(hi); for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { if (!shellGrid.TryGetValue((x, z), out var l)) shellGrid[(x, z)] = l = new(); l.Add(shell); }
    }
    public static bool Within(Vector2[] P, Vector2 p) { bool c = false; for (int i = 0, j = P.Length - 1; i < P.Length; j = i++) if (P[i].Y > p.Y != P[j].Y > p.Y && p.X < (P[j].X - P[i].X) * (p.Y - P[i].Y) / (P[j].Y - P[i].Y) + P[i].X) c = !c; return c; }
    public Shell? ShellAt(Vector2 p) => shellGrid.TryGetValue(DK(p), out var l) ? l.Find(s => Within(s.P, p)) : null;
    /// Is there room for a person to stand outside this spot on a wall?
    public bool Clear(Shell s, int edge, float at) { var p = s.At(edge, at) + s.Out(edge) * .62f; return MathF.Abs(p.X) < map.HX - 7 && MathF.Abs(p.Y) < map.HZ - 7 && map.Push(p, .3f) == Vector2.Zero && ShellAt(p) == null && !Tight(s, edge, at) && map.Push(s.At(edge, at) + s.Out(edge) * .3f, .26f, 0, s.Id) == Vector2.Zero && map.Push(s.At(edge, at) + s.Out(edge) * .04f, .26f, 0, s.Id) == Vector2.Zero; }
    /// Does another wall of the same building stand in the doorway?
    static bool Tight(Shell s, int edge, float at) { foreach (float t in new[] { -.2f, 0, .2f }) { var p = s.At(edge, at) + s.Out(edge) * t; for (int j = 0; j < s.P.Length; j++) { if (j == edge) continue; Vector2 a = s.P[j], ab = s.P[(j + 1) % s.P.Length] - a; if (Vector2.Distance(p, a + ab * M.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0, 1)) < .28f) return true; } } return false; }
    /// Every building, and every shop within one, gets a door that can be reached. The map only says where some of them are.
    void Doors()
    {
        foreach (var s in Shells)
        {
            bool ok = s.Holes.Any(h => h.IsDoor && Clear(s, h.Edge, h.Mid)); if (!s.Holes.Any(h => h.IsDoor && Clear(s, h.Edge, h.Mid) && Level(s, h.Edge, h.Mid)) && !AddDoor(s, true) && !ok && !AddDoor(s, false)) Doorless.Add(s);
            foreach (var h in s.Holes) { if (!h.IsDoor) continue; var at = s.At(h.Edge, h.Mid); var k = DK(at); if (!doorGrid.TryGetValue(k, out var l)) doorGrid[k] = l = new(); l.Add(new(s, h, at, s.Out(h.Edge))); Steps(s, h); }
        }
    }
    /// The ground outside is close enough to the floor inside for a few steps to do.
    bool Level(Shell s, int e, float at) => s.Floor - map.Ground(s.At(e, at) + s.Out(e) * .6f) is > -.6f and < 1.3f;
    bool AddDoor(Shell s, bool level)
    {
        const float w = .92f; int n = s.P.Length; foreach (int e in Enumerable.Range(0, n).OrderByDescending(i => (i == s.B.d ? 1000 : 0) + s.Len(i)))
        {
            float L = s.Len(e); if (L < w + .3f) continue; for (int k = 0; k <= (int)((L - w - .3f) / .4f); k++)
            {
                float a = .15f + k * .4f, y = s.Floor; if (s.Holes.Any(h => h.Edge == e && h.Y0 < y + 2.15f && h.S0 < a + w + .12f && h.S1 > a - .12f) || !Clear(s, e, a + w / 2) || level && !Level(s, e, a + w / 2)) continue;
                var d3 = V3(s.Dir(e), 0); var o3 = V3(s.Out(e), 0); Vector3 On(float q, float yy, float t) => V3(s.At(e, q), yy) + o3 * t; var det = At(s.At(e, a)).Detail; uint col = M.Hex(Doors0[s.Id % Doors0.Length], .3f);
                det.Quad(On(a, y - .03f, .04f), On(a + w, y - .03f, .04f), On(a + w, y + 2.03f, .04f), On(a, y + 2.03f, .04f), col, Mat.Door, default, Vector2.One); foreach (float q in new[] { a - .05f, a + w + .05f }) det.Box(On(q, y + 1.02f, .03f), s.Dir(e), .05f, 1.05f, .05f, M.Hex(0xe8e6df), Mat.Plain); det.Box(On(a + w / 2, y + 2.08f, .03f), s.Dir(e), w / 2 + .1f, .05f, .05f, M.Hex(0xe8e6df), Mat.Plain);
                shell = s; Rec(e, a, a + w, y, y + 2.03f, Hole.Door, col, y); AddedDoors++; return true;
            }
        }
        return false;
    }

    /// Height a person stands at on the steps up to a door, or null when not on them.
    public static float? StepHeight(DoorRef d, Vector2 p, float ground) { var q = p - d.At; float t = Vector2.Dot(q, d.Out), u = MathF.Abs(Vector2.Dot(q, new(d.Out.Y, -d.Out.X))); if (u > d.Door.Width / 2 + .2f || t < -.4f) return null; float y = d.Door.Floor - MathF.Max(0, t - .3f) * .72f; return y > ground ? y : null; }
    void Steps(Shell s, Opening h)
    {
        var at = s.At(h.Edge, h.Mid); var o = s.Out(h.Edge); float g = map.Ground(at + o * .5f), up = h.Floor - g; if (up < .24f || h.Kind == Hole.Roller) return; var b = At(at).Solid; uint c = M.Hex(0x9b9890);
        for (int k = 0; k < 45; k++) { float t0 = k == 0 ? 0 : .3f + (k - 1) * .25f, t1 = .3f + k * .25f, y = h.Floor - .02f - k * .18f; var m = at + o * (t0 + t1) / 2; float gy = map.Ground(m); if (y < gy + .02f) break; b.Box(V3(m, (y + gy - .3f) / 2), s.Dir(h.Edge), h.Width / 2 + .2f, (y - gy + .3f) / 2, (t1 - t0) / 2, c, Mat.Plain); }
    }
    public DoorRef? NearDoor(Vector2 p, float y, float reach = 1.7f)
    {
        DoorRef? best = null; float bd = reach; var (x, z) = DK(p); for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (doorGrid.TryGetValue((x + i, z + k), out var l)) foreach (var d in l)
        { var q = p - d.At; float t = Vector2.Dot(q, d.Out); if (t < -.1f || MathF.Abs(y - d.Door.Floor) > 2.6f) continue; float u = MathF.Max(0, MathF.Abs(Vector2.Dot(q, new(d.Out.Y, -d.Out.X))) - d.Door.Width / 2 + .3f), r = MathF.Sqrt(t * t + u * u); if (r < bd) { bd = r; best = d; } }
        return best;
    }
    public float GroundAt(Vector2 p) => map.Ground(p); public IEnumerable<DoorRef> AllDoorsOf(Shell s) => s.Holes.Where(h => h.IsDoor).Select(h => new DoorRef(s, h, s.At(h.Edge, h.Mid), s.Out(h.Edge)));
    public IEnumerable<DoorRef> AllDoors => doorGrid.Values.SelectMany(l => l);
}

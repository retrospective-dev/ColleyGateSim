using System.Numerics;
using OpenTK.Graphics.OpenGL4;
using System.Runtime.InteropServices;
using Bostin;
namespace ColleyGate.Game;

/// Builds and draws the static town: ground, buildings, street furniture, trees and the distant hills.
public sealed partial class World : IStage
{
    public float Height(float x, float z) => map.Ground(new(x, z)); public Vector3 Home => map.On(new(0, 12));
    const int Tile = 80;
    sealed class Chunk { public Vector3 Half; public int Query; public bool Asked; public MeshBuilder Ground = new(), Solid = new(), Detail = new(), Near = new(), Far = new() { Rough = true }; public Mesh? Mesh; public int NG, NS, ND, NN, NF, VS, VD; public Vector3 C; public float R; public List<int> Trees = new(); }
    readonly Map map; readonly Font font; readonly Chunk[] chunks; readonly int nx, nz; Mesh? far; InstancedMesh[][]? trees;
    public readonly List<(Vector3 at, Fixture post)> Lamps = new(); public readonly List<(Vector3 pos, Vector2 dir, int node, Fixture post)> Signals = new(); public readonly HashSet<int> SignalNodes = new(); public int DrawnChunks, DrawnTrees; public Action<string>? Mark; public long DrawnTris;
    public World(Map m, Font f)
    {
        map = m; font = f; nx = (int)(m.HX * 2) / Tile; nz = (int)(m.HZ * 2) / Tile; chunks = new Chunk[nx * nz]; for (int i = 0; i < chunks.Length; i++) chunks[i] = new();
        Ground(); FindSignals(); for (int i = 0; i < m.J.buildings.Length; i++) Outside(m.J.buildings[i], i);
        Roads(); Rails(); Furniture(); for (int i = 0; i < m.J.trees.Length; i++) At(Map.V(m.J.trees[i])).Trees.Add(i); Doors();
    }
    Chunk At(Vector2 p) => chunks[Math.Clamp((int)((p.X + map.HX) / Tile), 0, nx - 1) * nz + Math.Clamp((int)((p.Y + map.HZ) / Tile), 0, nz - 1)];
    static float Area2(Vector2[] P) { float s = 0; for (int i = 0; i < P.Length; i++) { var a = P[i]; var b = P[(i + 1) % P.Length]; s += a.X * b.Y - a.Y * b.X; } return s; }
    static Vector3 V3(Vector2 p, float y) => new(p.X, y, p.Y);

    // ------------------------------------------------------------ ground
    static readonly Mat[] SurfMat = [Mat.Grass, Mat.Asphalt, Mat.Paving, Mat.Blocks, Mat.Yard, Mat.Yard, Mat.Water, Mat.Woodland, Mat.Field, Mat.Ballast];
    void Ground()
    {
        var b = Assets.Bytes("ground.bin.gz"); int o = 0; int I() { int v = BitConverter.ToInt32(b, o); o += 4; return v; } I(); I();
        while (o < b.Length)
        {
            int ix = I(), iz = I(), nt = I(), nk = I(); var g = chunks[ix * nz + iz].Ground;
            for (int t = 0; t < nt; t++)
            {
                int typ = I(), nv = I(), ni = I(); uint k = (uint)g.V.Count; var mat = SurfMat[typ]; float up = typ is 1 or 6 ? 0 : Map.Kerb;
                for (int i = 0; i < nv; i++) { var p = new Vector2(I() / 100f, I() / 100f); var gr = map.Gradient(p); g.V.Add(new(map.On(p, up), Vector3.Normalize(new(-gr.X, 1, -gr.Y)), p, ~0u, mat)); }
                int i0 = g.I.Count; for (int i = 0; i < ni; i++, o += 2) g.I.Add(k + BitConverter.ToUInt16(b, o));
                // pieces of ground only nearly touch, so each hangs a lip down its edge to close the crack
                var rim = new HashSet<(uint, uint)>(); for (int i = i0; i < i0 + ni; i += 3) for (int e = 0; e < 3; e++) { uint x = g.I[i + e], y = g.I[i + (e + 1) % 3]; if (!rim.Remove((y, x))) rim.Add((x, y)); }
                var lip = new Dictionary<uint, uint>(); uint Low(uint v) { if (!lip.TryGetValue(v, out uint l)) { var q = g.V[(int)v]; q.P.Y -= .3f; lip[v] = l = (uint)g.V.Count; g.V.Add(q); } return l; }
                foreach (var (x, y) in rim) { uint lx = Low(x), ly = Low(y); g.I.AddRange([x, lx, ly, x, ly, y]); }
            }
            for (int i = 0; i < nk; i++, o += 16)
            {
                Vector2 p = new(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4)), q = new(BitConverter.ToSingle(b, o + 8), BitConverter.ToSingle(b, o + 12)); uint kc = M.Rgba(.5f, .5f, .48f, 0);
                var n = M.RightOf(M.Norm(q - p)) * .14f; p -= n * .12f; q -= n * .12f; /* stands just proud of the pavement edge behind it */ g.Quad(map.On(p), map.On(q), map.On(q, Map.Kerb + .006f), map.On(p, Map.Kerb + .006f), kc, Mat.Paving); // kerb stone top, laid back over the pavement
                { var (k0, k1) = M.Cross(q - p, n) < 0 ? (p, q) : (q, p); g.Quad(map.On(k0, Map.Kerb + .006f), map.On(k1, Map.Kerb + .006f), map.On(k1 + n, Map.Kerb + .006f), map.On(k0 + n, Map.Kerb + .006f), kc, Mat.Paving); } // the right way up, or it is inked as an edge on both sides
            }
        }
    }

    // ------------------------------------------------------------ railway
    void Rails()
    {
        uint stone = M.Rgba(1, 1, 1), steel = M.Hex(0x7d7068), conc = M.Hex(0x8f8b82), girder = M.Hex(0x3c4a44);
        foreach (var t in map.J.rail)
        {
            var P = t.Select(q => new Vector3(q[0], q[2] + .12f, q[1])).ToArray(); Vector3 Side(int i) { var d = P[Math.Min(i + 1, P.Length - 1)] - P[Math.Max(i - 1, 0)]; return Vector3.Normalize(new(-d.Z, 0, d.X)); }
            float carry = 0;
            for (int i = 0; i + 1 < P.Length; i++)
            {
                Vector3 a = P[i], b = P[i + 1], sa = Side(i), sb = Side(i + 1), u = Vector3.UnitY; var ch = At(new(a.X, a.Z)); var m = ch.Solid; bool deck = t[i][3] > 0 || t[i + 1][3] > 0; Vector2 a2 = new(a.X, a.Z), b2 = new(b.X, b.Z), dir = M.Norm(b2 - a2); float len = Vector3.Distance(a, b); var mid = (a + b) / 2;
                if (map.SurfaceAt((a2 + b2) / 2) == Surf.Road && !deck) { carry = 0; continue; } // under a road bridge
                m.Quad(a - sa * 1.55f, a + sa * 1.55f, b + sb * 1.55f, b - sb * 1.55f, stone, Mat.Ballast);
                foreach (int s in new[] { -1, 1 })
                {
                    if (deck) { m.Quad(a + sa * 2.2f * s - u * .9f, b + sb * 2.2f * s - u * .9f, b + sb * 2.2f * s + u * 1.0f, a + sa * 2.2f * s + u * 1.0f, girder, Mat.Plain); m.Quad(a + sa * 1.55f * s, a + sa * 2.2f * s, b + sb * 2.2f * s, b + sb * 1.55f * s, stone, Mat.Ballast); }
                    else m.Quad(a + sa * 1.55f * s, a + sa * 2.7f * s - u * .6f, b + sb * 2.7f * s - u * .6f, b + sb * 1.55f * s, stone, Mat.Ballast);
                    Vector3 r0 = a + sa * .75f * s + u * .1f, r1 = b + sb * .75f * s + u * .1f, w0 = sa * .035f, w1 = sb * .035f, h = u * .14f; m.Quad(r0 - w0 + h, r0 + w0 + h, r1 + w1 + h, r1 - w1 + h, M.Hex(0xb9b4ae), Mat.Plain); foreach (int z in new[] { -1, 1 }) m.Quad(r0 + w0 * z, r1 + w1 * z, r1 + w1 * z + h, r0 + w0 * z + h, steel, Mat.Plain);
                }
                if (deck) m.Quad(a - sa * 2.2f - u * .9f, a + sa * 2.2f - u * .9f, b + sb * 2.2f - u * .9f, b - sb * 2.2f - u * .9f, girder, Mat.Plain);
                for (; carry < len; carry += .7f) ch.Detail.Box(Vector3.Lerp(a, b, carry / len) + u * .04f, M.RightOf(dir), 1.28f, .07f, .125f, conc, Mat.Plain); carry -= len;
            }
        }
    }

    // ------------------------------------------------------------ buildings
    static readonly int[] Bricks = [0x9a5a41, 0x8a4a36, 0xa8684a, 0x7d4635, 0x94604c, 0x874f3f], Tiles = [0x6b4436, 0x59413a, 0x4b4543, 0x7a4a38, 0x45474b], Rend = [0xe6e0d0, 0xd9d2c0, 0xf0ece2, 0xcfc8b4, 0xe3d6c0],
        Frames = [0xf4f4f2, 0xf4f4f2, 0xf4f4f2, 0x4a3524, 0x33363a], Doors0 = [0x7a1f1f, 0x1f3f2c, 0x1d2c4f, 0x2a2a2c, 0xe8e8e4, 0x5a3a22, 0x3c5a6b], Fascia = [0x1f4d3a, 0x7a1d24, 0x1c2f55, 0x2b2b2e, 0xb8842a, 0x5b2d5e, 0x0f5e6b, 0xc4502a];
    void Build(Building b)
    {
        if (Landmark(b)) return;
        var P = b.p.Select(Map.V).ToArray(); int n = P.Length; var cen = Vector2.Zero; foreach (var p in P) cen += p; cen /= n; var ch = At(cen); var m = ch.Solid; var det = ch.Detail; var r = new Random((int)(cen.X * 131 + cen.Y * 977));
        T Pick<T>(T[] a) => a[r.Next(a.Length)];
        // neighbours in a terrace share materials: seed colours from a coarse position hash
        var block = new Random((int)MathF.Floor(cen.X / 45) * 7349 + (int)MathF.Floor(cen.Y / 45) * 911); int brick = Bricks[block.Next(Bricks.Length)], tile = Tiles[block.Next(Tiles.Length)]; bool wholeRender = r.NextDouble() < .16, upperRender = !wholeRender && b.f == 2 && block.NextDouble() < .35; int rend = Pick(Rend);
        float lo = 1e9f, hi = -1e9f; foreach (var p in P) { float y = map.Terrain(p.X, p.Y); lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); }
        float floor; if (b.d >= 0) { var mid = (P[b.d] + P[(b.d + 1) % n]) / 2; floor = map.Terrain(mid.X, mid.Y) + Map.Kerb + .05f; } else floor = (lo + hi) / 2 + Map.Kerb; floor = MathF.Max(floor, hi - 1.4f); if (b.y is { } top0) floor = MathF.Min(floor, top0 - 2.0f); float mainEave = b.y ?? floor + b.e, bot = lo - .4f; float eave = mainEave; shell.Floor = floor; shell.Eave = mainEave; shell.Storey = b.k == "shop" ? 2.75f : 2.65f;
        bool shed = b.k == "shed", shop = b.k == "shop", civic = b.k == "civic", house = b.k == "house"; bool church = b.Signs.Any(s => s.name.Contains("Church"));
        uint wc = M.Hex(wholeRender && !shed ? rend : brick), clad = M.Hex(Pick(new[] { 0x8d979c, 0x6f7f8a, 0xa9aba6, 0x5d6b62, 0x9aa7b0 })), frame = M.Hex(Pick(Frames)); var wm = wholeRender && !shed ? Mat.Render : Mat.Brick; if (civic || b.k == "flats") { wc = M.Hex(brick); wm = Mat.Brick; }
        uint Frame() => frame & 0xffffff | (uint)r.Next(256) << 24;
        void Wall(Vector2 a, Vector2 c, float y0, float y1, uint col, Mat mt) { float l = Vector2.Distance(a, c); m.Quad(V3(a, y0), V3(c, y0), V3(c, y1), V3(a, y1), col, mt, new(0, y0 - floor), new(l, y1 - floor)); }
        // a pair or a terrace: party walls run back from the front, so nothing on any wall may sit across one
        var party = new List<Vector2>(); var along = Vector2.UnitX; if (house && b.d >= 0) { along = M.Norm(P[(b.d + 1) % n] - P[b.d]); foreach (float s in b.u) { party.Add(P[b.d] + along * s); shell.Cuts.Add((b.d, s)); } }
        for (int i = 0; i < n; i++)
        {
            var a = P[i]; var c = P[(i + 1) % n]; float L = Vector2.Distance(a, c); if (L < .05f) continue; eave = b.h != null && i < b.h.Length ? b.h[i] : mainEave; var d = (c - a) / L; var o = -M.RightOf(d) * -1; o = new(-d.Y, d.X); int kind = i < b.w.Length ? b.w[i] : 1;
            if (shed) { float y = MathF.Min(floor + 2.1f, eave); Wall(a, c, bot, y, wc, Mat.Brick); if (eave > y) Wall(a, c, y, eave, clad, Mat.Cladding); }
            else if (upperRender) { float sp = MathF.Min(floor + 2.7f, eave); Wall(a, c, bot, sp, wc, wm); if (eave > sp) Wall(a, c, sp, eave, M.Hex(rend), Mat.Render); } else Wall(a, c, bot, eave, wc, wm);
            if (!shed && b.k != "garage" && eave > bot + 2) { var pv = P[(i + n - 1) % n]; var e0 = M.Norm(a - pv); if (e0.X * d.Y - e0.Y * d.X is var tn && MathF.Abs(tn) > .5f && (tn > 0) == (Area2(P) > 0)) det.Box(V3(a, (bot + eave) / 2 - .05f), d, .15f, (eave - bot) / 2 - .05f, .15f, M.Hex(0xc9a87c), Mat.Blocks); } /* a stone post up each outer corner */
            if (kind == 0) continue; var d3 = V3(d, 0); var o3 = V3(o, 0);
            Vector3 On(float s, float y, float outw) => V3(a + d * s + o * outw, y);
            void Pane(float s, float w, float y0, float y1, uint col, Mat mt, float outw = .035f, Vector2? uv = null) => det.Quad(On(s, y0, outw), On(s + w, y0, outw), On(s + w, y1, outw), On(s, y1, outw), col, mt, default, uv ?? Vector2.One);
            void Bx(float s, float w, float y0, float y1, float depth, uint col, Mat mt, MeshBuilder? into = null) => (into ?? det).Box(On(s + w / 2, (y0 + y1) / 2, depth / 2), d, w / 2, (y1 - y0) / 2, depth / 2, col, mt, true);
            void Window(float s, float w, float y0, float hgt) { if (w < .3f) return; Rec(i, s, s + w, y0, y0 + hgt, Hole.Window, frame); Pane(s, w, y0, y0 + hgt, Frame(), Mat.Window); Bx(s - .12f, w + .24f, y0 - .14f, y0, .15f, M.Hex(0xd8b684), Mat.Plain); if (!upperRender || y0 < floor + 2) Bx(s - .12f, w + .24f, y0 + hgt, y0 + hgt + .20f, .09f, M.Hex(0xd8b684), Mat.Plain); }
            if (b.k == "garage") { if (i == b.d || b.d < 0 && i == 0) { float w = MathF.Min(L - .3f, L > 4.6f ? 4.4f : 2.3f); if (w > 1.2f) { uint gc = M.Hex(Pick(new[] { 0xe4e4de, 0x7d8a8c, 0x3f5140, 0x6b2a25 })); Pane((L - w) / 2, w, floor - .05f, floor + 2.0f, gc, Mat.Cladding, .03f, new(w, 2)); Rec(i, (L - w) / 2, (L + w) / 2, floor, floor + 2.0f, Hole.Roller, gc, floor); } } continue; }
            if (shed) { if (kind == 2 && L > 9) for (float s = 3; s + 4 < L; s += 11) { Pane(s, 4, floor, floor + 3.6f, M.Hex(0xb8bcbd), Mat.Cladding, .04f, new(3.6f, 4)); Rec(i, s, s + 4, floor, floor + 3.6f, Hole.Roller, M.Hex(0xb8bcbd), floor); if (s + 8 < L) Window(s + 5.4f, 2, floor + 1, 1.1f); } else if (L > 8) for (float s = 2; s + 2.4f < L; s += 6) if (r.Next(3) == 0) Window(s, 2, floor + 1.3f, .8f); continue; }
            var signs = b.Signs.Where(x => x.edge == i).Select(x => x.name).ToArray();
            if (shop && L > 3 && (signs.Length > 0 || kind == 2 && (i == b.d || b.Signs.Length > 0 && L > 5)))
            {
                int units = Math.Max(1, Math.Max((int)MathF.Round(L / 7f), signs.Length)); float uw = L / units; for (int u = 1; u < units; u++) shell.Cuts.Add((i, u * uw));
                for (int u = 0; u < units; u++)
                {
                    var uc = a + d * (u + .5f) * uw; float floor0 = MathF.Min(map.Terrain(uc.X, uc.Y) + Map.Kerb + .04f, eave - 3.1f); string? nm = u < signs.Length ? signs[u] : null; var lk = nm != null && map.J.look.TryGetValue(nm, out var known) ? known : new Look(); uint ink = M.Hex(lk.text ?? 0xfaf6ea); float s0 = u * uw + .15f, w = uw - .3f; uint fc = lk.fascia is { } known2 ? M.Hex(known2) : nm != null ? M.Hex(Fascia[(uint)nm.Sum(x => x * 31) % Fascia.Length]) : M.Hex(Pick(new[] { 0x55585c, 0x3d4a45, 0x6d6458 }));
                    float door = w > 3 ? 1.0f : 0; bool left = r.Next(2) == 0; if (lk.door != null) left = lk.door == "left"; bool centre = lk.door == "centre" && door > 0; uint fr = lk.front is { } known3 ? M.Hex(known3) : fc; float gs = left ? s0 + door : s0; Bx(s0, w, bot, floor0 + .42f, .06f, fr, Mat.Plain); var panes = new List<(float, float)>(); void Glass(float g0, float gw) { panes.Add((g0, gw)); Rec(i, g0, g0 + gw, floor0 + .42f, floor0 + 2.36f, Hole.Glass, fr); Pane(g0, gw, floor0 + .42f, floor0 + 2.36f, fr & 0xffffff | App.Wares(nm) << 28 | (uint)r.Next(256) >> 4 << 24, Mat.ShopGlass, .05f, new(MathF.Max(1, MathF.Round(gw / 1.5f)) * 1.5f, 1.9f)); } if (centre) { Glass(s0, (w - door) / 2); Glass(s0 + (w + door) / 2, (w - door) / 2); } else Glass(gs, w - door);
                    float ds = centre ? s0 + (w - door) / 2 : left ? s0 : s0 + w - door; if (door > 0) Rec(i, ds, ds + door, floor0, floor0 + 2.3f, Hole.Door, fr | 0xff000000, floor0); if (door > 0) Pane(ds, door, floor0, floor0 + 2.36f, fr & 0xffffff | 0xff000000, Mat.Door, .07f); foreach (var into in new[] { ch.Near, ch.Far }) Dress(into, m, On, d, o, s0, w, floor0, eave, nm, lk, fc, fr, ink, ds, door, panes);
                }
                for (int u = 0; u < units; u++)
                {
                    var lk = u < signs.Length && map.J.look.TryGetValue(signs[u], out var known) ? known : new Look(); int nw = lk.windows ?? Math.Max(1, (int)(uw / 3.2f)); float y1 = floor + 3.0f;
                    if (lk.upper != null && eave > y1) { bool rn = lk.upper == "render"; float s0 = u * uw; det.Quad(On(s0, y1, .012f), On(s0 + uw, y1, .012f), On(s0 + uw, eave, .012f), On(s0, eave, .012f), M.Hex(lk.upperColour ?? (rn ? 0xe6e0d0 : brick)), rn ? Mat.Render : Mat.Brick, new(s0, 3), new(s0 + uw, eave - floor)); }
                    for (int f = 1; f < b.f; f++) for (int k = 0; k < nw; k++) { if (floor + f * 2.75f + 2.05f > eave) break; float c0 = u * uw + (k + .5f) * uw / nw, ww = MathF.Min(1.3f, uw / nw - .4f); Window(c0 - ww / 2, ww, floor + f * 2.75f + .75f, 1.3f); }
                }
                continue;
            }
            if (civic && signs.Length > 0) { float w = MathF.Min(L - .5f, Signwriter.Hand.Width(signs[0].ToUpperInvariant(), .46f) + .7f); if (w > 1) { Signwriter.Board(det, On, d, L / 2 - w / 2, L / 2 + w / 2, floor + 2.55f, floor + 3.17f, .08f, M.Hex(0x1c3f7a), M.Hex(0xf2c14e)); Signwriter.Fit(det, signs[0], On(L / 2, floor + 2.86f, .08f), d3, w - .4f, .52f, M.Hex(0xfdf6e3)); } }
            if (kind == 1 && !civic && b.k != "flats") { if (L > 5 && r.NextDouble() < .6) { if (b.f > 1 && floor + 4.7f < eave) Window(L * .5f - .35f, .7f, floor + 3.65f, .95f); if (r.Next(2) == 0) Window(L * .3f - .35f, .7f, floor + 1.15f, .95f); } continue; }
            {
                if (i == b.d && house) { float dx = r.Next(2) == 0 ? .16f : L - .16f; det.Cylinder(On(dx, floor - .1f, .07f), On(dx, eave - .1f, .07f), .038f, .038f, 6, M.Hex(0x232427), Mat.Plain, false); if (b.f > 1 && r.Next(4) == 0) { var q = On(L - dx, floor + 4.9f, .32f); det.Cylinder(q, q + o3 * .07f + new Vector3(0, .03f, 0), .06f, .28f, 12, M.Hex(0x8f9396), Mat.Plain); det.Cylinder(On(L - dx, floor + 4.8f, 0), q, .02f, .02f, 5, M.Hex(0x555555), Mat.Plain, false); } if (b.f > 1 && r.Next(5) == 0) Bx(L * .5f - .13f, .26f, floor + 4.75f, floor + 5.05f, .09f, M.Hex(r.Next(2) == 0 ? 0xf2f2ee : 0xd8b52a), Mat.Plain);
                    if (L > 4.2f) for (int q = 0, nb = r.Next(4); q < nb; q++) { float bx = L - dx + (dx < L / 2 ? -.35f - q * .68f : .35f + q * .68f); var bp = a + d * bx + o * .55f; float by = map.Ground(bp); uint bc = M.Hex(new[] { 0x26282b, 0x2f5a38, 0x5a4632 }[q % 3]); det.Box(V3(bp, by + .52f), d, .27f, .46f, .32f, bc, Mat.Plain); det.Box(V3(bp + o * .02f, by + 1.02f), d, .30f, .04f, .37f, bc, Mat.Plain, true); } }
                bool front = i == b.d; if (L < 2) continue; var stops = new List<float> { 0 }; float run = Vector2.Dot(d, along); if (MathF.Abs(run) > .3f) foreach (var q in party) { float s = Vector2.Dot(q - a, along) / run; if (s > .9f && s < L - .9f) stops.Add(s); } stops.Sort(); stops.Add(L);
                for (int un = 0; un + 1 < stops.Count; un++)
                {
                float at0 = stops[un], uw = stops[un + 1] - at0; int bays = Math.Max(1, (int)MathF.Round(uw / (civic || b.k == "flats" ? 2.9f : 3.1f))); float bw = uw / bays, own = front && un < b.o.Length ? b.o[un] : -1; int door = !front ? -1 : own >= 0 ? Math.Clamp((int)((own - at0) / bw), 0, bays - 1) : r.Next(2) == 0 ? 0 : bays - 1; bool single = bays == 1 && front;
                if (front && un > 0) { float px = at0; det.Cylinder(On(px, floor - .1f, .06f), On(px, eave - .1f, .06f), .038f, .038f, 6, M.Hex(0x232427), Mat.Plain, false); }
                if (stops.Count > 2 && (int)(MathF.Abs(MathF.Sin(cen.X * 3.1f + un * 7.7f) * 91.7f) % 1 * 5) is var taste && taste < 2 && !wholeRender)   // some owners have painted theirs
                { float y0p = taste == 0 ? bot : MathF.Min(floor + 2.7f, eave); det.Quad(On(at0, y0p, .012f), On(at0 + uw, y0p, .012f), On(at0 + uw, eave, .012f), On(at0, eave, .012f), M.Hex(Rend[(int)(MathF.Abs(cen.Y) + un * 3) % Rend.Length]), Mat.Render, new(at0, y0p - floor), new(at0 + uw, eave - floor)); }
                for (int f = 0; f < b.f; f++) for (int k = 0; k < bays; k++)
                {
                    float cx = at0 + (k + .5f) * bw, y = floor + f * 2.65f; float ww = MathF.Min(bw - .5f, f == 0 ? 1.75f : 1.45f); if (y + 2.2f > eave) break;
                    if (f == 0 && k == door) { float dx = own >= 0 ? own : single ? at0 + bw * .22f : cx; uint dcol = M.Hex(Pick(Doors0), .2f + (float)r.NextDouble() * .8f); Pane(dx - .47f, .94f, floor - .03f, floor + 2.05f, dcol, Mat.Door); Rec(i, dx - .47f, dx + .47f, floor, floor + 2.05f, Hole.Door, dcol, floor); Bx(dx - .7f, 1.4f, floor + 2.18f, floor + 2.28f, .55f, M.Hex(0xe8e6df), Mat.Plain, m); Bx(dx - .6f, 1.2f, bot, floor - .02f, .7f, M.Hex(0x9b9890), Mat.Plain, m); if (single && bw > 3.2f) Window(dx < at0 + bw / 2 ? at0 + bw * .45f : at0 + bw * .1f, bw * .45f, floor + .9f, 1.25f); else if (bw > 2.9f && !single) { } continue; }
                    if (front && f == 0 && house && bw > 2.6f && (int)(cen.X / 45 + 1000) % 2 == 0)
                    { // bay window
                        float h0 = floor + .75f, h1 = floor + 2.1f, bx = ww / 2 + .1f, dp = .55f; Rec(i, cx - bx, cx + bx, h0, h1, Hole.Window, frame); m.Box(On(cx, (bot + h0) / 2, dp / 2), d, bx, (h0 - bot) / 2, dp / 2, wc, wm); m.Box(On(cx, h1 + .1f, dp / 2), d, bx + .12f, .1f, dp / 2 + .1f, M.Hex(tile), Mat.Roof, true);
                        det.Quad(On(cx - bx + .02f, h0, dp - .01f), On(cx + bx - .02f, h0, dp - .01f), On(cx + bx - .02f, h1, dp - .01f), On(cx - bx + .02f, h1, dp - .01f), Frame(), Mat.Window, default, Vector2.One); det.Quad(On(cx - bx, h0, 0), On(cx - bx, h0, dp), On(cx - bx, h1, dp), On(cx - bx, h1, 0), Frame(), Mat.Window, default, Vector2.One); det.Quad(On(cx + bx, h0, dp), On(cx + bx, h0, 0), On(cx + bx, h1, 0), On(cx + bx, h1, dp), Frame(), Mat.Window, default, Vector2.One);
                    }
                    else Window(cx - ww / 2, ww, y + (f == 0 ? .9f : 1.0f), f == 0 ? 1.25f : 1.15f);
                }
                }
            }
        }
        // ---- roof
        eave = mainEave; if (b.h != null) foreach (var q in b.r) eave = MathF.Min(eave, q[5]);
        { if (b.t != null) for (int i = 0; i + 5 < b.t.Length; i += 6) m.Tri(new(b.t[i], eave, b.t[i + 1]), new(b.t[i + 2], eave, b.t[i + 3]), new(b.t[i + 4], eave, b.t[i + 5]), M.Hex(shed ? 0x8a8d8e : 0x5a5a5c), Mat.Plain); }
        bool hip = house && b.j == 0 && block.NextDouble() < .55; float pitch = shed ? .16f : b.k is "garage" or "flats" ? .32f : church ? 1.1f : .68f + (float)block.NextDouble() * .12f;
        float lowest = eave;
        void Measured(float[] q)
        { // x, z, ridge angle, half length, half width, eaves, rise, end hips (or -1 for a lean-to), chimney position and height
            var c = new Vector2(q[0], q[1]); var u = new Vector2(MathF.Cos(q[2]), MathF.Sin(q[2])); var w = new Vector2(-u.Y, u.X); float hl = q[3], hw = q[4], ey = q[5], rise = q[6]; bool lean = q[7] < 0, flat = rise < .3f; float oh = shed || flat ? .06f : .26f, ga = shed ? .05f : .14f; uint rc = M.Hex(shed ? 0x7f8689 : flat ? 0x55565a : tile), trim = M.Hex(shed ? 0x6b7072 : 0xe9e7e1); var rm = shed ? Mat.Cladding : flat ? Mat.Plain : Mat.Roof;
            uint wallC = shed ? clad : upperRender ? M.Hex(rend) : wc; var wallM = shed ? Mat.Cladding : upperRender ? Mat.Render : wm; var dn = new Vector3(0, -.16f, 0);
            Vector3 At3(float p, float v, float y) => V3(c + u * p + w * v, y); void Face(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, uint col, Mat mt) { var nn = Vector3.Normalize(Vector3.Cross(b - a, d - a)); if (nn.LengthSquared() < .5f) nn = Vector3.UnitY; if (nn.Y < 0) nn = -nn; var ax = Vector3.Normalize(b - a); var up = Vector3.Normalize(Vector3.Cross(nn, ax)); if (up.Y < 0) up = -up; uint k = (uint)m.V.Count; foreach (var v in new[] { a, b, cc, d }) m.V.Add(new(v, nn, new(Vector3.Dot(v - a, ax), Vector3.Dot(v - a, up)), col, mt)); foreach (uint z in new uint[] { 0, 1, 2, 0, 2, 3 }) m.I.Add(k + z); }
            if (ey > lowest + .25f) for (int s = -1; s <= 1; s += 2) { float i = .03f; m.Quad(At3(-hl + i, (hw - i) * s, lowest - .1f), At3(hl - i, (hw - i) * s, lowest - .1f), At3(hl - i, (hw - i) * s, ey), At3(-hl + i, (hw - i) * s, ey), wallC, wallM, new(0, lowest - floor), new(2 * hl, ey - floor)); m.Quad(At3((hl - i) * s, -hw + i, lowest - .1f), At3((hl - i) * s, hw - i, lowest - .1f), At3((hl - i) * s, hw - i, ey), At3((hl - i) * s, -hw + i, ey), wallC, wallM, new(0, lowest - floor), new(2 * hw, ey - floor)); }
            if (flat || lean)
            {
                float y0 = ey, y1 = ey + (flat ? 0 : rise); var a = At3(-hl - oh, -hw - oh, y0 + .05f); var b1 = At3(hl + oh, -hw - oh, y0 + .05f); var c1 = At3(hl + oh, hw + oh, y1 + .05f); var d1 = At3(-hl - oh, hw + oh, y1 + .05f); Face(a, b1, c1, d1, rc, rm); foreach (var (p, v) in new[] { (a, b1), (b1, c1), (c1, d1), (d1, a) }) m.Quad(p + dn, v + dn, v, p, trim, Mat.Plain);
                if (lean) { m.Quad(At3(-hl, hw, y0), At3(hl, hw, y0), At3(hl, hw, y1), At3(-hl, hw, y1), wallC, wallM, new(0, y0 - floor), new(2 * hl, y1 - floor)); foreach (int s in new[] { -1, 1 }) m.Tri(At3(hl * s, -hw, y0), At3(hl * s, hw, y0), At3(hl * s, hw, y1), wallC, wallM, new(0, y0 - floor), new(2 * hw, y0 - floor), new(2 * hw, y1 - floor)); }
                return;
            }
            float sl = rise / hw, ry = ey + rise, ly = ey - oh * sl, r0 = q[7] > 0 ? MathF.Min(-hl + hw, 0) : -hl - ga, r1 = q[8] > 0 ? MathF.Max(hl - hw, 0) : hl + ga, l0 = q[7] > 0 ? -hl - oh : -hl - ga, l1 = q[8] > 0 ? hl + oh : hl + ga;
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 a = At3(l0, (hw + oh) * s, ly), b1 = At3(l1, (hw + oh) * s, ly); Face(a, b1, At3(r1, 0, ry), At3(r0, 0, ry), rc, rm); m.Quad(a + dn, b1 + dn, b1, a, trim, Mat.Plain);
                if (!shed) det.Cylinder(a + dn * .3f + V3(w * s, 0) * .06f, b1 + dn * .3f + V3(w * s, 0) * .06f, .08f, .08f, 5, M.Hex(0x4a3428), Mat.Plain, false);
                float le = s < 0 ? l0 : l1, re = s < 0 ? r0 : r1; bool hp = q[s < 0 ? 7 : 8] > 0;
                if (hp) { var h0 = At3(le, -hw - oh, ly); var h1 = At3(le, hw + oh, ly); Face(h0, h1, At3(re, 0, ry), At3(re, 0, ry), rc, rm); m.Quad(h0 + dn, h1 + dn, h1, h0, trim, Mat.Plain); }
                else { float hh = ey - floor; m.Tri(At3(hl * s, hw, ey), At3(hl * s, -hw, ey), At3(hl * s, 0, ry), wallC, wallM, new(0, hh), new(2 * hw, hh), new(hw, hh + rise)); foreach (int z in new[] { -1, 1 }) { var v0 = At3(le, (hw + oh) * z, ly); var v1 = At3(le, 0, ry); m.Quad(v0 + dn, v1 + dn, v1, v0, trim, Mat.Plain); } }
            }
            if (!shed) det.Cylinder(At3(r0, 0, ry + .01f), At3(r1, 0, ry + .01f), .17f, .17f, 7, M.Hex(tile), Mat.Plain, false);
            if (q[10] > 0 && !shed && b.k != "garage")
            { float ch0 = MathF.Max(q[10], .9f); var cc = c + u * q[9]; m.Box(V3(cc, ry + ch0 / 2 - .3f), u, .32f, ch0 / 2 + .3f, .45f, M.Hex(brick), Mat.Brick); m.Box(V3(cc, ry + ch0 + .02f), u, .43f, .10f, .56f, M.Hex(0xc9a87c), Mat.Plain); foreach (int z in new[] { -1, 1 }) det.Cylinder(V3(cc + w * .2f * z, ry + ch0), V3(cc + w * .2f * z, ry + ch0 + .35f), .17f, .13f, 8, M.Hex(0xc4683c), Mat.Plain); }
        }
        void Stack(Vector2 pc, Vector2 u, Vector2 w, float ry, float hw)
        { // shared by the homes either side of a party wall: two pots each
            m.Box(V3(pc, ry + .2f), u, .30f, .95f, .62f, M.Hex(brick), Mat.Brick); m.Box(V3(pc, ry + 1.17f), u, .42f, .10f, .74f, M.Hex(0xc9a87c), Mat.Plain); foreach (float z in new[] { -.42f, -.14f, .14f, .42f }) det.Cylinder(V3(pc + w * z, ry + 1.2f), V3(pc + w * z, ry + 1.55f), .13f, .11f, 10, M.Hex(0xc4683c), Mat.Plain);
        }
        if (b.r.Length == 0) for (int i = 0; i < n; i++)
        { // a flat roof has a parapet and a coping round it
            var a = P[i]; var c = P[(i + 1) % n]; float L = Vector2.Distance(a, c); if (L < .1f) continue; var d = (c - a) / L; var o = new Vector2(-d.Y, d.X); var mid = (a + c) / 2 - o * .11f; m.Box(V3(mid, eave + .24f), d, L / 2, .25f, .12f, shed ? clad : wc, shed ? Mat.Cladding : wm); m.Box(V3(mid, eave + .52f), d, L / 2 + .04f, .04f, .17f, M.Hex(0xc9c4b8), Mat.Plain, true);
        }
        for (int t = 0; t < b.r.Length; t++)
        {
            var q = b.r[t]; if (q.Length > 5) { Measured(q); continue; } var c = new Vector2(q[0], q[1]); var u = new Vector2(MathF.Cos(q[2]), MathF.Sin(q[2])); var w = new Vector2(-u.Y, u.X); float hl = q[3], hw = q[4], oh = shed ? .1f : .28f, ga = shed ? .05f : .16f, rise = MathF.Min(hw * pitch, shed ? 2.4f : church ? 9 : 4.6f), sl = rise / hw; uint rc = M.Hex(shed ? 0x7f8689 : tile); var rm = shed ? Mat.Cladding : Mat.Roof; bool hp = hip && hl > 2;
            float ey = eave - oh * sl, ry = eave + rise, slope = MathF.Sqrt((hw + oh) * (hw + oh) + (ry - ey) * (ry - ey)), rl = hp ? MathF.Max(hl - hw, .05f) : hl + ga, el = hp ? hl + oh : hl + ga;
            foreach (int s in new[] { -1, 1 })
            {
                var e0 = c - u * el * s + w * (hw + oh) * s; var e1 = c + u * el * s + w * (hw + oh) * s; var r0 = c - u * rl * s; var r1 = c + u * rl * s; float inset = el - rl;
                uint k = (uint)m.V.Count; Vector3 a3 = V3(e0, ey), b3 = V3(e1, ey), c3 = V3(r1, ry), d3 = V3(r0, ry); var nn = Vector3.Normalize(Vector3.Cross(b3 - a3, d3 - a3)); if (nn.Y < 0) nn = -nn;
                m.V.Add(new(a3, nn, new(0, 0), rc, rm)); m.V.Add(new(b3, nn, new(2 * el, 0), rc, rm)); m.V.Add(new(c3, nn, new(2 * el - inset, slope), rc, rm)); m.V.Add(new(d3, nn, new(inset, slope), rc, rm)); foreach (uint z in new uint[] { 0, 1, 2, 0, 2, 3 }) m.I.Add(k + z);
                var dn = new Vector3(0, -.16f, 0); m.Quad(a3 + dn, b3 + dn, b3, a3, M.Hex(shed ? 0x6b7072 : 0xe9e7e1), Mat.Plain); // fascia and gutter line
                if (!shed) det.Cylinder(a3 + dn * .3f + V3(w * s, 0) * .06f, b3 + dn * .3f + V3(w * s, 0) * .06f, .08f, .08f, 5, M.Hex(0x4a3428), Mat.Plain, false);
                if (hp) { var h0 = c + u * el * s - w * (hw + oh) * s; var tip = c + u * rl * s; m.Tri(V3(e1, ey), V3(h0, ey), V3(tip, ry), rc, rm, new(0, 0), new(2 * (hw + oh), 0), new(hw + oh, slope)); m.Quad(V3(e1, ey) + dn, V3(h0, ey) + dn, V3(h0, ey), V3(e1, ey), M.Hex(0xe9e7e1), Mat.Plain); }
                else
                {
                    var g = c + u * hl * s; float hh = b.e; bool ur = upperRender; m.Tri(V3(g + w * hw * s, eave - .07f), V3(g - w * hw * s, eave - .07f), V3(g, ry), shed ? clad : ur ? M.Hex(rend) : wc, shed ? Mat.Cladding : ur ? Mat.Render : wm, new(0, hh - .07f), new(2 * hw, hh - .07f), new(hw, hh + rise)); /* laps the wall below, so no light shows between */
                    foreach (int z in new[] { -1, 1 }) { var v0 = V3(c + u * (hl + ga) * s + w * (hw + oh) * z, ey); var v1 = V3(c + u * (hl + ga) * s, ry); m.Quad(v0 + dn, v1 + dn, v1, v0, M.Hex(0xe4e1d8), Mat.Plain); } // barge boards
                }
            }
            if (!shed) det.Cylinder(V3(c - u * rl, ry + .01f), V3(c + u * rl, ry + .01f), .1f, .1f, 6, M.Hex(tile), Mat.Plain, false);
            foreach (var q2 in party) { float up = Vector2.Dot(q2 - c, u), dv = MathF.Abs(Vector2.Dot(along, u)); if (dv < .9f || MathF.Abs(up) > rl - .6f || hw < 2) continue; var pc = c + u * up; Stack(pc, u, w, ry, hw); }
            if (t == 0 && party.Count == 0 && (house || shop) && r.NextDouble() < .8) { var cc = c + u * (rl - (hp ? .2f : .55f)) * (r.Next(2) * 2 - 1); m.Box(V3(cc, ry + .25f), u, .32f, .85f, .45f, M.Hex(brick), Mat.Brick); if (r.Next(3) == 0) { var ab = V3(cc + w * .3f, ry + 1.1f); det.Cylinder(ab, ab + new Vector3(0, 1.7f, 0), .018f, .018f, 4, M.Hex(0x888b8e), Mat.Plain, false); var tp = ab + new Vector3(0, 1.6f, 0); det.Cylinder(tp - V3(u, 0) * .5f, tp + V3(u, 0) * .5f, .012f, .012f, 4, M.Hex(0x888b8e), Mat.Plain, false); for (int ae = -4; ae <= 4; ae++) det.Cylinder(tp + V3(u, 0) * ae * .12f - V3(w, 0) * .16f, tp + V3(u, 0) * ae * .12f + V3(w, 0) * .16f, .008f, .008f, 3, M.Hex(0x888b8e), Mat.Plain, false); } m.Box(V3(cc, ry + 1.12f), u, .43f, .10f, .56f, M.Hex(0xc9a87c), Mat.Plain); foreach (int z in new[] { -1, 1 }) det.Cylinder(V3(cc + w * .2f * z, ry + 1.15f), V3(cc + w * .2f * z, ry + 1.5f), .11f, .09f, 7, M.Hex(0xa5583a), Mat.Plain); }
            if (t == 0 && church) { var tc = c + u * (hl + 1.6f); float ty = map.Terrain(tc.X, tc.Y) - .5f; m.Box(V3(tc, ty + 8), u, 2.4f, 8.5f, 2.4f, M.Hex(0x9c8468), Mat.Brick); m.Box(V3(tc, ty + 16.6f), u, 2.55f, .25f, 2.55f, M.Hex(0xb6a78c), Mat.Plain); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) m.Cylinder(V3(tc + u * 2.2f * x + w * 2.2f * z, ty + 16.8f), V3(tc + u * 2.2f * x + w * 2.2f * z, ty + 18.6f), .28f, .02f, 5, M.Hex(0xb6a78c), Mat.Plain); }
        }
    }

    // ------------------------------------------------------------ roads
    public float NodeR(int n) { float r = 0; int k = 0; foreach (int i in map.At[n]) { r = MathF.Max(r, map.Edges[i].w / 2); if (map.Edges[i].Drivable) k++; } return map.At[n].Count < 3 ? 0 : r + (k >= 3 ? 1.8f : .4f); }
    void FindSignals() { if (map.J.infra.TryGetValue("traffic_signals", out var l)) foreach (var s in l) { var p = Map.V(s); int best = -1; float bd = 32; for (int i = 0; i < map.Nodes.Length; i++) if (map.At[i].Count(e => map.Edges[e].Drivable) >= 3) { float d = Vector2.Distance(p, map.Nodes[i]); if (d < bd) { bd = d; best = i; } } if (best >= 0) SignalNodes.Add(best); } }
    /// Short links between the arms of one signalled junction: no stop line or light of their own.
    public bool Internal(Edge e) => e.Len < 26 && SignalNodes.Contains(e.a) && SignalNodes.Contains(e.b);
    void Strip(Vector2 a, Vector2 b, float w, uint c, float up = .014f)
    { var s = M.RightOf(M.Norm(b - a)) * w / 2; At(a).Detail.Quad(map.On(a - s, up), map.On(b - s, up), map.On(b + s, up), map.On(a + s, up), c, Mat.Marking); }
    void Roads()
    {
        uint white = M.Hex(0xe8e8e2), yellow = M.Hex(0xe0b62a); var named = new HashSet<(int, string)>();
        foreach (var e in map.Edges)
        {
            float ra = NodeR(e.a), rb = NodeR(e.b); if (e.Len < ra + rb + 1) continue; var mid = Path.Offset(e.Pts, 0, ra, e.Len - rb);
            if (e.Drivable && e.w >= 6.1f && e.o == 0) { bool main = e.Rank <= 3; float dash = main ? 3 : 2, gap = main ? 3 : 4; for (float s = 1; s + dash < mid.Len; s += dash + gap) for (float q = 0; q < dash; q += 1.5f) Strip(mid.Pos(s + q, out _), mid.Pos(MathF.Min(s + q + 1.52f, s + dash), out _), .1f, white); }
            if (e.Rank == 0) foreach (int sd in new[] { -1, 1 }) foreach (float off in new[] { .3f, .5f }) { var l = Path.Offset(e.Pts, sd * (e.w / 2 - off), ra + 1, e.Len - rb - 1); for (float s = 0; s < l.Len; s += 2) { var p = l.Pos(s, out _); if (map.SurfaceAt(p) == Surf.Road) Strip(p, l.Pos(MathF.Min(s + 2.02f, l.Len), out _), .07f, yellow); } }
            foreach (bool end in new[] { false, true })
            {
                int nd = end ? e.b : e.a; if (map.At[nd].Count < 3) continue; bool minor = e.Drivable && !SignalNodes.Contains(nd) && map.At[nd].Any(i => map.Edges[i].Rank < e.Rank) || e.Drivable && !SignalNodes.Contains(nd) && map.At[nd].Count(i => map.Edges[i].n == e.n && map.Edges[i].Drivable) == 1 && map.At[nd].GroupBy(i => map.Edges[i].n).Any(g => g.Count() > 1);
                float s = end ? mid.Len - .3f : .3f; var p = mid.Pos(s, out var d); if (end) d = -d; var left = M.RightOf(d); // d leaves the junction; approaching traffic keeps to d's right-hand side
                if (minor && !(e.o == 1 && !end)) for (int row = 0; row < 2; row++) for (float x = .3f; x < e.w / 2 - .5f; x += .9f) { var q = p + d * row * .32f + left * x; if (map.SurfaceAt(q) == Surf.Road) Strip(q, q + left * .6f, .18f, white); }
                if (SignalNodes.Contains(nd) && !Internal(e) && e.Drivable && !(e.o == 1 && !end))
                { Strip(p + left * .1f, p + left * (e.w / 2 - .1f), .3f, white); var q = p + left * (e.w / 2 + .5f); float y = map.Ground(q); var mk = Open(q); var b = At(q).Solid; b.Cylinder(V3(q, y - .3f), V3(q, y + 3.3f), .06f, .06f, 7, M.Hex(0x3a3d40), Mat.Plain); b.Box(V3(q, y + 3.0f), left, .16f, .5f, .13f, M.Hex(0x111214), Mat.Plain, true); var fx = map.Fix(Fixed.Signal, q, .1f, 3.3f); Close(fx, q, mk); Signals.Add((V3(q + d * .14f, y + 3.0f), d, nd, fx)); }
                if (e.n != "" && e.v > 0 && e.Len > 25 && named.Add((nd, e.n)))
                { // street nameplate on two short posts at the back of the pavement
                    var q = mid.Pos(end ? mid.Len - 2.5f : 2.5f, out _) + left * (e.w / 2 + e.v - .15f); if (map.SurfaceAt(q) is Surf.Road) continue; float y = map.Ground(q), w = font.Width(e.n.ToUpperInvariant(), .15f) / 2 + .1f; var mk = Open(q); var b = At(q).Detail; var face = left; var rt = -d; var c = V3(q, y + .62f);
                    b.Box(c, d, w, .13f, .02f, M.Hex(0xf5f5f0), Mat.Plain, true); font.World(b, e.n.ToUpperInvariant(), c - V3(face, 0) * .025f, V3(M.RightOf(face), 0), .15f, M.Hex(0x101010)); foreach (int z in new[] { -1, 1 }) b.Cylinder(V3(q + d * (w - .12f) * z, y - .2f), V3(q + d * (w - .12f) * z, y + .7f), .03f, .03f, 5, M.Hex(0x222222), Mat.Plain); Close(map.Fix(Fixed.Nameplate, q, .5f, .8f), q, mk);
                }
            }
            if (e.v > 0)
            { // street lamps, staggered either side
                int k = 0; for (float s = 9; s < mid.Len - 4; s += 28, k++)
                { int sd = e.Rank <= 3 && k % 2 == 1 ? -1 : 1; var p = mid.Pos(s, out var d); var rt = M.RightOf(d) * sd; var q = p + rt * (e.w / 2 + e.v - .3f); if (map.SurfaceAt(q) != Surf.Pave) continue; float y = map.Ground(q), hh = e.Rank <= 3 ? 7.5f : 5.4f, arm = e.Rank <= 3 ? 1.5f : .7f; var mk = Open(q); var b = At(q).Solid; uint c = M.Hex(0x5d6466);
                    b.Cylinder(V3(q, y - .3f), V3(q, y + 1.3f), .085f, .085f, 7, c, Mat.Plain, false); b.Cylinder(V3(q, y + 1.3f), V3(q, y + hh), .055f, .045f, 6, c, Mat.Plain, false); var tip = q - rt * arm; b.Cylinder(V3(q, y + hh - .03f), V3(tip, y + hh + .12f), .035f, .035f, 5, c, Mat.Plain, false); b.Box(V3(tip, y + hh + .11f), -rt, .32f, .05f, .11f, c, Mat.Plain); var l = V3(tip, y + hh + .05f); var x = V3(rt, 0) * .27f; var z = V3(d, 0) * .09f; b.Quad(l - x - z, l + x - z, l + x + z, l - x + z, M.Hex(0xfff0d8), Mat.NightGlow); var fx = map.Fix(Fixed.Lamp, q, .1f, hh); Close(fx, q, mk); Lamps.Add((l, fx)); }
            }
        }
    }
    void Furniture()
    {
        (Edge e, Vector2 p, Vector2 d, float dist) Near(Vector2 q, bool drive = true) { Edge? be = null; Vector2 bp = default, bd = default; float bx = 1e9f; foreach (var e in map.Edges) { if (drive && !e.Drivable) continue; for (int i = 1; i < e.Pts.Length; i++) { var a = e.Pts[i - 1]; var ab = e.Pts[i] - a; float t = M.Clamp(Vector2.Dot(q - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0, 1); var p = a + ab * t; float d = Vector2.Distance(p, q); if (d < bx) { bx = d; be = e; bp = p; bd = M.Norm(ab); } } } return (be!, bp, bd, bx); }
        float[][] L(string k) => map.J.infra.TryGetValue(k, out var l) ? l : [];
        foreach (var c in L("crossing"))
        { var (e, p, d, dist) = Near(Map.V(c)); if (dist > 3 || e.v <= 0 || map.At[e.a].Concat(map.At[e.b]).Any(_ => false)) continue; var r = M.RightOf(d); for (float x = -e.w / 2 + .35f; x < e.w / 2 - .2f; x += 1.1f) Strip(p + r * x - d * 1.2f, p + r * x + d * 1.2f, .55f, M.Hex(0xe8e8e2)); }
        foreach (var c in L("bus_stop"))
        {
            var raw = Map.V(c); var (e, p, d, dist) = Near(raw); if (dist > 14) continue; var side = M.RightOf(d) * (Vector2.Dot(raw - p, M.RightOf(d)) >= 0 ? 1 : -1); var q = p + side * (e.w / 2 + MathF.Max(e.v, 1) - .45f); if (map.SurfaceAt(q) == Surf.Road) continue; float y = map.Ground(q); var mk = Open(q); var b = At(q).Solid; b.Cylinder(V3(q, y - .2f), V3(q, y + 2.8f), .04f, .04f, 6, M.Hex(0x2c2c30), Mat.Plain); var fx = map.Fix(Fixed.BusStop, q, .08f, 2.8f);
            var fl = V3(q - side * .3f, y + 2.55f); b.Box(fl, side, .27f, .2f, .015f, M.Hex(0xb3202c), Mat.Plain, true); foreach (int z in new[] { -1, 1 }) font.World(At(q).Detail, "BUS", fl + V3(M.RightOf(side), 0) * .02f * z, V3(side, 0) * z, .2f, M.Hex(0xffffff)); Close(fx, q, mk); mk = Open(q);
            if (e.Rank <= 3 && e.v >= 2) { var s = q + d * 2.4f + side * .1f; if (map.SurfaceAt(s) is Surf.Pave && map.SurfaceAt(s + side * .6f) is not Surf.Road && map.Push(s, 1.0f) == Vector2.Zero) { float sy = map.Ground(s); b.Box(V3(s, sy + 2.35f), d, 1.5f, .05f, .55f, M.Hex(0x30343a), Mat.Plain, true); var g = s + side * .5f; b.Box(V3(g, sy + 1.25f), d, 1.45f, .95f, .02f, M.Hex(0x9fb4bd), Mat.CarGlass); foreach (int z in new[] { -1, 1 }) b.Box(V3(g + d * 1.45f * z, sy + 1.15f), d, .04f, 1.2f, .04f, M.Hex(0x30343a), Mat.Plain); b.Box(V3(g - side * .2f, sy + .5f), d, 1.1f, .03f, .14f, M.Hex(0xb3202c), Mat.Plain, true); Close(map.Fix(Fixed.Shelter, g, 0, 2.4f, new Seg(g - d * 1.45f, g + d * 1.45f, 2.3f)), q, mk); } }
        }
        foreach (var c in L("post_box")) { var q = Map.V(c); float y = map.Ground(q); var mk = Open(q); var b = At(q).Solid; uint red = M.Hex(0xb5121b); b.Cylinder(V3(q, y - .2f), V3(q, y + .12f), .25f, .25f, 14, M.Hex(0x141414), Mat.Plain); b.Cylinder(V3(q, y + .12f), V3(q, y + 1.45f), .23f, .23f, 14, red, Mat.Plain); b.Cylinder(V3(q, y + 1.45f), V3(q, y + 1.62f), .28f, .2f, 14, red, Mat.Plain); Close(map.Fix(Fixed.PostBox, q, .26f, 1.6f), q, mk); }
        foreach (var w in map.J.paths)
        { // front paths, laid over the lawn
            Vector2 a = new(w[0], w[1]), c = new(w[2], w[3]); var d = M.Norm(c - a); var sd = M.RightOf(d) * .5f; var g = At(a).Detail;
            for (float t = 0; t < 4.5f; t += .25f) { var e = c + d * t; if (map.Push(e, .3f) != Vector2.Zero) break; if (map.SurfaceAt(e) is Surf.Pave) { c = e + d * .3f; break; } if (map.SurfaceAt(e) is Surf.Road) { c = e - d * .2f; break; } } float far = Vector2.Distance(a, c); /* right up to the pavement */ int n = Math.Max(1, (int)(far / .8f)); uint pc = M.Hex(new[] { 0xb9b2a4, 0xa8a49c, 0xb07a5c }[(int)MathF.Abs(a.X + a.Y) % 3]);
            for (int i = 0; i < n; i++) { Vector2 p = Vector2.Lerp(a, c, (float)i / n), q = Vector2.Lerp(a, c, (i + 1f) / n); g.Quad(map.On(p - sd, Map.Kerb + .02f), map.On(q - sd, Map.Kerb + .02f), map.On(q + sd, Map.Kerb + .02f), map.On(p + sd, Map.Kerb + .02f), pc, Mat.Plain); foreach (int k in new[] { -1, 1 }) { var e = sd * 1.08f * k; g.Quad(map.On(p + e, Map.Kerb + .05f), map.On(q + e, Map.Kerb + .05f), map.On(q + sd * k, Map.Kerb + .05f), map.On(p + sd * k, Map.Kerb + .05f), M.Hex(0x8d887e), Mat.Plain); } }
        }
        int panel = 0; foreach (var w in map.J.walls)
        { // garden walls and hedges
            Vector2 a = new(w[0], w[1]), c = new(w[2], w[3]); float L2 = Vector2.Distance(a, c); if (L2 < .6f) continue; var d = (c - a) / L2; var ch = At(a); bool hedge = w[4] == 1, fence = w[4] == 3; float th = hedge ? .32f : fence ? .03f : .11f, hh = hedge ? 1.15f : fence ? 1.7f : .75f; int n = Map.Panels(w[4], L2); uint col = hedge ? M.Hex(0x3f5c26) : M.Hex(Bricks[(int)(MathF.Abs(a.X / 45)) % Bricks.Length]);
            for (int i = 0; i < n; i++) { var p = Vector2.Lerp(a, c, (i + .5f) / n); float y = map.Ground(p); float hy = (hh + .3f) / 2; var mk = Open(a); ch.Solid.Box(V3(p, y - .3f + hy), d, L2 / n / 2 + .01f, hy, th, fence ? M.Hex(new[] { 0x7a5a3c, 0x8a6a48, 0x6a5644, 0x5c4a38 }[(int)MathF.Abs(a.X * 3 + a.Y) % 4]) : col, hedge ? Mat.Leaf : fence ? Mat.Cladding : Mat.Brick); if (!hedge && !fence) ch.Solid.Box(V3(p, y + hh + .03f), d, L2 / n / 2 + .02f, .035f, th + .04f, M.Hex(0xa39c8d), Mat.Plain, true); Close(map.Fixtures[panel++], a, mk); }
        }
    }

    // ------------------------------------------------------------ GPU side
    public void Upload()
    {
        for (int i = 0; i < chunks.Length; i++)
        {
            var c = chunks[i]; var all = c.Ground; c.NG = all.I.Count; void Join(MeshBuilder s) { uint k = (uint)all.V.Count; all.V.AddRange(s.V); foreach (uint z in s.I) all.I.Add(z + k); }
            c.VS = all.V.Count; Join(c.Solid); c.NS = c.Solid.I.Count; c.VD = all.V.Count; Join(c.Detail); c.ND = c.Detail.I.Count; Join(c.Near); c.NN = c.Near.I.Count; Join(c.Far); c.NF = c.Far.I.Count; Vector3 lo = new(1e9f), hi = new(-1e9f); foreach (var v in CollectionsMarshal.AsSpan(all.V)) { lo = Vector3.Min(lo, v.P); hi = Vector3.Max(hi, v.P); } c.C = (lo + hi) / 2; c.Half = (hi - lo) / 2; c.R = (hi - lo).Length() / 2; if (all.I.Count > 0) c.Mesh = all.Build(); c.Ground = c.Solid = c.Detail = c.Near = c.Far = null!;
        }
        var f = new MeshBuilder(); int n = map.FarN; float s0 = map.FarStep, h0 = map.FarHalf; uint Id(int x, int z) => (uint)(z * n + x);
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { float X = x * s0 - h0, Z = z * s0 - h0; bool inside = MathF.Abs(X) < map.HX && MathF.Abs(Z) < map.HZ; float y = map.FarHeight(X, Z); var g = new Vector3(map.FarHeight(X - 60, Z) - map.FarHeight(X + 60, Z), 120, map.FarHeight(X, Z - 60) - map.FarHeight(X, Z + 60)); f.V.Add(new(new(X, inside ? y - 25 : y - 1.5f, Z), Vector3.Normalize(g), default, ~0u, MathF.Sin(x * .9f) * MathF.Sin(z * .7f + x * .3f) + .5f * MathF.Sin(x * 2.3f + z * 1.9f) > .55f ? Mat.Woodland : Mat.Field)); }
        for (int z = 0; z < n - 1; z++) for (int x = 0; x < n - 1; x++) { float X = (x + .5f) * s0 - h0, Z = (z + .5f) * s0 - h0; if (MathF.Abs(X) < map.HX - s0 && MathF.Abs(Z) < map.HZ - s0) continue; f.I.AddRange([Id(x, z), Id(x, z + 1), Id(x + 1, z + 1), Id(x, z), Id(x + 1, z + 1), Id(x + 1, z)]); }
        far = f.Build(); trees = Enumerable.Range(0, 4).Select(l => Enumerable.Range(0, 6).Select(k => new InstancedMesh(l < 3 ? Detailed.Tree(k, l) : Models.Tree(k, false))).ToArray()).ToArray(); PlaceTrees();
    }
    readonly List<(float d, Chunk c)> order = new(); void Order(Frustum f, Vector3 eye) { order.Clear(); foreach (var c in chunks) if (c.Mesh != null && f.Sphere(c.C, c.R)) order.Add((Vector3.Distance(eye, c.C) - c.R, c)); order.Sort((a, b) => a.d.CompareTo(b.d)); }
    /// Depth of the town round the camera, which hides most of what is behind it.
    public void DrawDepth(Frustum f, Vector3 eye, float range) { Order(f, eye); foreach (var (d, c) in order) if (d < range) c.Mesh!.DrawRange(0, c.NG + c.NS); }
    /// Carved shopfronts are drawn in full within this many metres, and as plain boards beyond.
    const float Carved = 45;
    /// Blocks nearer than this are always drawn. Further ones ask the graphics card first whether any of their box shows past what is in front.
    const float Certain = 24; Mesh? cube; public bool HideHidden = true;
    /// Tests each block's box against the depth already laid down. The answers stay on the graphics card, so nothing waits for them and nothing pops in late.
    public void Ask(Frustum f, Vector3 eye, Shader s, Matrix4x4 vp)
    {
        if (!HideHidden) return; if (cube == null) { var b = new MeshBuilder(); b.Box(Vector3.Zero, Vector2.UnitX, 1, 1, 1, ~0u, Mat.Plain, true); cube = b.Build(); }
        Order(f, eye); s.Use(); GL.ColorMask(false, false, false, false); GL.DepthMask(false);
        foreach (var (d, c) in order) { c.Asked = d > Certain; if (!c.Asked) continue; if (c.Query == 0) c.Query = GL.GenQuery(); s.Set("uVP", Matrix4x4.CreateScale(c.Half + new Vector3(.3f)) * Matrix4x4.CreateTranslation(c.C) * vp); GL.BeginQuery(QueryTarget.AnySamplesPassedConservative, c.Query); cube.Draw(); GL.EndQuery(QueryTarget.AnySamplesPassedConservative); }
        GL.ColorMask(true, true, true, true); GL.DepthMask(true);
    }
    /// How many of the blocks last asked about were hidden. Waits for the graphics card, so only for measuring.
    public int CountHidden() { int n = 0; foreach (var (_, c) in order) if (c.Asked) { GL.GetQueryObject(c.Query, GetQueryObjectParam.QueryResult, out int seen); if (seen == 0) n++; } return n; }
    public void DrawScene(Frustum f, Vector3 eye, Shader s, Shader inst, float detail) => DrawScene(f, eye, s, inst, detail, false);
    public void DrawScene(Frustum f, Vector3 eye, Shader s, Shader inst, float detail, bool hide)
    {
        s.Use(); DrawnChunks = 0; DrawnTris = 0; Order(f, eye); foreach (var (d, c) in order) { bool near = d < Carved && d < detail; int n = c.NG + c.NS + (d < detail ? c.ND : 0) + (near ? c.NN : 0); DrawnChunks++; DrawnTris += n / 3; bool ask = hide && c.Asked; if (ask) GL.BeginConditionalRender(c.Query, ConditionalRenderType.QueryByRegionNoWait); c.Mesh!.DrawRange(0, n); if (!near && d < detail && c.NF > 0) { DrawnTris += c.NF / 3; c.Mesh.DrawRange(c.NG + c.NS + c.ND + c.NN, c.NF); } if (ask) GL.EndConditionalRender(); } far!.Draw();
        Mark?.Invoke("trees"); TreePass(f, eye, inst, 1100, true, 26, 75, 260);
    }
    public void DrawShadow(int cascade, Frustum f, Vector3 eye, Shader s, Shader inst)
    { s.Use(); foreach (var c in chunks) if (c.Mesh != null && f.Sphere(c.C, c.R)) c.Mesh.DrawRange(c.NG, c.NS); TreePass(f, eye, inst, 400, false, 0, cascade == 0 ? 60 : 0, cascade < 2 ? 1000 : 0); }
    void PlaceTrees()
    {
        var T = map.J.trees; placed = new Instance[T.Length]; for (int i = 0; i < T.Length; i++) { var t = T[i]; float a = i * 1.7f, sc = t[2], hs = sc * (.88f + .24f * ((i * 37 & 63) / 63f)), g = .82f + .36f * ((i * 53 & 31) / 31f); placed[i] = new(Matrix4x4.CreateScale(hs, sc, hs) * Matrix4x4.CreateRotationY(a) * Matrix4x4.CreateTranslation(t[0], map.Terrain(t[0], t[1]), t[1]), new(g, g * (.95f + .1f * ((i * 11 & 7) / 7f)), g * .9f, (int)t[3] % 6 != 5 && i * 29 % 17 == 0 ? 3 : 0)); }
    }
    Instance[] placed = [];
    /// Trees at four levels of detail; `d0`-`d2` are where each gives way to the next.
    void TreePass(Frustum f, Vector3 eye, Shader inst, float farD, bool cull, float d0, float d1, float d2)
    {
        App.Own.Start(); foreach (var l in trees!) foreach (var t in l) t.Items.Clear(); DrawnTrees = 0; var e2 = new Vector2(eye.X, eye.Z);
        foreach (var c in chunks)
        {
            if (c.Trees.Count == 0 || c.Mesh == null || !f.Sphere(c.C, c.R + 8)) continue; float cd = Vector3.Distance(eye, c.C) - c.R; if (cd > farD) continue; bool all = cd > 200;
            foreach (int i in c.Trees)
            {
                ref var p = ref placed[i]; float sc = p.M.M22, d = Vector2.Distance(new(p.M.M41, p.M.M43), e2); if (d > farD || d > 380 && (i & 1) == 1 && cull) continue; if (!all && !f.Sphere(new(p.M.M41, p.M.M42 + 4.5f * sc, p.M.M43), 5.5f * sc)) continue; DrawnTrees++; var q = p; if (d > 380 && cull) { q.M.M11 *= 1.25f; q.M.M13 *= 1.25f; q.M.M31 *= 1.25f; q.M.M33 *= 1.25f; }
                trees[d < d0 ? 0 : d < d1 ? 1 : d < d2 ? 2 : 3][(int)map.J.trees[i][3] % 6].Items.Add(q);
            }
        }
        App.Own.Stop(); inst.Use(); foreach (var l in trees) foreach (var t in l) { t.Upload(); t.Draw(); }
    }
}

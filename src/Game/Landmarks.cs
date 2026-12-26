using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Buildings modelled by hand from photographs. Sources are in the README.
public sealed partial class World
{
    bool Landmark(Building b)
    {
        if (b.Signs.Any(s => s.name == "The Merry Puddler")) { MerryPuddler(b); return true; }
        if (b.Signs.Any(s => s.name == "Side Of Bacon") && b.p.Length == 6) { SideOfBacon(b); return true; }
        if (b.Signs.Any(s => s.name == "Jade Teapot") && b.p.Length == 4) { JadeTeapot(b); return true; }
        return false;
    }

    /// Local frame for one building: s metres along the street wall (left to right as seen from the road), t metres back from it, y metres above sea level.
    sealed class Site(MeshBuilder solid, MeshBuilder detail, Font font, Vector2 origin, Vector2 along)
    {
        public readonly MeshBuilder M = solid, D = detail; public readonly Vector2 U = along, Out = new(-along.Y, along.X);
        public Vector2 Pt(float s, float t) => origin + U * s - Out * t;
        public Vector3 At(float s, float t, float y) { var p = Pt(s, t); return new(p.X, y, p.Y); }
        static Vector3 V(Vector2 p) => new(p.X, 0, p.Y);
        /// Upright rectangle from one plan point to another.
        public void Wall(float s0, float t0, float s1, float t1, float y0, float y1, uint c, Mat mat = Mat.Render) { float l = Vector2.Distance(new(s0, t0), new(s1, t1)); M.Quad(At(s0, t0, y0), At(s1, t1, y0), At(s1, t1, y1), At(s0, t0, y1), c, mat, new(0, .8f), new(l, .8f + y1 - y0)); }
        public void Slope(Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint col)
        {
            var n = Vector3.Normalize(Vector3.Cross(b - a, c - a)); if (n.Y < 0) n = -n; var ax = Vector3.Normalize(b - a); var up = Vector3.Normalize(Vector3.Cross(n, ax)); if (up.Y < 0) up = -up; uint k = (uint)M.V.Count;
            foreach (var v in new[] { a, b, c, d }) M.V.Add(new(v, n, new(Vector3.Dot(v - a, ax), Vector3.Dot(v - a, up)), col, Mat.Roof)); foreach (uint z in new uint[] { 0, 1, 2, 0, 2, 3 }) M.I.Add(k + z);
        }
        public void Box(float s0, float s1, float t0, float t1, float y0, float y1, uint c, Mat mat = Mat.Plain, bool fine = true) => (fine ? D : M).Box(At((s0 + s1) / 2, (t0 + t1) / 2, (y0 + y1) / 2), U, (s1 - s0) / 2, (y1 - y0) / 2, (t1 - t0) / 2, c, mat, true);
        /// Panel on the street face, or on the right-hand side wall when `side` is set (then x runs back from the corner).
        public void Panel(bool side, float face, float x0, float x1, float y0, float y1, float proud, uint c, Mat mat = Mat.Plain, Vector2? uv = null)
        { Vector3 P(float x, float y) => side ? At(face + proud, x, y) : At(x, face - proud, y); D.Quad(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1), c, mat, default, uv ?? Vector2.One); }
        public void Window(bool side, float face, float x0, float x1, float y0, float y1, uint frame, float seed)
        { Panel(side, face, x0, x1, y0, y1, .03f, frame & 0xffffff | (uint)(seed * 255) << 24, Mat.Window); Panel(side, face, x0 - .06f, x1 + .06f, y0 - .09f, y0, .07f, 0xffe8e8e8); }
        public void Text(bool side, float face, float x, float y, string s, float size, float maxW, uint c) => Signwriter.Raised(D, s, side ? At(face, x, y) : At(x, face, y), side ? V(-Out) : V(U), MathF.Min(size * 1.12f, maxW / Signwriter.Hand.Width(s.ToUpperInvariant(), 1)), c, MathF.Min(.05f, size * .14f));
        public void Chimney(float s, float t, float y0, float y1, float hs, float ht, uint c, uint cap) { Box(s - hs, s + hs, t - ht, t + ht, y0, y1 - .45f, c, Mat.Render, false); Box(s - hs - .05f, s + hs + .05f, t - ht - .05f, t + ht + .05f, y1 - .45f, y1, cap, Mat.Brick, false); D.Cylinder(At(s, t, y1), At(s, t, y1 + .3f), .11f, .09f, 8, Bostin.M.Hex(0x3a3634), Mat.Plain); }
        /// Splayed bay window standing on the pavement.
        public void Bay(float s0, float s1, float y0, float sill, float head, uint skirt, uint frame, float seed, Mat mat = Mat.Render)
        {
            const float o = .5f, i = .32f; (float s, float t)[] p = [(s0, 0), (s0 + i, -o), (s1 - i, -o), (s1, 0)];
            for (int k = 0; k < 3; k++) { var (a, u) = p[k]; var (b, v) = p[k + 1]; Wall(a, u, b, v, y0, sill, skirt, mat); D.Quad(At(a, u, sill), At(b, v, sill), At(b, v, head), At(a, u, head), frame & 0xffffff | (uint)(seed * 255) << 24, Mat.Window, default, Vector2.One); }
            Box(s0 - .05f, s1 + .05f, -o - .06f, 0, sill - .08f, sill, frame);
        }
    }

    /// The pub (the Merry Puddler) and the white terrace joined to it, Windmill Hill. From Geograph 6140144, with 1537822 for the parts it hides.
    void MerryPuddler(Building b)
    {
        Vector2 a = Map.V(b.p[0]), c = Map.V(b.p[1]); float L = Vector2.Distance(a, c); var ch = At((a + c) / 2); var q = new Site(ch.Solid, ch.Detail, font, a, (c - a) / L);
        float Gnd(float s, float t) { var p = q.Pt(s, t); return map.Terrain(p.X, p.Y); }
        uint white = M.Hex(0xc4c0b8), brown = M.Hex(0x5b5150), board = M.Hex(0x4b4547), gold = M.Hex(0xe0ae3c), frame = M.Hex(0xf4f4f0), tile = M.Hex(0x4a3831), brick = M.Hex(0x7a3f33), slate = M.Hex(0x3a3b3d), cream = M.Hex(0xe6dfc4);
        float D1 = Vector2.Distance(a, Map.V(b.p[5])), D2 = Vector2.Distance(c, Map.V(b.p[2])), sp = L - 9.3f, low = MathF.Min(MathF.Min(Gnd(0, 0), Gnd(L, 0)), MathF.Min(Gnd(L, D2), Gnd(0, D1))) - .5f;

        // ---- the pub
        float g = Gnd((sp + L) / 2, -.3f) + Map.Kerb, band = g + 2.95f, top = g + 6.6f, ridge = g + 8.5f, back = g + 5.5f, tr = D1 * .47f;
        q.Wall(sp, 0, L, 0, low, band, brown); q.Wall(sp, 0, L, 0, band, top, white); q.Wall(L, 0, L, D1, low, band, brown); q.Wall(L, 0, L, D1, band, back, white); q.Wall(sp, 0, sp, D1, low, back, white); q.Wall(sp, D1, L, D1, low, back, white);
        foreach (float s in new[] { sp, L })
        { // gable: level behind the false front, up to the stack, down to the back eaves
            q.M.Quad(q.At(s, 0, back), q.At(s, tr, back), q.At(s, tr, top), q.At(s, 0, top), white, Mat.Render, new(0, 6), new(tr, 7)); q.M.Tri(q.At(s, 1.6f, top), q.At(s, tr, top), q.At(s, tr, ridge), white, Mat.Render, new(0, 6), new(4, 6), new(4, 9)); q.M.Tri(q.At(s, tr, back), q.At(s, D1, back), q.At(s, tr, ridge), white, Mat.Render, new(0, 6), new(4, 6), new(4, 9));
        }
        q.Wall(sp, .25f, L, .25f, top - .5f, top, white); q.Box(sp - .02f, L + .08f, -.1f, .28f, top - .08f, top + .06f, white); q.Slope(q.At(sp, .25f, top - .35f), q.At(L - .1f, .25f, top - .35f), q.At(L - .1f, tr, ridge), q.At(sp, tr, ridge), tile); q.Slope(q.At(sp, D1 + .2f, back - .1f), q.At(L + .1f, D1 + .2f, back - .1f), q.At(L + .1f, tr, ridge), q.At(sp, tr, ridge), tile);
        q.M.Quad(q.At(L + .04f, tr, ridge + .06f), q.At(L + .04f, D1 + .2f, back - .02f), q.At(L + .04f, D1 + .2f, back - .24f), q.At(L + .04f, tr, ridge - .18f), frame, Mat.Plain);
        q.Chimney(L - .42f, tr, back, ridge + 2.0f, .45f, .62f, white, brick); q.Chimney(sp + .3f, tr + .3f, back, ridge + 1.3f, .42f, .55f, white, brick);
        // street front: name boards, sashes, lean-to canopy over two bays, corner door
        float mid = (sp + L) / 2; void Board(bool side, float face, float x0, float x1, float y0, float y1) => Signwriter.Board(q.D, (x, y, o) => side ? q.At(face + o, x, y) : q.At(x, face - o, y), side ? -q.Out : q.U, x0, x1, y0, y1, .06f, board, gold);
        Board(false, 0, sp + .3f, mid - .25f, top - 1.42f, top - .5f); Board(false, 0, mid + .15f, L - .3f, top - 1.42f, top - .5f); q.Text(false, -.065f, (sp + mid) / 2, top - .96f, "THE MERRY", .6f, 3.6f, gold); q.Text(false, -.065f, (mid + L) / 2 - .07f, top - .96f, "PUDDLER", .6f, 3.7f, gold);
        foreach (float s in new[] { sp + 2.2f, L - 3.2f }) q.Window(false, 0, s - .62f, s + .62f, band + .45f, band + 2.0f, frame, .25f);
        q.Slope(q.At(sp - .1f, -1.0f, band - .32f), q.At(L + .05f, -1.0f, band - .32f), q.At(L + .05f, 0, band + .08f), q.At(sp - .1f, 0, band + .08f), slate); q.Box(sp - .1f, L + .05f, -1.02f, -.94f, band - .5f, band - .3f, slate); foreach (float s in new[] { sp + .1f, L - .1f }) q.D.Cylinder(q.At(s, -.9f, band - .45f), q.At(s, -.02f, band - 1.3f), .045f, .045f, 5, slate, Mat.Plain);
        q.Bay(sp + 1.0f, sp + 3.3f, low, g + .55f, band - .42f, brown, frame, .62f); q.Bay(sp + 4.5f, sp + 7.0f, low, g + .55f, band - .42f, brown, frame, .66f); q.Panel(false, 0, sp + 3.55f, sp + 4.2f, g + .8f, g + 2.0f, .04f, cream); for (int i = 0; i < 6; i++) q.Panel(false, 0, sp + 3.65f, sp + 4.1f, g + .95f + i * .17f, g + 1.0f + i * .17f, .05f, board);
        q.Panel(false, 0, L - 1.65f, L - .65f, g, g + 2.15f, .04f, M.Hex(0x2a2627, 1), Mat.Door); q.D.Cylinder(q.At(L - .25f, -.08f, low), q.At(L - .25f, -.08f, top - .7f), .05f, .05f, 6, white, Mat.Plain); q.Box(L - .4f, L - .1f, -.2f, 0, top - .95f, top - .65f, M.Hex(0x2a2627));
        // hanging sign on its bracket
        Signwriter.Hang(q.D, q.At(sp + .25f, 0, band + 1.95f), new(q.Out.X, 0, q.Out.Y), "pint", 1.05f);
        // gable end towards the car park
        Board(true, L, tr - 1.75f, tr + 1.75f, band + 2.45f, band + 3.6f); q.Text(true, L + .07f, tr, band + 3.33f, "THE MERRY", .34f, 2.4f, gold); q.Text(true, L + .07f, tr, band + 2.84f, "PUDDLER", .56f, 3.2f, gold);
        Board(true, L, 1.3f, 5.3f, band + .5f, band + 2.2f); q.Text(true, L + .07f, 3.3f, band + .90f, "ALE HOUSE", .38f, 3.0f, frame); Hop(q, L + .07f, 3.3f, band + 1.62f, gold);
        q.Window(true, L, 6.3f, 7.9f, band + .45f, band + 2.1f, frame, .1f); Board(true, L, 1.5f, 3.1f, g + .75f, g + 2.45f); q.Panel(true, L, 1.5f, 3.1f, g + .75f, g + 2.45f, .06f, cream); string[] ln = ["CASK ALES", "LIVE SPORTS", "PUB GAMES", "BEER GARDEN", "CAR PARK"]; for (int i = 0; i < 5; i++) q.Text(true, L + .075f, 2.3f, g + 2.22f - i * .27f - (i > 2 ? .12f : 0), ln[i], .19f, 1.35f, board);
        q.Box(L + .5f, L + 1.6f, 4.2f, 6.2f, Gnd(L + 1, 5) + .15f, Gnd(L + 1, 5) + 1.2f, M.Hex(0x7f8c93)); q.Box(L + .45f, L + 1.65f, 4.15f, 6.25f, Gnd(L + 1, 5) + 1.2f, Gnd(L + 1, 5) + 1.3f, M.Hex(0x2b86bd));

        // ---- rear wing: dark below, white above with a grey-panelled strip, its own long roof
        float s2 = L - 9.4f, we = g + 4.9f, wr = g + 7.2f, sm = (s2 + L) / 2; q.Wall(L, D1, L, D2, low, band, brown); q.Wall(L, D1, L, D2, band, we, white); q.Wall(s2, D1, s2, D2, low, we, white); q.Wall(s2, D2, L, D2, low, we, white); q.M.Tri(q.At(s2, D2, we), q.At(L, D2, we), q.At(sm, D2, wr), white, Mat.Render, new(0, 6), new(4, 6), new(4, 9));
        q.Slope(q.At(L + .25f, D1 - 3, we - .1f), q.At(L + .25f, D2 + .15f, we - .1f), q.At(sm, D2 + .15f, wr), q.At(sm, D1 - 3, wr), tile); q.Slope(q.At(s2 - .25f, D1, we - .1f), q.At(s2 - .25f, D2 + .15f, we - .1f), q.At(sm, D2 + .15f, wr), q.At(sm, D1, wr), tile);
        for (float t = D1 + .4f; t + 1.6f < D2 - 5; t += 1.75f) if (MathF.Abs(t + .8f - (D1 + 4.2f)) > 1.4f) q.Panel(true, L, t, t + 1.6f, band + .75f, we - .15f, .04f, M.Hex(0x8e8f8c)); q.Box(L - .1f, L + .4f, D1 + 3.5f, D1 + 4.9f, low, we + 1.0f, white, Mat.Render, false); q.D.Cylinder(q.At(L + .15f, D1 + 4.2f, we + 1), q.At(L + .15f, D1 + 4.2f, we + 1.5f), .16f, .16f, 8, white, Mat.Plain);
        q.Chimney(sm, D1 + 2.5f, we, wr + 1.7f, .4f, .5f, white, brick); q.Chimney(sm, D1 + 11, we, wr + 1.0f, .4f, .5f, white, brick);

        // ---- the white terrace next door
        float h = Gnd(sp / 2, -.3f) + Map.Kerb, e = h + 5.0f, r2 = h + 7.6f, tm = D1 / 2; q.Wall(0, 0, sp, 0, low, e, white); q.Wall(0, D1, sp, D1, low, e, white); q.Wall(0, 0, 0, D1, low, e, white); q.M.Tri(q.At(0, 0, e), q.At(0, D1, e), q.At(0, tm, r2), white, Mat.Render, new(0, 6), new(4, 6), new(4, 9)); if (r2 > back) q.M.Tri(q.At(sp - .01f, 0, e), q.At(sp - .01f, D1, e), q.At(sp - .01f, tm, r2), white, Mat.Render, new(0, 6), new(4, 6), new(4, 9));
        q.Slope(q.At(-.15f, -.3f, e - .12f), q.At(sp, -.3f, e - .12f), q.At(sp, tm, r2), q.At(-.15f, tm, r2), tile); q.Slope(q.At(-.15f, D1 + .3f, e - .12f), q.At(sp, D1 + .3f, e - .12f), q.At(sp, tm, r2), q.At(-.15f, tm, r2), tile); q.D.Cylinder(q.At(-.15f, -.36f, e - .12f), q.At(sp, -.36f, e - .12f), .055f, .055f, 5, slate, Mat.Plain); q.D.Cylinder(q.At(sp * .28f, -.07f, low), q.At(sp * .28f, -.07f, e), .04f, .04f, 5, slate, Mat.Plain);
        foreach (float f in new[] { .12f, .4f, .64f, .88f }) q.Window(false, 0, sp * f - .5f, sp * f + .5f, h + 3.45f, h + 4.6f, frame, f);
        void Hood(float s0, float s1) => q.Slope(q.At(s0, -.75f, h + 2.35f), q.At(s1, -.75f, h + 2.35f), q.At(s1 - .15f, 0, h + 2.95f), q.At(s0 + .15f, 0, h + 2.95f), tile);
        float w = sp / 4; for (int i = 0; i < 3; i++) { float s0 = i * w + (i == 2 ? 1.05f : .25f), s1 = (i + 1) * w - .2f + (i == 2 ? .15f : 0); q.Bay(s0, s1, low, h + .6f, h + 2.4f, white, frame, .3f + i * .2f); Hood(s0 - .2f, s1 + .2f); }
        q.Panel(false, 0, 2 * w - .05f, 2 * w + .87f, h, h + 2.1f, .04f, M.Hex(0xeeeeea, 1), Mat.Door); q.Box(2 * w - .2f, 2 * w + 1.0f, -.4f, 0, h + 2.2f, h + 2.32f, frame);
        q.Panel(false, 0, 3 * w + .25f, sp - .15f, low, h + .75f, .05f, M.Hex(0x9a5540), Mat.Brick, new(w, 1.2f)); q.Panel(false, 0, 3 * w + .25f, sp - .15f, h + .75f, h + 2.4f, .05f, frame & 0xffffff | 0x15u << 24, Mat.ShopGlass, new(MathF.Round(w / 1.5f) * 1.5f, 1.9f)); Hood(3 * w + .1f, sp - .05f);
        Vector3 Pie(float x, float y, float o) => q.At(x, -o, y); Signwriter.Board(q.D, Pie, q.U, 2 * w + .3f, sp - .15f, h + 2.92f, h + 3.38f, .10f, M.Hex(0x9a3324), cream); Signwriter.Fit(q.D, "Crust Issues Pies", Pie((2 * w + sp + .15f) / 2, h + 3.15f, .10f), new(q.U.X, 0, q.U.Y), 2 * w - .8f, .40f, cream); Signwriter.Hang(q.D, Pie(2 * w - .35f, h + 3.75f, 0), new(q.Out.X, 0, q.Out.Y), "pot", .75f);

        // ---- openings, so the inside matches
        shell.Floor = g; shell.Eave = back; shell.Storey = 2.95f; shell.Cuts.Add((0, sp)); Rec(0, L - 1.65f, L - .65f, g, g + 2.15f, Hole.Door, 0xff27262a, g); Rec(0, 2 * w - .05f, 2 * w + .87f, h, h + 2.1f, Hole.Door, 0xffeaeeee, h);
        foreach (float s in new[] { sp + 2.2f, L - 3.2f }) Rec(0, s - .62f, s + .62f, band + .45f, band + 2.0f, Hole.Window, frame); Rec(0, sp + 1.0f, sp + 3.3f, g + .55f, band - .42f, Hole.Window, frame); Rec(0, sp + 4.5f, sp + 7.0f, g + .55f, band - .42f, Hole.Window, frame); Rec(1, 6.3f, 7.9f, band + .45f, band + 2.1f, Hole.Window, frame);
        foreach (float f in new[] { .12f, .4f, .64f, .88f }) Rec(0, sp * f - .5f, sp * f + .5f, h + 3.45f, h + 4.6f, Hole.Window, frame); for (int i = 0; i < 3; i++) Rec(0, i * w + (i == 2 ? 1.05f : .25f), (i + 1) * w - .2f + (i == 2 ? .15f : 0), h + .6f, h + 2.4f, Hole.Window, frame); Rec(0, 3 * w + .25f, sp - .15f, h + .75f, h + 2.4f, Hole.Glass, frame);

        // ---- pavement railings along the kerb
        uint steel = M.Hex(0x7c8184); float off = 0; for (float t = .8f; t < 6 && off == 0; t += .1f) if (map.SurfaceAt(q.Pt(L / 2, -t)) == Surf.Road) off = t - .4f;
        if (off > 1.2f) for (float s = -1; s < L + 3; s += 2.2f)
        {
            if (map.SurfaceAt(q.Pt(s + 1, -off)) == Surf.Road) continue; float y0 = Gnd(s, -off) + Map.Kerb, y1 = Gnd(s + 2, -off) + Map.Kerb; Vector3 p0 = q.At(s, -off, y0), p1 = q.At(s + 2, -off, y1), u = Vector3.UnitY; foreach (var p in new[] { p0, p1 }) q.D.Cylinder(p, p + u * 1.05f, .03f, .03f, 6, steel, Mat.Plain); foreach (float hh in new[] { .15f, 1.03f }) q.D.Cylinder(p0 + u * hh, p1 + u * hh, .022f, .022f, 5, steel, Mat.Plain);
            for (int i = 1; i < 16; i++) { var p = Vector3.Lerp(p0, p1, i / 16f); q.D.Cylinder(p + u * .15f, p + u * 1.03f, .008f, .008f, 4, steel & 0xffffff | 60u << 24, Mat.Plain, false); } map.AddSeg(new(q.Pt(s, -off), q.Pt(s + 2, -off), 1.05f));
        }
    }
    /// The gold hop emblem on the Ale House board.
    static void Hop(Site q, float face, float t, float y, uint c)
    { for (int row = 0; row < 4; row++) for (int i = 0; i <= 2 - Math.Abs(row - 1); i++) { int n = 2 - Math.Abs(row - 1); q.D.Blob(q.At(face, t + (i - n / 2f) * .17f, y + .2f - row * .15f), new(.05f, .085f, .05f), 1, c, Mat.Plain); } foreach (int s in new[] { -1, 1 }) q.D.Blob(q.At(face, t + s * .14f, y + .36f), new(.04f, .05f, .04f), 1, c, Mat.Plain); }
}

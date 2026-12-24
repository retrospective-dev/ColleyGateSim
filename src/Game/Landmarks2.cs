using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

public sealed partial class World
{
    const uint White = 0xffeef2f2;
    /// A run of wall through plan points (s, t), with bricks that line up along it.
    static void Run(Site q, float y0, float y1, uint c, Mat mat, params (float s, float t)[] p) { for (int i = 0; i + 1 < p.Length; i++) q.Wall(p[i].s, p[i].t, p[i + 1].s, p[i + 1].t, y0, y1, c, mat); }
    static void Gable(Site q, float s0, float t0, float s1, float t1, float y, float top, uint c, Mat mat) { float l = Vector2.Distance(new(s0, t0), new(s1, t1)); q.M.Tri(q.At(s0, t0, y), q.At(s1, t1, y), q.At((s0 + s1) / 2, (t0 + t1) / 2, top), c, mat, new(0, 6), new(l, 6), new(l / 2, 6 + top - y)); }
    /// White sash with a flat brick arch above it.
    void Sash(Site q, int edge, float s, float y0, float y1, float hw, float seed, uint head) { q.Panel(false, 0, s - hw - .1f, s + hw + .1f, y1, y1 + .24f, .035f, head); q.Window(false, 0, s - hw, s + hw, y0, y1, White, seed); Rec(edge, s - hw, s + hw, y0, y1, Hole.Window, White); }

    /// The pub (the Side of Bacon) on the corner of Windmill Hill and Two Gates Lane, with the blue-fronted shop joined to it. From Geograph 1537821 and 6140136.
    void SideOfBacon(Building b)
    {
        Vector2 a = Map.V(b.p[4]), c = Map.V(b.p[5]), r = Map.V(b.p[0]); float L = Vector2.Distance(a, c), W = Vector2.Distance(c, r); var ch = At((a + c) / 2);
        var q = new Site(ch.Solid, ch.Detail, font, a, (c - a) / L); var z = new Site(ch.Solid, ch.Detail, font, c, (r - c) / W); // street front, and the side along Two Gates Lane
        (float s, float t) Loc(int i) { var d = Map.V(b.p[i]) - a; return (Vector2.Dot(d, q.U), -Vector2.Dot(d, q.Out)); } var A = Loc(0); var B = Loc(1); var C = Loc(2); var D = Loc(3);
        float Gnd(Site k, float s, float t) { var p = k.Pt(s, t); return map.Terrain(p.X, p.Y); }
        uint brick = M.Hex(0x8c4a37), arch = M.Hex(0x6f3a2d), stone = M.Hex(0xa79a86), slate = M.Hex(0x565c66), lead = M.Hex(0x3b3d42), blue = M.Hex(0x5b93c4), gold = M.Hex(0xe2b548), black = M.Hex(0x222326), dark = M.Hex(0x3a3433);
        const float sp = 4.9f; float dp = D.t, bx = A.s * dp / A.t, low = 1e9f; foreach (var v in b.p) low = MathF.Min(low, map.Terrain(v[0], v[1])); low -= .5f; bx = (A.s - L) * dp / A.t; float R = L + bx;

        // ---- the pub: two storeys under a hipped slate roof
        float g = Gnd(q, (sp + L) / 2, -.3f) + Map.Kerb, e = g + 5.5f, ridge = e + 2.7f, tm = dp / 2;
        Run(q, low, e, brick, Mat.Brick, (sp, 0), (L, 0), (R, dp), (sp, dp), (sp, 0));
        q.Slope(q.At(sp, -.28f, e - .1f), q.At(L + .28f, -.28f, e - .1f), q.At(L - 3.9f, tm, ridge), q.At(sp, tm, ridge), slate); q.Slope(q.At(sp, dp + .28f, e - .1f), q.At(R + .28f, dp + .28f, e - .1f), q.At(L - 3.9f, tm, ridge), q.At(sp, tm, ridge), slate);
        q.Slope(q.At(L + .28f, -.28f, e - .1f), q.At(R + .28f, dp + .28f, e - .1f), q.At(L - 3.9f, tm, ridge), q.At(L - 3.9f, tm, ridge), slate); q.M.Tri(q.At(sp, 0, e), q.At(sp, dp, e), q.At(sp, tm, ridge), brick, Mat.Brick, new(0, 6), new(dp, 6), new(tm, 9));
        q.Box(sp, L + .3f, -.34f, -.24f, e - .2f, e - .08f, lead); z.Box(-.3f, dp + .3f, -.34f, -.24f, e - .2f, e - .08f, lead); q.D.Cylinder(q.At(L + .28f, -.28f, e - .06f), q.At(L - 3.9f, tm, ridge + .04f), .07f, .07f, 5, lead, Mat.Plain); q.D.Cylinder(q.At(R + .28f, dp + .28f, e - .06f), q.At(L - 3.9f, tm, ridge + .04f), .07f, .07f, 5, lead, Mat.Plain); q.D.Cylinder(q.At(sp, tm, ridge + .04f), q.At(L - 3.9f, tm, ridge + .04f), .08f, .08f, 5, lead, Mat.Plain);
        void Stack(float s, float t, float y0, float y1, float hs, float ht, int pots) { q.Box(s - hs, s + hs, t - ht, t + ht, y0, y1, brick, Mat.Brick, false); q.Box(s - hs - .07f, s + hs + .07f, t - ht - .07f, t + ht + .07f, y1 - .42f, y1 - .22f, arch, Mat.Plain, false); for (int i = 0; i < pots; i++) { float t2 = t + (i - (pots - 1) / 2f) * .42f; q.D.Cylinder(q.At(s, t2, y1), q.At(s, t2, y1 + .32f), .13f, .1f, 8, M.Hex(0x7a4334), Mat.Plain); } }
        Stack(sp + .45f, tm - 1.4f, e, ridge + 1.75f, .45f, .95f, 0); Stack(L - 4.8f, tm - .2f, e + 1.5f, ridge + 1.2f, .42f, .6f, 3); Stack(sp + 2.4f, tm + 2.6f, e, ridge + .55f, .35f, .4f, 2);
        // front: name in gold between two sashes, door between two bays
        float up = g + 3.35f; Sash(q, 4, L - 3.0f, up, up + 1.55f, .5f, .22f, arch); Sash(q, 4, L - 7.1f, up, up + 1.55f, .5f, .3f, arch); string[] nm = ["THE", "SIDE OF", "BACON"]; for (int i = 0; i < 3; i++) q.Text(false, -.06f, L - 5.05f, up + 1.35f - i * .52f, nm[i], i == 1 ? .5f : .46f, 2.7f, gold);
        foreach (var (s0, s1, sd) in new[] { (L - 4.35f, L - 1.3f, .64f), (L - 8.75f, L - 5.85f, .68f) }) { q.Bay(s0, s1, low, g + .75f, g + 2.3f, brick, White, sd, Mat.Brick); q.Box(s0 - .1f, s1 + .1f, -.66f, 0, g + 2.3f, g + 2.5f, White); q.Slope(q.At(s0 - .12f, -.68f, g + 2.5f), q.At(s1 + .12f, -.68f, g + 2.5f), q.At(s1, 0, g + 2.68f), q.At(s0, 0, g + 2.68f), lead); Rec(4, s0 + .2f, s1 - .2f, g + .75f, g + 2.3f, Hole.Window, White); }
        const float dw = .47f; float dm = L - 5.1f; uint dc = M.Hex(0x2a2627, 1); q.Panel(false, 0, dm - dw - .1f, dm + dw + .1f, g, g + 2.3f, .03f, White); q.Panel(false, 0, dm - dw, dm + dw, g, g + 2.1f, .045f, dc, Mat.Door); Rec(4, dm - dw, dm + dw, g, g + 2.1f, Hole.Door, dc, g);
        // lamps, flower baskets and the hanging sign
        void Lamp(Site k, float s, float y) { k.Box(s - .02f, s + .02f, -.42f, 0, y, y + .04f, black); k.D.Cylinder(k.At(s, -.4f, y - .16f), k.At(s, -.4f, y + .02f), .15f, .05f, 8, gold, Mat.NightGlow); }
        void Basket(Site k, float s, float y) { k.Box(s - .02f, s + .02f, -.4f, 0, y + .5f, y + .54f, black); k.D.Blob(k.At(s, -.4f, y), new(.36f, .3f, .33f), 2, M.Hex(0x4f7a2e), Mat.Plain, .25f, (int)(s * 9)); for (int i = 0; i < 9; i++) { float an = i * 2.4f; k.D.Blob(k.At(s + MathF.Cos(an) * .3f, -.44f - .2f * MathF.Abs(MathF.Sin(an)), y + ((i * 7) % 5 - 2) * .09f), new(.09f), 1, M.Hex(i % 3 == 0 ? 0xd94f8a : i % 3 == 1 ? 0xf2f0f2 : 0x8d5fc4), Mat.Plain); } }
        foreach (float s in new[] { L - 1.0f, L - 5.05f, L - 8.6f }) Lamp(q, s, e - .45f); Lamp(z, 1.2f, e - .4f); Basket(q, L - .5f, g + 2.75f); Basket(q, L - 5.1f, g + 2.85f); Basket(q, L - 9.0f, g + 2.75f);
        float hs = L - 1.75f; q.Box(hs - .03f, hs + .03f, -1.3f, 0, g + 4.95f, g + 5.01f, black); q.Box(hs - .04f, hs + .04f, -1.25f, -.3f, g + 3.6f, g + 4.85f, black); foreach (int d in new[] { -1, 1 }) { float s = hs + d * .05f; var k = d > 0 ? -q.Out : q.Out; var rt = new Vector3(k.X, 0, k.Y); q.D.Blob(q.At(s, -.775f, g + 4.12f), new(.03f + MathF.Abs(q.U.X) * 0, .2f, .03f), 1, M.Hex(0xb0452f), Mat.Plain); font.World(q.D, "SIDE", q.At(s, -.775f, g + 4.66f), rt, .19f, gold); font.World(q.D, "OF BACON", q.At(s, -.775f, g + 4.46f), rt, .17f, gold); }

        // ---- side: one sash above a casement, then the side door and the long single-storey wall
        float h = Gnd(z, 9, -.3f) + Map.Kerb, ex = MathF.Max(g, h) + 3.45f; Sash(z, 5, 2.55f, up, up + 1.6f, .52f, .45f, arch); z.Panel(false, 0, 1.9f, 3.25f, g + 2.25f, g + 2.5f, .035f, stone); z.Window(false, 0, 1.95f, 3.2f, g + 1.0f, g + 2.25f, White, .52f); Rec(5, 1.95f, 3.2f, g + 1.0f, g + 2.25f, Hole.Window, White); z.Box(1.0f, 1.35f, -.06f, 0, g + 2.35f, g + 2.7f, stone);
        Run(q, low, ex, brick, Mat.Brick, (R, dp), A, B, (C.s, dp)); z.Wall(5.2f, -.04f, dp + .1f, -.04f, low, ex, brick, Mat.Brick); z.Wall(5.2f, .05f, 5.2f, -.04f, low, ex, brick, Mat.Brick); z.Box(5.15f, W + .06f, -.1f, .24f, ex, ex + .12f, stone); q.M.Quad(q.At(C.s, dp, ex - .25f), q.At(R, dp, ex - .25f), q.At(A.s, A.t, ex - .25f), q.At(B.s, B.t, ex - .25f), lead, Mat.Plain);
        float sd0 = 5.55f, sf = g; z.Panel(false, 0, sd0 - .1f, sd0 + 1.0f, sf, sf + 2.35f, .06f, White); z.Panel(false, 0, sd0, sd0 + .9f, sf, sf + 2.1f, .075f, dc, Mat.Door); Rec(5, sd0, sd0 + .9f, sf, sf + 2.1f, Hole.Door, dc, sf); Lamp(z, sd0 + .45f, sf + 2.85f);
        z.Panel(false, 0, 7.6f, 10.4f, ex - 2.15f, ex - .55f, .06f, stone); z.Panel(false, 0, 7.68f, 10.32f, ex - 2.07f, ex - .63f, .07f, dark); z.Text(false, -.1f, 9f, ex - .9f, "THE SIDE OF BACON", .24f, 2.4f, gold); string[] ln = ["GREAT CASK ALES", "FAMILY GARDEN", "CAR PARK"]; for (int i = 0; i < 3; i++) z.Text(false, -.1f, 9f, ex - 1.22f - i * .28f, ln[i], .19f, 2.2f, White);
        foreach (float s in new[] { 8.2f, 11.6f, 14.2f }) Basket(z, s, ex + .28f); foreach (float s in new[] { sp + 2.2f, sp + 6.2f }) { float y = g + 3.4f; q.D.Quad(q.At(s + .5f, dp + .03f, y), q.At(s - .5f, dp + .03f, y), q.At(s - .5f, dp + .03f, y + 1.4f), q.At(s + .5f, dp + .03f, y + 1.4f), White & 0xffffff | 60u << 24, Mat.Window, default, Vector2.One); }

        // ---- the shop next door, a little lower
        float k0 = Gnd(q, sp / 2, -.3f) + Map.Kerb, e2 = MathF.Min(e - .35f, k0 + 5.1f), r2 = e2 + 2.3f; Run(q, low, e2, brick, Mat.Brick, (sp, dp), D, (0, 0), (sp, 0)); Gable(q, D.s, D.t, 0, 0, e2, r2, brick, Mat.Brick); float ms = D.s / 2;
        q.Slope(q.At(-.15f, -.25f, e2 - .1f), q.At(sp, -.25f, e2 - .1f), q.At(sp, tm, r2), q.At(ms - .15f, tm, r2), slate); q.Slope(q.At(D.s - .15f, D.t + .25f, e2 - .1f), q.At(sp, D.t + .25f, e2 - .1f), q.At(sp, tm, r2), q.At(ms - .15f, tm, r2), slate); q.Box(-.15f, sp, -.32f, -.22f, e2 - .2f, e2 - .08f, lead);
        Sash(q, 4, 3.0f, k0 + 3.05f, k0 + 4.55f, .5f, .7f, arch); q.Panel(false, 0, .2f, sp - .35f, k0, k0 + 2.75f, .04f, blue); q.Box(.1f, sp - .25f, -.18f, 0, k0 + 2.7f, k0 + 2.82f, blue); q.Panel(false, 0, 1.75f, sp - .6f, k0, k0 + .62f, .06f, dark); q.Panel(false, 0, 1.75f, sp - .6f, k0 + .7f, k0 + 2.25f, .06f, White & 0xffffff | 0x65u << 24, Mat.ShopGlass, new(3, 1.9f)); foreach (float s in new[] { .3f, 1.62f, sp - .48f }) q.Box(s - .07f, s + .07f, -.1f, 0, k0, k0 + 2.7f, blue);
        uint d2 = M.Hex(0x4c80ae, 1); q.Panel(false, 0, .5f, 1.42f, k0, k0 + 2.1f, .06f, d2, Mat.Door); Rec(4, .5f, 1.42f, k0, k0 + 2.1f, Hole.Door, d2, k0); Rec(4, 1.75f, sp - .6f, k0 + .7f, k0 + 2.25f, Hole.Glass, White);
        shell.Floor = g; shell.Eave = e; shell.Storey = 3.0f; shell.Cuts.Add((4, sp)); shell.Names = ["", "Side Of Bacon"];
    }

    /// Three shops on the corner of Colley Lane, empty and boarded up. From Geograph 7415088.
    void JadeTeapot(Building b)
    {
        Vector2 a = Map.V(b.p[1]), c = Map.V(b.p[2]); float L = Vector2.Distance(a, c), W = Vector2.Distance(a, Map.V(b.p[0])), tm = W / 2; var ch = At((a + c) / 2); var q = new Site(ch.Solid, ch.Detail, font, a, (c - a) / L);
        float Gnd(float s, float t) { var p = q.Pt(s, t); return map.Terrain(p.X, p.Y); } float low = 1e9f; foreach (var v in b.p) low = MathF.Min(low, map.Terrain(v[0], v[1])); low -= .5f;
        uint brick = M.Hex(0x9a4a34), white = M.Hex(0xd9d6cd), tiles = M.Hex(0xd8ceb8), arch = M.Hex(0x7a3a2c), dark = M.Hex(0x33343a), brown = M.Hex(0x4d423d), slate = M.Hex(0x4e545e), ply = M.Hex(0xc4ae8c), osb = M.Hex(0x8f897d), rust = M.Hex(0x8a5227), red = M.Hex(0xc4232b), yellow = M.Hex(0xf0dc3a), navy = M.Hex(0x2b2a86), cream = M.Hex(0xcfc7b2), leaf = M.Hex(0x4d6a2e);
        const float s1 = 4.75f, s2 = 8.95f; float g = Gnd(L / 2, -.3f) + Map.Kerb, e = g + 5.6f, r = e + 2.6f;
        q.Wall(0, 0, s1, 0, low, g + 2.75f, tiles); q.Wall(0, 0, s1, 0, g + 2.75f, e, white, Mat.Brick); q.Wall(s1, 0, L, 0, low, e, brick, Mat.Brick); Run(q, low, e, brick, Mat.Brick, (L, 0), (L, W), (0, W), (0, 0)); Gable(q, L, 0, L, W, e, r, brick, Mat.Brick); Gable(q, 0, W, 0, 0, e, r, brick, Mat.Brick);
        foreach (var (x0, x1, col) in new[] { (-.12f, s1, dark), (s1, s2, brown), (s2, L + .12f, slate) }) { q.Slope(q.At(x0, -.25f, e - .08f), q.At(x1, -.25f, e - .08f), q.At(x1, tm, r), q.At(x0, tm, r), col); q.Slope(q.At(x0, W + .25f, e - .08f), q.At(x1, W + .25f, e - .08f), q.At(x1, tm, r), q.At(x0, tm, r), col); }
        q.Slope(q.At(s1 - .15f, -.27f, e - .04f), q.At(s1 + .2f, -.27f, e - .04f), q.At(s1 + .2f, tm, r + .04f), q.At(s1 - .15f, tm, r + .04f), M.Hex(0x9aa3ab)); q.Box(-.1f, L + .1f, -.32f, -.22f, e - .18f, e - .06f, dark); for (float s = .15f; s < L; s += .3f) q.Box(s, s + .14f, -.1f, 0, e - .36f, e - .22f, s < s1 ? white : arch); q.Box(0, L, -.06f, 0, e - .22f, e - .14f, arch);
        q.Box(s2 - .5f, s2 + .5f, tm - 1.3f, tm - .3f, e, r + 1.15f, brick, Mat.Brick, false); q.Box(s2 - .57f, s2 + .57f, tm - 1.37f, tm - .23f, r + .7f, r + .92f, arch, Mat.Plain, false); foreach (float s in new[] { s2 - .2f, s2 + .2f }) q.D.Cylinder(q.At(s, tm - .8f, r + 1.15f), q.At(s, tm - .8f, r + 1.35f), .12f, .1f, 8, arch, Mat.Plain); q.D.Cylinder(q.At(s2 + .12f, -.08f, low), q.At(s2 + .12f, -.08f, e - .2f), .05f, .05f, 6, dark, Mat.Plain);
        void Board(float x0, float x1, float y0, float y1, uint col, int seams = 0) { q.Panel(false, 0, x0, x1, y0, y1, .06f, col); for (int i = 1; i <= seams; i++) { float s = x0 + (x1 - x0) * i / (seams + 1); q.Panel(false, 0, s - .012f, s + .012f, y0, y1, .066f, M.Hex(0x6d6250)); } }
        void Blind(float s, uint head) { float y = g + 3.35f; q.Panel(false, 0, s - .62f, s + .62f, y + 1.6f, y + 1.84f, .04f, head); q.Box(s - .62f, s + .62f, -.1f, 0, y - .14f, y, head); Board(s - .5f, s + .5f, y, y + 1.6f, ply); }
        void Way(float x0, float x1, uint col) { uint dc = col & 0xffffff; q.Panel(false, 0, x0, x1, g, g + 2.1f, .07f, dc, Mat.Door); Rec(1, x0, x1, g, g + 2.1f, Hole.Door, dc, g); }
        // takeaway: painted brick over cream tiles, red board
        Blind(s1 / 2 + .1f, white); q.Panel(false, 0, 1.35f, 3.55f, g + 3.75f, g + 4.65f, .1f, M.Hex(0x37505c)); q.Panel(false, 0, 1.35f, 3.55f, g + 3.75f, g + 3.83f, .105f, M.Hex(0x35a0a0)); q.Text(false, -.13f, 2.45f, g + 4.4f, "PROPOSED SITE FOR", .17f, 2f, White); q.Text(false, -.13f, 2.45f, g + 4.13f, "REDEVELOPMENT", .2f, 2f, White);
        for (int i = 0; i < 7; i++) { float s = s1 - .25f - (i * 37 % 11) * .11f, y = e - .55f - i * .26f; q.Panel(false, 0, s - .16f, s + .16f, y - .08f, y + .08f, .03f, arch); }
        q.Box(-.05f, s1 - .1f, -.2f, 0, g + 2.6f, g + 3.2f, red); q.Text(false, -.23f, 2.55f, g + 2.98f, "JADE TEAPOT", .4f, 3.2f, White); q.Text(false, -.23f, 2.35f, g + 2.69f, "CANTONESE & ENGLISH MEALS TO TAKE AWAY", .13f, 4.2f, White); q.D.Cylinder(q.At(.4f, -.23f, g + 2.92f), q.At(.4f, -.23f, g + 3.1f), .06f, .14f, 8, yellow, Mat.Plain); q.D.Cylinder(q.At(.4f, -.23f, g + 2.78f), q.At(.4f, -.23f, g + 2.92f), .1f, .04f, 8, yellow, Mat.Plain);
        Board(.75f, 3.25f, g + .85f, g + 2.55f, rust); q.Panel(false, 0, 3.4f, 4.5f, g, g + 2.55f, .05f, White); Way(3.5f, 4.4f, M.Hex(0x3a2a22)); q.Box(-.45f, -.05f, -.3f, .1f, g + 3.35f, g + 4.0f, M.Hex(0xb9a9a0));
        // middle shop: plywood, with the white-painted brick showing below
        q.Panel(false, 0, s1 + .05f, s2 - .75f, g, g + 2.8f, .04f, cream); q.Box(s1, s2 - .7f, -.16f, 0, g + 2.7f, g + 2.95f, M.Hex(0x6b6455)); Blind(6.75f, arch); Board(s1 + 1.35f, s2 - .95f, g + .95f, g + 2.6f, ply, 1); q.Panel(false, 0, s1 + 1.35f, s2 - .95f, g, g + .85f, .055f, white, Mat.Brick, new(2.2f, .85f)); Way(s1 + .3f, s1 + 1.25f, ply); Board(s2 - .35f, s2 - .02f, g + .7f, g + 1.3f, M.Hex(0xd88a35)); q.Box(s1 + .15f, s1 + .45f, -.2f, 0, g + 3.3f, g + 3.7f, White);
        // balti house: long sheet of board, then the doorway under the yellow sign
        Blind(11.0f, arch); Blind(15.0f, arch); Board(s2 + .5f, 13.1f, g + .15f, g + 2.65f, osb, 2); q.Panel(false, 0, s2 + .4f, 13.2f, g + 2.65f, g + 2.95f, .05f, M.Hex(0xa39a3c)); Way(13.35f, 14.25f, M.Hex(0xc99a45)); Board(14.4f, 16.35f, g + .7f, g + 2.5f, osb, 1); q.Panel(false, 0, 14.3f, 14.4f, g, g + 2.5f, .065f, White); Board(16.4f, 16.8f, g + .5f, g + 2.5f, cream);
        q.Panel(false, 0, s2, L, low, g + .35f, .03f, M.Hex(0x3b3d44), Mat.Brick, new(8, .6f)); q.Box(13.15f, L + .02f, -.16f, 0, g + 2.62f, g + 3.3f, yellow); q.Text(false, -.19f, 14.35f, g + 2.97f, "TIKKA", .5f, 2.1f, navy); q.Text(false, -.19f, 16.1f, g + 3.1f, "BALTI &", .17f, 1.4f, navy); q.Text(false, -.19f, 16.1f, g + 2.87f, "KEBAB HOUSE", .17f, 1.4f, navy);
        // weeds in the gutter, ivy over the end of the roof
        for (int i = 0; i < 9; i++) q.D.Blob(q.At(12.3f + (i % 3 - 1) * .3f, -.25f - (i % 2) * .15f, e - .35f + i * .14f), new(.3f, .22f, .22f), 1, leaf, Mat.Plain, .3f, i); for (int i = 0; i < 12; i++) q.D.Blob(q.At(-.05f + (i % 3) * .16f, tm - 1.7f + i * .16f, r - 1.0f + MathF.Min(i, 9) * .12f), new(.34f, .3f, .34f), 1, M.Hex(0x3f5f2a), Mat.Plain, .3f, i + 20); foreach (float s in new[] { 1.2f, 7.9f, 12.0f, 15.6f }) q.D.Blob(q.At(s, -.12f, g + .05f), new(.28f, .14f, .14f), 1, leaf, Mat.Plain, .3f, (int)(s * 7));
        shell.Floor = g; shell.Eave = e; shell.Storey = 2.95f; shell.Cuts.Add((1, s1)); shell.Cuts.Add((1, s2)); shell.Names = ["Jade Teapot", "", "Tikka Kebab House"]; shell.Derelict = true;
    }
}

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Shop signs as things you could knock on: carved boards, raised letters, an emblem on a bracket, lamps, frames and what stands outside.
public static class Signwriter
{
    /// The comic lettering, as measurements only; the renderer holds its picture.
    public static readonly Font Hand = new(false, "comic") { Shift = 2 };
    /// Letters standing proud of a board: a dark backing, a thick side, then the bright face.
    public static void Raised(MeshBuilder m, string s, Vector3 at, Vector3 right, float size, uint face, float deep = .05f)
    {
        s = s.ToUpperInvariant(); if (m.Rough) { Hand.World(m, s, at + Vector3.Normalize(Vector3.Cross(right, Vector3.UnitY)) * .03f, right, size, face); return; } var o = Vector3.Normalize(Vector3.Cross(right, Vector3.UnitY)); static uint Dim(uint c, float k) => M.Rgba((c & 255) / 255f * k, (c >> 8 & 255) / 255f * k, (c >> 16 & 255) / 255f * k, 1); var low = new Vector3(0, -size * .05f, 0) + right * size * .035f;
        Hand.World(m, s, at + o * .004f + low * 1.5f, right, size * 1.02f, M.Hex(0x1c1016)); int n = size > .2f ? 4 : 2; for (int i = 0; i < n; i++) Hand.World(m, s, at + o * (.008f + deep * i / n) + low * (1 - i / (float)n), right, size, Dim(face, .52f)); Hand.World(m, s, at + o * (.010f + deep), right, size, face);
    }
    /// Fit words on a board `w` wide and `h` tall, on two lines when one would be tiny.
    public static void Fit(MeshBuilder m, string s, Vector3 at, Vector3 right, float w, float h, uint face)
    {
        s = s.ToUpperInvariant(); float one = MathF.Min(h * .92f, w / Hand.Width(s, 1)); var ws = s.Split(' '); if (one > h * .56f || ws.Length < 2) { Raised(m, s, at, right, one, face); return; }
        int cut = Enumerable.Range(1, ws.Length - 1).MinBy(i => MathF.Max(Hand.Width(string.Join(' ', ws[..i]), 1), Hand.Width(string.Join(' ', ws[i..]), 1))); string a = string.Join(' ', ws[..cut]), b = string.Join(' ', ws[cut..]); float two = MathF.Min(h * .50f, w / MathF.Max(Hand.Width(a, 1), Hand.Width(b, 1))); if (two <= one) { Raised(m, s, at, right, one, face); return; }
        Raised(m, a, at + new Vector3(0, h * .245f, 0), right, two, face); Raised(m, b, at - new Vector3(0, h * .245f, 0), right, two, face);
    }
    /// Gold rails, end blocks and a cornice round a name board. `On` gives a point from metres along, height and metres out.
    public static void Board(MeshBuilder m, Func<float, float, float, Vector3> On, Vector2 d, float s0, float s1, float y0, float y1, float deep, uint board, uint trim)
    {
        void Bx(float a, float b, float lo, float hi, float from, float to, uint c, float rad = .02f) => m.Soft(On((a + b) / 2, (lo + hi) / 2, (from + to) / 2), d, (b - a) / 2, (hi - lo) / 2, (to - from) / 2, rad, c, Mat.Plain);
        Bx(s0, s1, y0, y1, 0, deep, board, .03f); Bx(s0 - .02f, s1 + .02f, y0 - .02f, y0 + .055f, 0, deep + .045f, trim); Bx(s0 - .02f, s1 + .02f, y1 - .055f, y1 + .02f, 0, deep + .045f, trim); Bx(s0 - .09f, s1 + .09f, y1 + .02f, y1 + .13f, 0, deep + .15f, trim, .04f);
        foreach (var (a, b) in new[] { (s0 - .09f, s0 + .10f), (s1 - .10f, s1 + .09f) }) { Bx(a, b, y0 - .10f, y1 + .03f, 0, deep + .075f, trim, .04f); var c = On((a + b) / 2, (y0 + y1) / 2, deep + .075f); m.Blob(c, new(.055f, .055f, .055f), 2, board, Mat.Plain); }
    }
    /// The emblem out over the pavement on a curled iron arm.
    public static void Hang(MeshBuilder m, Vector3 wall, Vector3 o, string kind, float size)
    {
        uint iron = M.Hex(0x3a3040), gold = M.Hex(0xe8a82c); float r = .16f + size * .5f; var up = Vector3.UnitY; var tip = wall + o * (r + size * .42f); m.Cylinder(wall, tip, .035f, .028f, 8, iron, Mat.Plain); m.Blob(tip, new(.055f, .055f, .055f), 2, gold, Mat.Plain); m.Cylinder(wall - up * .22f, wall + up * .20f, .055f, .055f, 8, iron, Mat.Plain);
        var last = wall - up * .20f; for (int i = 1; i <= 8; i++) { float t = i / 8f, a = t * 1.57f; var q = wall + o * (r * .62f * MathF.Sin(a)) - up * (.20f * MathF.Cos(a)); m.Cylinder(last, q, .020f, .020f, 6, iron, Mat.Plain, false); last = q; }
        var c = wall + o * r - up * (.10f + size * .60f); foreach (float k in new[] { -.22f, .22f }) m.Cylinder(wall + o * (r + k * size), c + o * (k * size) + up * size * .30f, .012f, .012f, 5, iron, Mat.Plain, false); Emblems.Stamp(m, kind, c, o, size);
    }
    /// A striped blind with a scalloped edge.
    public static void Blind(MeshBuilder m, Func<float, float, float, Vector3> On, float s0, float w, float y, float reach, uint a, uint b)
    {
        int n = Math.Max(4, (int)(w / .42f)); float back = .16f, fall = .42f;
        for (int q = 0; q < n; q++)
        {
            float x0 = s0 + w * q / n, x1 = s0 + w * (q + 1) / n; uint c = q % 2 == 0 ? a : b; Vector3 At(float x, float t) => On(x, y - fall * t * t * .55f - fall * t * .45f, back + (reach - back) * t);
            for (int i = 0; i < 3; i++) m.Quad(At(x0, (i + 1) / 3f), At(x1, (i + 1) / 3f), At(x1, i / 3f), At(x0, i / 3f), c, Mat.Plain);
            float yb = y - fall, mid = (x0 + x1) / 2, rad = (x1 - x0) / 2; var hub = On(mid, yb, reach); for (int i = 0; i < 6; i++) { float t0 = M.Pi + i * M.Pi / 6, t1 = t0 + M.Pi / 6; m.Tri(hub, On(mid + MathF.Cos(t0) * rad, yb + MathF.Sin(t0) * rad * .9f, reach), On(mid + MathF.Cos(t1) * rad, yb + MathF.Sin(t1) * rad * .9f, reach), c, Mat.Plain, default, default, default); }
        }
    }
}

public sealed partial class World
{
    static readonly uint[] TrimCols = [0xf2c14e, 0xf7ecd0, 0xe9a23b, 0xf7ecd0];
    /// Everything on one shop's front apart from its glass and its door, which the interiors need to know about.
    void Dress(MeshBuilder det, MeshBuilder m, Func<float, float, float, Vector3> On, Vector2 d, Vector2 o, float s0, float w, float y, float eave, string? nm, Look lk, uint fc, uint fr, uint ink, float ds, float door, List<(float s, float w)> glass)
    {
        var r = new Random((int)(On(s0, 0, 0).X * 13 + On(s0, 0, 0).Z * 57)); bool unit = Sim.IsUnit(nm); uint trim = M.Hex((int)TrimCols[r.Next(4)]), stone = M.Hex(0xd8b684), pale = Mix(fr, 0xffffffff, .28f), deepc = Mix(fr, 0xff000000, .30f); var o3 = V3(o, 0); var d3 = V3(d, 0); string kind = Emblems.For(nm), say = lk.label ?? nm ?? "";
        void Bx(float a, float b, float lo, float hi, float from, float to, uint c, float rad = .015f, Mat mt = Mat.Plain) => det.Soft(On((a + b) / 2, (lo + hi) / 2, (from + to) / 2), d, (b - a) / 2, (hi - lo) / 2, (to - from) / 2, rad, c, mt, 1);
        float b0 = y + 2.38f, b1 = MathF.Min(y + 3.10f, eave - .12f); Signwriter.Board(det, On, d, s0 - .06f, s0 + w + .06f, b0, b1, .20f, fc, trim);
        foreach (float px in new[] { s0 - .15f, s0 + w - .07f }) { Bx(px, px + .22f, y + .30f, b0 - .06f, 0, .17f, stone, .03f); Bx(px - .03f, px + .25f, y - .3f, y + .32f, 0, .22f, Mix(stone, 0xff5a4a6a, .25f), .04f); Bx(px - .03f, px + .25f, b0 - .20f, b0 - .06f, 0, .24f, stone, .04f); }
        foreach (var (g, gw) in glass)
        { // a sill to lean on, panels below, and proper bars between the panes
            int bays = det.Rough ? 1 : Math.Max(1, (int)MathF.Round(gw / 1.5f)); Bx(g, g + gw, y - .3f, y + .10f, 0, .12f, deepc); Bx(g - .02f, g + gw + .02f, y + .38f, y + .46f, 0, .20f, trim, .03f); for (int i = 0; i < bays; i++) { float a = g + gw * i / bays, b = g + gw * (i + 1) / bays; Bx(a + .10f, b - .10f, y + .15f, y + .34f, .05f, .095f, pale, .02f); }
            for (int i = 0; i <= bays; i++) { float x = g + gw * i / bays; Bx(x - .035f, x + .035f, y + .44f, b0, .04f, .115f, fr, .02f); } Bx(g, g + gw, y + 1.89f, y + 1.95f, .04f, .105f, fr, .02f);
        }
        if (door > 0) { Bx(ds + .13f, ds + door - .13f, y + .07f, y + .20f, .06f, .085f, trim); float hx = ds + door * .84f; det.Cylinder(On(hx, y + .85f, .12f), On(hx, y + 1.25f, .12f), .017f, .017f, 7, trim, Mat.Plain); foreach (float hy in new[] { .88f, 1.22f }) det.Cylinder(On(hx, y + hy, .06f), On(hx, y + hy, .12f), .012f, .012f, 5, trim, Mat.Plain, false); Bx(ds - .06f, ds + door + .06f, y - .3f, y + .015f, 0, .34f, stone, .03f); }
        if (nm == null) { float mid = s0 + w / 2; Bx(mid - .75f, mid + .75f, b0 + .10f, b1 - .10f, .20f, .25f, M.Hex(0xfaf6ea), .02f); Signwriter.Raised(det, "To let", On(mid, (b0 + b1) / 2, .25f), d3, .36f, M.Hex(0xd8352a), .02f); return; }
        float badge = w > 3.4f ? .62f : 0; Signwriter.Fit(det, say, On(s0 + w / 2 + badge * .5f, (b0 + b1) / 2, .20f), d3, w - .45f - badge * 1.25f, b1 - b0 - .10f, ink); if (badge > 0) Emblems.Stamp(det, kind, On(s0 + .46f, (b0 + b1) / 2, .27f), d3, badge * .92f);
        bool awn = w > 3 && (lk.awning ?? r.Next(5) < 2 && !unit); if (lk.shutter == true) Bx(s0, s0 + w, y + 2.16f, y + 2.38f, 0, .24f, lk.front != null ? fr : M.Hex(0x9a9d9f), .03f); if (awn) Signwriter.Blind(det, On, s0 + .05f, w - .1f, b0 - .02f, 1.05f, fc, M.Hex(0xfbf0d8));
        if (lk.hanging ?? true) { float size = MathF.Min(1.02f, MathF.Max(.62f, (eave - b1 + .55f) * .60f)), hy = MathF.Min(b1 + .30f + size * 1.05f, eave - .12f); if (hy - size * 1.15f < y + 2.15f) size = MathF.Max(.5f, (hy - y - 2.15f) / 1.15f); Signwriter.Hang(det, On(s0 + w - .12f, hy, 0), o3, kind, size); }
        // lamps over the board, lit after dark
        int lamps = det.Rough ? 0 : w > 6 ? 3 : 2; for (int i = 0; i < lamps; i++) { float x = s0 + w * (i + .5f) / lamps; var a = On(x, b1 + .20f, .02f); var b = On(x, b1 + .42f, .34f); var c = On(x, b1 + .30f, .56f); uint iron = M.Hex(0x3a3040); det.Cylinder(a, b, .018f, .018f, 6, iron, Mat.Plain, false); det.Cylinder(b, c, .018f, .018f, 6, iron, Mat.Plain, false); det.Cylinder(c, c - new Vector3(0, .13f, 0) + o3 * .02f, .035f, .12f, 10, trim, Mat.Plain, false); det.Blob(c - new Vector3(0, .12f, 0), new(.055f, .045f, .055f), 1, M.Hex(0xffdf9a), Mat.NightGlow); }
        if (!det.Rough && glass.Count > 0 && glass.MaxBy(g => g.w) is var big && big.w > 1.6f) Outside(det, On, d, o, kind, ds < big.s ? big.s + big.w - .45f : big.s + .45f, ds < big.s ? -1 : 1, r);
    }
    /// What the shop has put out on the pavement, tight under its window.
    void Outside(MeshBuilder m, Func<float, float, float, Vector3> On, Vector2 d, Vector2 o, string kind, float s, int way, Random r)
    {
        Vector3 At(float k, float outw, float h) { var q = On(s + way * k, 0, outw); return new(q.X, map.Ground(new(q.X, q.Z)) + h, q.Z); } uint wood = M.Hex(0xb87a42), iron = M.Hex(0x4a3a44); float R() => (float)r.NextDouble();
        void Barrel(float k) { m.Cylinder(At(k, .42f, 0), At(k, .42f, .32f), .19f, .24f, 14, wood, Mat.Plain, false); m.Cylinder(At(k, .42f, .32f), At(k, .42f, .64f), .24f, .19f, 14, wood, Mat.Plain); foreach (float h in new[] { .12f, .50f }) m.Cylinder(At(k, .42f, h), At(k, .42f, h + .05f), .232f, .238f, 14, iron, Mat.Plain, false); }
        void Crate(float k, uint c, float h0) { m.Soft(At(k, .40f, h0 + .13f), d, .27f, .13f, .20f, .02f, wood, Mat.Plain, 1); for (int i = 0; i < 8; i++) m.Blob(At(k - .18f + .12f * (i % 4), .32f + .15f * (i / 4), h0 + .27f), new(.075f, .07f, .075f), 1, c, Mat.Plain); }
        void Tub(float k, bool tall) { m.Cylinder(At(k, .38f, 0), At(k, .38f, .34f), .15f, .21f, 12, M.Hex(0xc4683c), Mat.Plain); if (tall) { m.Blob(At(k, .38f, .62f), new(.25f, .30f, .25f), 2, M.Hex(0x4c9a34), Mat.Plain); return; } for (int i = 0; i < 9; i++) { float a = i * 2.4f, q = .05f + .14f * MathF.Sqrt(i / 9f); var p = At(k, .38f, .42f + .12f * R()) + new Vector3(MathF.Cos(a) * q, 0, MathF.Sin(a) * q); m.Blob(p, new(.06f, .05f, .06f), 1, M.Hex(new[] { 0xff6a9a, 0xffd23c, 0xf4f0ff, 0xe0502c }[i % 4]), Mat.Plain); m.Blob(p - new Vector3(0, .09f, 0), new(.07f, .07f, .07f), 1, M.Hex(0x4c9a34), Mat.Plain); } }
        switch (kind)
        {
            case "pint": Barrel(0); Barrel(.54f); break;
            case "basket": Crate(0, M.Hex(0xe0402c), 0); Crate(.60f, M.Hex(0xf4a020), 0); Crate(.30f, M.Hex(0x7ac040), .27f); break;
            case "flower": Tub(0, false); Tub(.46f, false); Tub(.92f, false); break;
            case "wheel": for (int i = 0; i < 4; i++) m.Cylinder(At(0, .42f, i * .19f), At(0, .42f, i * .19f + .17f), .30f, .30f, 16, M.Hex(i % 2 == 0 ? 0x34303a : 0x433d4a), Mat.Plain); break;
            case "brush": case "spanner": for (int i = 0; i < 3; i++) m.Cylinder(At(i * .34f, .36f, 0), At(i * .34f, .36f, .28f), .14f, .15f, 12, M.Hex(new[] { 0x2fb0d8, 0xffc93a, 0xe0502c }[i]), Mat.Plain); break;
            default: if (r.Next(3) == 0) break; Tub(0, r.Next(2) == 0); break;
        }
    }
}

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// What makes the cars cartoon cars: goggling lamps, fat bumpers, swollen arches, and the odd ones out that are built by hand.
public static partial class Detailed
{
    const uint Clear = 0xffffffff; static readonly uint Dark = M.Hex(0x2d242a), Chrome = M.Hex(0xe6bd69), Cream = M.Hex(0xfdf3dc);
    static void Lamp(MeshBuilder m, Vector3 p, float r, bool front, bool far = false) { if (far) { m.Box(p, Vector2.UnitX, r * .85f, r * .85f, r * .45f, Clear, front ? Mat.HeadLamp : Mat.TailLamp); return; } if (simple) { float s = front ? -1 : 1; m.Cylinder(p + X(0, 0, -s * r * .5f), p + X(0, 0, s * r * .30f), r * 1.22f, r * 1.22f, 16, front ? Clear : Dark, front ? Mat.Paint : Mat.Solid); m.Blob(p + X(0, 0, s * r * .25f), X(r, r, r * .55f), 2, Clear, front ? Mat.HeadLamp : Mat.TailLamp); return; } FineLamp(m, p, r, front); }
    /// A lip that follows the wheel arch.
    static void Arch(MeshBuilder m, float sd, float x, float y, float z, float r, float wide, float thick, uint col, Mat mat, float from = -.05f, float to = 1.05f)
    {
        const int n = 12; Vector3 At(int i, float rr, float xx) { float a = M.Lerp(from, to, i / (float)n) * M.Pi; return X(sd * xx, y + MathF.Sin(a) * rr, z + MathF.Cos(a) * rr); }
        for (int i = 0; i < n; i++) { float a = x - wide, b = x; m.Quad(At(i, r + thick, a), At(i, r + thick, b), At(i + 1, r + thick, b), At(i + 1, r + thick, a), col, mat); m.Quad(At(i, r, b), At(i, r + thick, b), At(i + 1, r + thick, b), At(i + 1, r, b), col, mat); m.Quad(At(i, r, a), At(i, r, b), At(i + 1, r, b), At(i + 1, r, a), col, mat); }
    }
    /// One side's lamps, bumpers and arches, on any body made from a Shape.
    static void Trim(MeshBuilder m, CarSpec s, Func<float, int, float, Vector3> P, int sd, float L, float W, float wb, float R, bool far)
    {
        var k = s.Kind; bool van = k is CarKind.Van or CarKind.IceCream, truck = k == CarKind.Pickup, flat = k is CarKind.Sports or CarKind.Rocket; uint arch = k is CarKind.Pickup or CarKind.Van or CarKind.Mini ? Dark : Clear; var mat = arch == Dark ? Mat.Solid : Mat.Paint;
        if (!far) foreach (float wz in new[] { -wb, wb }) Arch(m, sd, W * 1.055f + .035f, s.WheelR, wz, R - .01f, .13f, .055f, arch, mat);
        float y = P(-L * .97f, 5, 0).Y - (flat ? .02f : .06f), r = k switch { CarKind.Mini => .17f, CarKind.Pickup or CarKind.Van or CarKind.IceCream => .165f, CarKind.Sports or CarKind.Rocket => .11f, CarKind.Muscle => .125f, _ => .145f };
        if (k == CarKind.Nova) { SquareLamps(m, P, sd, L, W, far); if (sd > 0) NovaBumpers(m, L, W, far); return; }
        Lamp(m, X(sd * W * (flat ? .66f : .60f), y, -L * (flat ? .965f : .985f)), r, true, far); if (k == CarKind.Muscle) Lamp(m, X(sd * W * .34f, y, -L * .99f), .095f, true, far);
        float ty = P(L * .97f, 5, 0).Y - .10f; if (van || truck) { m.Box(X(sd * W * (truck ? .70f : .85f), ty - .12f, L + .012f), Vector2.UnitX, .080f, .19f, .012f, Dark, Mat.Solid, true); m.Box(X(sd * W * (truck ? .70f : .85f), ty - .12f, L + .022f), Vector2.UnitX, .068f, .178f, .014f, Clear, Mat.TailLamp, true); } else Lamp(m, X(sd * W * .62f, ty, L * .985f), k == CarKind.Muscle ? .085f : .10f, false, far); if (k is CarKind.Muscle or CarKind.Sports) Lamp(m, X(sd * W * .36f, ty, L * .99f), .08f, false, far);
        if (sd < 0) return; uint bump = k is CarKind.Muscle or CarKind.Mini or CarKind.Saloon or CarKind.IceCream ? Chrome : Dark; float by = truck ? .58f : .42f, bh = truck ? .13f : .105f;
        if (far || simple) { m.Blob(X(0, by, -L - .01f), X(W * .95f, bh, .12f), 1, bump, Mat.Solid); m.Blob(X(0, by + .04f, L + .01f), X(W * .95f, bh, .12f), 1, bump, Mat.Solid); } else { Bumper(m, W, L, by, bh * .88f, -1, bump); Bumper(m, W, L, by + .04f, bh * .88f, 1, bump); }
        if (!far) foreach (int q in new[] { -1, 1 }) Pipe(m, q * W * .5f, .28f, L, k is CarKind.Muscle or CarKind.Sports ? .068f : .046f);
    }
    /// Oblong eighties lamps with the indicators on the corners.
    static void SquareLamps(MeshBuilder m, Func<float, int, float, Vector3> P, int sd, float L, float W, bool far)
    {
        float y = P(-L * .985f, 5, 0).Y - .075f, z = -L * .985f; m.Box(X(sd * W * .60f, y, z), Vector2.UnitX, .175f, .098f, .05f, Dark, Mat.Solid, true); m.Box(X(sd * W * .60f, y, z - .045f), Vector2.UnitX, .155f, .080f, .02f, Clear, Mat.HeadLamp, true); m.Box(X(sd * W * .845f, y, z + .035f), Vector2.UnitX, .038f, .080f, .06f, Amber, Mat.Solid, true);
        if (!far && !simple) for (int i = -2; i <= 2; i++) m.Box(X(sd * W * .60f + i * .052f, y, z - .066f), Vector2.UnitX, .004f, .076f, .003f, Steel, Mat.Solid, true);
        float ty = P(L * .97f, 5, 0).Y - .13f; m.Box(X(sd * W * .70f, ty, L * .99f), Vector2.UnitX, .135f, .095f, .045f, Dark, Mat.Solid, true); m.Box(X(sd * W * .67f, ty, L * .99f + .04f), Vector2.UnitX, .085f, .082f, .015f, Clear, Mat.TailLamp, true); m.Box(X(sd * W * .67f + sd * .108f, ty, L * .99f + .04f), Vector2.UnitX, .020f, .082f, .015f, Amber, Mat.Solid, true);
    }
    /// Square plastic bumpers, spot lamps in front and one fat pipe.
    static void NovaBumpers(MeshBuilder m, float L, float W, bool far)
    {
        foreach (int e in new[] { -1, 1 }) { m.Box(X(0, .43f, e * (L + .035f)), Vector2.UnitX, W * .93f, .095f, .085f, Dark, Mat.Solid, true); foreach (int q in new[] { -1, 1 }) m.Box(X(q * W * .93f, .43f, e * (L - .13f)), Vector2.UnitX, .05f, .095f, .20f, Dark, Mat.Solid, true); m.Box(X(0, .475f, e * (L + .124f)), Vector2.UnitX, W * .90f, .012f, .004f, M.Hex(0xd8161c), Mat.Solid, true); }
        m.Box(X(0, .290f, -L + .005f), Vector2.UnitX, W * .90f, .060f, .085f, Clear, Mat.Paint, true); if (far) return; foreach (int q in new[] { -1, 1 }) Lamp(m, X(q * .30f, .66f, -L - .07f), .085f, true); Pipe(m, W * .52f, .27f, L, .062f);
    }
    /// Stripes, spoilers, cones and fins.
    static void Dress(MeshBuilder m, CarSpec s, Func<float, int, float, Vector3> P, float L, float W)
    {
        uint white = M.Hex(0xfff8ea); void Stripe(float x0, float x1, uint c, float a = -.95f, float b = .97f) { const int n = 36; for (int i = 0; i < n; i++) { float z0 = M.Lerp(a, b, i / (float)n) * L, z1 = M.Lerp(a, b, (i + 1) / (float)n) * L, y0 = P(z0, 12, 0).Y + .012f, y1 = P(z1, 12, 0).Y + .012f; if (MathF.Abs(y1 - y0) / (z1 - z0) > .36f) continue; foreach (int q in new[] { -1, 1 }) m.Quad(X(q * x0, y0, z0), X(q * x1, y0, z0), X(q * x1, y1, z1), X(q * x0, y1, z1), c, Mat.Solid); } }
        switch (s.Kind)
        {
            case CarKind.Nova: // red flash down each side, black lip on the tailgate
                foreach (int q in new[] { -1, 1 }) for (int i = 0; i < 40; i++) { float z0 = M.Lerp(-.93f, .95f, i / 40f) * L, z1 = M.Lerp(-.93f, .95f, (i + 1) / 40f) * L; void Band(int j, float u, float v, uint c) { Vector3 A(float z, float t) { var w = Vector3.Lerp(P(z, j, .007f), P(z, j + 1, .007f), t); return X(w.X * q, w.Y, w.Z); } if (q > 0) m.Quad(A(z1, u), A(z0, u), A(z0, v), A(z1, v), c, Mat.Solid); else m.Quad(A(z0, u), A(z1, u), A(z1, v), A(z0, v), c, Mat.Solid); } Band(4, .10f, .55f, M.Hex(0xd8161c)); Band(4, .68f, .86f, Dark); }
                { float z = L * .90f, y = P(L * .80f, 12, 0).Y + .03f; m.Box(X(0, y, L * .82f), Vector2.UnitX, W * .72f, .022f, .13f, Dark, Mat.Solid, true); foreach (int q in new[] { -1, 1 }) m.Box(X(q * W * .66f, y - .05f, z - .10f), Vector2.UnitX, .03f, .06f, .10f, Dark, Mat.Solid, true); } break;
            case CarKind.Mini: Stripe(.10f, .26f, white, -.92f, .5f); m.Box(X(0, 1.52f, .15f), Vector2.UnitX, .50f, .02f, .02f, Chrome, Mat.Solid, true); m.Box(X(0, 1.52f, .65f), Vector2.UnitX, .50f, .02f, .02f, Chrome, Mat.Solid, true); m.Box(X(.05f, 1.62f, .40f), Vector2.UnitX, .34f, .09f, .22f, M.Hex(0x9a5a2c), Mat.Solid, true); break;
            case CarKind.Muscle: Stripe(.09f, .30f, white); m.Box(X(0, 1.10f, -L * .52f), Vector2.UnitX, .26f, .09f, .34f, Clear, Mat.Paint, true); m.Box(X(0, 1.12f, -L * .52f - .345f), Vector2.UnitX, .22f, .05f, .01f, Dark, Mat.Solid, true); foreach (int q in new[] { -1, 1 }) m.Box(X(q * W * .60f, 1.16f, L - .20f), Vector2.UnitX, .03f, .10f, .10f, Dark, Mat.Solid, true); m.Box(X(0, 1.27f, L - .16f), Vector2.UnitX, W * .86f, .028f, .17f, Clear, Mat.Paint, true); break;
            case CarKind.Pickup: m.Box(X(0, 1.235f, L * .56f), Vector2.UnitX, W * .76f, .012f, L * .37f, Dark, Mat.Solid, true); foreach (int q in new[] { -1, 1 }) { m.Cylinder(X(q * W * .84f, 1.30f, L * .18f), X(q * W * .84f, 1.30f, L * .96f), .035f, .035f, 8, Chrome, Mat.Solid); m.Cylinder(X(q * .62f, 1.24f, L * .24f), X(q * .56f, 1.94f, L * .20f), .045f, .045f, 8, Dark, Mat.Solid); Lamp(m, X(q * .34f, 2.02f, L * .18f), .10f, true); } m.Cylinder(X(-.56f, 1.93f, L * .20f), X(.56f, 1.93f, L * .20f), .045f, .045f, 8, Dark, Mat.Solid); m.Box(X(.25f, 1.38f, L * .72f), Vector2.UnitX, .34f, .15f, .28f, M.Hex(0xa8703a), Mat.Solid, true); break;
            case CarKind.Rocket: Stripe(.10f, .26f, white, -.90f, .97f); foreach (int q in new[] { -1, 1 }) { Vector3 a = X(q * W * .80f, 1.0f, L * .35f), b = X(q * W * .86f, 1.02f, L * .98f), c = X(q * W * .98f, 1.62f, L * 1.10f), d = X(q * W * .96f, 1.60f, L * .90f); var o = X(.03f, 0, 0); m.Quad(a - o, b - o, c - o, d - o, Clear, Mat.Paint); m.Quad(a + o, b + o, c + o, d + o, Clear, Mat.Paint); m.Quad(a - o, a + o, d + o, d - o, Clear, Mat.Paint); m.Quad(d - o, d + o, c + o, c - o, white, Mat.Solid); m.Quad(c - o, c + o, b + o, b - o, Clear, Mat.Paint); m.Cylinder(X(q * .36f, .66f, L * .80f), X(q * .36f, .66f, L + .22f), .20f, .24f, 16, Chrome, Mat.Solid, false); m.Cylinder(X(q * .36f, .66f, L + .10f), X(q * .36f, .66f, L + .12f), .20f, .20f, 16, M.Hex(0xff7a1c), Mat.Glow); } break;
            case CarKind.IceCream:
                uint pink = M.Hex(0xff8fb4), wafer = M.Hex(0xe0a050); foreach (int q in new[] { -1, 1 }) { m.Box(X(q * (W * 1.0f + .012f), 1.02f, L * .18f), Vector2.UnitX, .012f, .09f, L * .70f, pink, Mat.Solid, true); m.Box(X(q * (W * .94f + .01f), 1.56f, L * .30f), Vector2.UnitX, .035f, .30f, .78f, Dark, Mat.CarGlass, true); for (int i = 0; i < 6; i++) { float z0 = L * .30f - .84f + i * .28f; m.Quad(X(q * W * .92f, 1.97f, z0), X(q * W * .92f, 1.97f, z0 + .28f), X(q * (W * .92f + .42f), 1.78f, z0 + .28f), X(q * (W * .92f + .42f), 1.78f, z0), i % 2 == 0 ? pink : white, Mat.Solid); } }
                m.Cylinder(X(0, 2.05f, -L * .22f), X(0, 2.80f, -L * .22f), .07f, .30f, 14, wafer, Mat.Solid); m.Blob(X(0, 2.92f, -L * .22f), X(.36f, .22f, .36f), 3, white, Mat.Solid); m.Blob(X(0, 3.14f, -L * .22f), X(.27f, .19f, .27f), 3, pink, Mat.Solid); m.Blob(X(0, 3.33f, -L * .22f), X(.16f, .17f, .16f), 2, white, Mat.Solid); m.Box(X(.17f, 3.26f, -L * .22f), new Vector2(.8f, .6f), .05f, .26f, .05f, M.Hex(0x5a3018), Mat.Solid, true); break;
        }
    }
    static void Seat(MeshBuilder m, float x, float y, float z, uint c) { m.Box(X(x, y, z), Vector2.UnitX, .22f, .09f, .24f, c, Mat.Solid, true); m.Box(X(x, y + .32f, z + .24f), Vector2.UnitX, .22f, .32f, .07f, c, Mat.Solid, true); m.Cylinder(X(x, y + .36f, z - .52f), X(x, y + .40f, z - .47f), .19f, .19f, 14, Dark, Mat.Solid, false); m.Cylinder(X(x, y + .16f, z - .78f), X(x, y + .37f, z - .50f), .025f, .025f, 6, Dark, Mat.Solid); }
    /// Where a driver sits in the cars that show one.
    public static Vector3 DriverAt(CarKind k) => k switch { CarKind.HotRod => X(.0f, .66f, .62f), CarKind.Moped => X(0, .80f, .30f), CarKind.Motorbike => X(0, .88f, .34f), CarKind.Buggy => X(.24f, .60f, .42f), CarKind.MilkFloat => X(.0f, .74f, -1.18f), CarKind.Bus => X(.6f, 1.2f, -4.6f), _ => ShellSeat(k) };
    /// Cars that aren't a smooth shell.
    static MeshBuilder? Custom(CarSpec s)
    {
        if (!s.Open) return null; var m = new MeshBuilder(); float L = s.Len / 2, W = s.Wid / 2, wb = s.Base / 2; uint red = M.Hex(0x8c2a22), white = M.Hex(0xfff8ea);
        void Pipe(Vector3 a, Vector3 b, float r, uint c) => m.Cylinder(a, b, r, r, 8, c, Mat.Solid);
        switch (s.Kind)
        {
            case CarKind.HotRod:
                Models.Shell(m, [new(-.18f, .40f), new(1.55f, .44f), new(1.98f, .62f), new(1.92f, .98f), new(1.45f, 1.12f), new(1.0f, 1.06f), new(.95f, .80f), new(.25f, .80f), new(.20f, 1.04f), new(-.18f, 1.06f)], .66f, .06f, Clear, Mat.Paint); foreach (int q in new[] { -1, 1 })
                {
                    m.Box(X(q * .60f, .95f, .60f), Vector2.UnitX, .06f, .14f, .42f, Clear, Mat.Paint, true); m.Box(X(q * .32f, .42f, -.6f), Vector2.UnitX, .05f, .07f, 1.25f, Dark, Mat.Solid, true); for (int i = 0; i < 4; i++) { float z = -1.22f + i * .24f; Pipe(X(q * .28f, .78f, z), X(q * .60f, .74f, z + .05f), .05f, Chrome); Pipe(X(q * .60f, .75f, z + .05f), X(q * .72f, .42f, z + .20f), .05f, Chrome); } Pipe(X(q * .72f, .40f, -1.05f), X(q * .74f, .36f, .15f), .075f, Chrome);
                    for (int i = 0; i < 3; i++) m.Tri(X(q * .674f, .52f + i * .16f, -.14f), X(q * .674f, .66f + i * .16f, -.14f), X(q * .674f, .56f + i * .17f, .95f - i * .16f), i == 1 ? M.Hex(0xffd21f) : M.Hex(0xff7a1c), Mat.Solid); Lamp(m, X(q * .52f, .92f, -1.62f), .15f, true); Pipe(X(q * .32f, .60f, -1.52f), X(q * .52f, .86f, -1.55f), .03f, Chrome); Lamp(m, X(q * .42f, .80f, 1.99f), .08f, false); m.Box(X(q * (W - .30f), s.WheelR, -wb), Vector2.UnitX, .30f, .035f, .035f, Dark, Mat.Solid, true); m.Box(X(q * (W - .30f), .46f, wb), Vector2.UnitX, .30f, .06f, .06f, Dark, Mat.Solid, true);
                }
                m.Box(X(0, .70f, -.86f), Vector2.UnitX, .30f, .26f, .52f, M.Hex(0x4a4e56), Mat.Solid, true); m.Box(X(0, 1.06f, -.86f), Vector2.UnitX, .20f, .12f, .34f, Chrome, Mat.Solid, true); m.Box(X(0, 1.27f, -.92f), Vector2.UnitX, .26f, .10f, .22f, Clear, Mat.Paint, true); m.Box(X(0, 1.27f, -1.145f), Vector2.UnitX, .21f, .06f, .01f, Dark, Mat.Solid, true); m.Box(X(0, .76f, -1.62f), Vector2.UnitX, .30f, .38f, .10f, Clear, Mat.Paint, true); for (int i = -3; i <= 3; i++) m.Box(X(i * .07f, .76f, -1.73f), Vector2.UnitX, .018f, .32f, .012f, Chrome, Mat.Solid, true);
                m.Quad(X(-.58f, 1.05f, .02f), X(.58f, 1.05f, .02f), X(.52f, 1.40f, .22f), X(-.52f, 1.40f, .22f), Dark, Mat.CarGlass); Pipe(X(-.53f, 1.41f, .22f), X(.53f, 1.41f, .22f), .025f, Chrome); Seat(m, 0, .72f, .66f, red); m.Box(X(0, .62f, 2.02f), Vector2.UnitX, .22f, .055f, .01f, M.Hex(0xf0c21c), Mat.Solid, true); return m;
            case CarKind.Buggy:
                Models.Shell(m, [new(-1.45f, .40f), new(1.35f, .42f), new(1.50f, .72f), new(1.05f, .90f), new(.75f, .66f), new(.0f, .66f), new(-.22f, .96f), new(-1.10f, .92f), new(-1.62f, .62f)], .56f, .07f, Clear, Mat.Paint); m.Box(X(0, .70f, 1.10f), Vector2.UnitX, .34f, .22f, .34f, M.Hex(0x4a4e56), Mat.Solid, true); foreach (int q in new[] { -1, 1 })
                {
                    Pipe(X(q * .56f, .86f, -.20f), X(q * .46f, 1.52f, .14f), .045f, white); Pipe(X(q * .46f, 1.52f, .14f), X(q * .46f, 1.52f, .80f), .045f, white); Pipe(X(q * .46f, 1.52f, .80f), X(q * .54f, .80f, 1.42f), .045f, white); Pipe(X(q * .46f, 1.52f, .80f), X(q * .54f, .60f, .70f), .04f, white); foreach (float z in new[] { -wb, wb }) { Arch(m, q, W + .04f, s.WheelR, z, s.WheelR + .08f, .34f, .045f, Clear, Mat.Paint, .08f, .92f); m.Box(X(q * (W - .34f), s.WheelR, z), Vector2.UnitX, .26f, .035f, .05f, Dark, Mat.Solid, true); } Lamp(m, X(q * .34f, .82f, -1.44f), .16f, true); Lamp(m, X(q * .24f, 1.63f, .12f), .11f, true); Lamp(m, X(q * .40f, .78f, 1.50f), .075f, false); Pipe(X(q * .30f, .60f, 1.40f), X(q * .36f, .94f, 1.72f), .055f, Chrome);
                }
                Pipe(X(-.46f, 1.52f, .14f), X(.46f, 1.52f, .14f), .045f, white); Pipe(X(-.46f, 1.52f, .80f), X(.46f, 1.52f, .80f), .045f, white); Pipe(X(-.5f, .52f, -1.72f), X(.5f, .52f, -1.72f), .05f, Chrome); m.Cylinder(X(0, 1.02f, -.86f), X(0, 1.16f, -.88f), .30f, .30f, 16, Dark, Mat.Solid); m.Cylinder(X(0, 1.16f, -.88f), X(0, 1.18f, -.88f), .17f, .17f, 12, Chrome, Mat.Solid); Seat(m, .24f, .64f, .42f, Dark); Seat(m, -.24f, .64f, .42f, Dark); m.Box(X(0, .55f, 1.52f), Vector2.UnitX, .22f, .05f, .01f, M.Hex(0xf0c21c), Mat.Solid, true); return m;
            default: // milk float
                Models.Shell(m, [new(-L, .30f), new(-.78f, .30f), new(-.78f, .72f), new(-1.55f, .72f), new(-1.62f, 1.06f), new(-L + .06f, 1.06f), new(-L - .02f, .7f)], .82f, .07f, Clear, Mat.Paint); m.Box(X(0, .54f, .62f), Vector2.UnitX, .84f, .10f, 1.46f, white, Mat.Solid, true); m.Box(X(0, .34f, .1f), Vector2.UnitX, .55f, .12f, 1.5f, Dark, Mat.Solid, true); m.Box(X(0, 1.98f, .02f), Vector2.UnitX, .88f, .07f, L - .02f, Clear, Mat.Paint, true); m.Box(X(0, 2.06f, .02f), Vector2.UnitX, .78f, .03f, L - .16f, white, Mat.Solid, true);
                foreach (int q in new[] { -1, 1 }) { foreach (float z in new[] { -L + .10f, -.74f, L - .14f }) m.Box(X(q * .78f, 1.32f, z), Vector2.UnitX, .035f, .64f, .035f, white, Mat.Solid, true); Lamp(m, X(q * .52f, .74f, -L + .0f), .15f, true); Lamp(m, X(q * .62f, .54f, L - .02f), .07f, false); foreach (float z in new[] { -wb, wb }) Arch(m, q, W + .03f, s.WheelR, z, s.WheelR + .05f, .2f, .05f, Clear, Mat.Paint, .05f, .95f); }
                m.Quad(X(-.74f, 1.08f, -L + .05f), X(.74f, 1.08f, -L + .05f), X(.74f, 1.86f, -L + .16f), X(-.74f, 1.86f, -L + .16f), Dark, Mat.CarGlass); m.Box(X(0, 1.30f, -.72f), Vector2.UnitX, .76f, .62f, .03f, Clear, Mat.Paint, true); Seat(m, 0, .78f, -1.14f, red); m.Blob(X(0, .42f, -L - .01f), X(.80f, .09f, .10f), 2, Chrome, Mat.Solid); m.Box(X(0, .44f, L + .10f), Vector2.UnitX, .24f, .055f, .01f, M.Hex(0xf0c21c), Mat.Solid, true);
                for (int i = 0; i < 5; i++) for (int j = 0; j < 3; j++) for (int k = 0; k < 2; k++) { if ((i * 7 + j * 3 + k * 5) % 9 == 0 && k == 1) continue; var c = X((j - 1) * .52f, .76f + k * .36f, -.36f + i * .50f); uint cc = new[] { M.Hex(0x2f6fd0), M.Hex(0xe8462c), M.Hex(0xffc82e) }[(i + j + k) % 3]; m.Box(c, Vector2.UnitX, .23f, .11f, .21f, cc, Mat.Solid, true); if (k == 1 || (i * 7 + j * 3 + 5) % 9 == 0) for (int b = 0; b < 4; b++) { var q = c + X((b % 2 - .5f) * .22f, .11f, (b / 2 - .5f) * .20f); m.Cylinder(q, q + X(0, .13f, 0), .07f, .045f, 7, white, Mat.Solid, false); m.Cylinder(q + X(0, .13f, 0), q + X(0, .16f, 0), .05f, .05f, 7, M.Hex(0x5aa0e8), Mat.Solid); } }
                return m;
        }
    }
}

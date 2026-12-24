using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

public enum CarKind { Hatch, Saloon, Estate, Van, Bus, Sports, Police, Mini, Muscle, Pickup, IceCream, HotRod, MilkFloat, Buggy, Rocket, Nova }
/// Dirt is how little a car minds leaving the road, Tough divides the damage it takes, Tall is where its roof is, Open means the driver shows.
public sealed record CarSpec(CarKind Kind, float Len, float Wid, float Base, float Mass, float Power, float MaxForce, float Top, float Grip, float WheelR, string Name, float Dirt = 0, float Tough = 1, float Tall = 1.4f, bool Open = false, float Tank = 1);

/// Low-poly procedural models. Local space: -z forward, +x right, y up from the road.
public static class Models
{
    public static readonly CarSpec[] Specs = [
        new(CarKind.Hatch, 3.95f, 1.70f, 2.50f, 1080, 44000, 3700, 45, 1.0f, .36f, "Hatchback"), new(CarKind.Saloon, 4.65f, 1.80f, 2.80f, 1480, 84000, 5200, 58, 1.05f, .37f, "Saloon"),
        new(CarKind.Estate, 4.60f, 1.80f, 2.75f, 1520, 72000, 4900, 52, 1.0f, .37f, "Estate"), new(CarKind.Van, 5.20f, 1.98f, 3.20f, 1950, 70000, 5400, 42, .85f, .40f, "Van", 0, 1, 2), new(CarKind.Bus, 10.6f, 2.5f, 5.6f, 11800, 150000, 15000, 25, .75f, .48f, "Bus", 0, 1, 4.2f),
        new(CarKind.Sports, 4.20f, 1.84f, 2.56f, 1180, 128000, 7400, 66, 1.14f, .38f, "Sports car"), new(CarKind.Police, 4.65f, 1.80f, 2.80f, 1500, 104000, 6800, 62, 1.10f, .37f, "Police car"),
        new(CarKind.Mini, 3.05f, 1.56f, 1.98f, 720, 36000, 2900, 41, 1.14f, .34f, "Mini", 0, .8f), new(CarKind.Muscle, 4.85f, 1.96f, 2.95f, 1650, 150000, 8200, 64, .96f, .42f, "Muscle car", 0, 1.5f),
        new(CarKind.Pickup, 5.10f, 1.98f, 3.20f, 2050, 110000, 7800, 48, .92f, .46f, "Pickup", .65f, 2, 1.8f), new(CarKind.IceCream, 5.20f, 2.0f, 3.10f, 2100, 80000, 6000, 41, .86f, .40f, "Ice cream van", 0, 1.5f, 2.9f),
        new(CarKind.HotRod, 4.10f, 1.86f, 2.70f, 980, 150000, 7000, 70, 1.0f, .36f, "Hot rod", 0, .7f, 1.4f, true), new(CarKind.MilkFloat, 4.20f, 1.72f, 2.40f, 1500, 26000, 3300, 17, .95f, .32f, "Milk float", .1f, 1.2f, 2, true),
        new(CarKind.Buggy, 3.50f, 1.86f, 2.30f, 780, 62000, 4300, 47, 1.04f, .44f, "Dune buggy", 1, .9f, 1.5f, true), new(CarKind.Rocket, 4.70f, 1.94f, 2.90f, 1250, 180000, 7900, 78, 1.15f, .40f, "Rocket car", 0, 1.2f),
        new(CarKind.Nova, 3.66f, 1.60f, 2.34f, 800, 70000, 4300, 52, 1.24f, .34f, "Hot hatch", .1f, 1.1f, 1.36f)];
    public static CarSpec Spec(CarKind k) => Specs[(int)k];
    static Vector3 X(float x, float y, float z) => new(x, y, z);

    /// Extrudes a (z,y) outline across the car with a chamfer so edges catch the light.
    internal static void Shell(MeshBuilder m, Vector2[] o, float hw, float bevel, uint col, Mat mat, Func<Vector2, float>? half = null)
    {
        var c = Vector2.Zero; foreach (var p in o) c += p; c /= o.Length; int n = o.Length; Vector2 In(Vector2 p) => p + M.Norm(c - p) * bevel;
        float H(Vector2 p) => half?.Invoke(p) ?? hw;
        for (int i = 0; i < n; i++)
        {
            var a = o[i]; var b = o[(i + 1) % n]; float ha = H(a), hb = H(b); var ai = In(a); var bi = In(b);
            m.Quad(X(-ha + bevel, a.Y, a.X), X(ha - bevel, a.Y, a.X), X(hb - bevel, b.Y, b.X), X(-hb + bevel, b.Y, b.X), col, mat);
            m.Quad(X(ha - bevel, a.Y, a.X), X(ha, ai.Y, ai.X), X(hb, bi.Y, bi.X), X(hb - bevel, b.Y, b.X), col, mat); m.Quad(X(-hb + bevel, b.Y, b.X), X(-hb, bi.Y, bi.X), X(-ha, ai.Y, ai.X), X(-ha + bevel, a.Y, a.X), col, mat);
            var ci = X(H(c), c.Y, c.X); m.Tri(ci, X(hb, bi.Y, bi.X), X(ha, ai.Y, ai.X), col, mat); ci.X = -ci.X; m.Tri(ci, X(-ha, ai.Y, ai.X), X(-hb, bi.Y, bi.X), col, mat);
        }
    }
    public static MeshBuilder Car(CarSpec s)
    {
        var m = new MeshBuilder(); float L = s.Len / 2, W = s.Wid / 2, wb = s.Base / 2; uint white = M.Rgba(1, 1, 1), dark = M.Hex(0x16171a), plateW = M.Hex(0xf2f2ee), plateY = M.Hex(0xf0c21c);
        if (s.Kind == CarKind.Bus)
        {
            Shell(m, [new(-L, .35f), new(L, .35f), new(L, 4.0f), new(L - .25f, 4.25f), new(-L + .7f, 4.25f), new(-L + .15f, 3.6f), new(-L, 2.2f)], W, .1f, white, Mat.Paint); uint band = M.Hex(0xe9e6dd);
            foreach (int sd in new[] { -1, 1 })
            {
                float x = sd * (W + .012f); void Side(float z0, float z1, float y0, float y1, uint c, Mat mt, float e = 0) { var a = X(x + sd * e, y0, z0); var b = X(x + sd * e, y0, z1); var cc = X(x + sd * e, y1, z1); var d = X(x + sd * e, y1, z0); if (sd > 0) m.Quad(b, a, d, cc, c, mt); else m.Quad(a, b, cc, d, c, mt); }
                Side(-L + .5f, L - .5f, 1.25f, 2.05f, dark, Mat.CarGlass); Side(-L + .6f, L - .4f, 2.85f, 3.6f, dark, Mat.CarGlass); Side(-L + .3f, L - .2f, 2.25f, 2.65f, band, Mat.Solid); for (float z = -L + 2; z < L - .8f; z += 1.45f) { Side(z, z + .09f, 1.25f, 2.05f, dark, Mat.Solid, .006f); Side(z, z + .09f, 2.85f, 3.6f, dark, Mat.Solid, .006f); }
                if (sd < 0) Side(-L + .35f, -L + 1.5f, .45f, 2.05f, dark, Mat.CarGlass, .01f);
            }
            m.Quad(X(W - .15f, 1.0f, -L - .02f), X(-W + .15f, 1.0f, -L - .02f), X(-W + .15f, 2.15f, -L - .02f), X(W - .15f, 2.15f, -L - .02f), dark, Mat.CarGlass); m.Quad(X(W - .2f, 2.95f, -L + .02f), X(-W + .2f, 2.95f, -L + .02f), X(-W + .2f, 3.6f, -L + .13f), X(W - .2f, 3.6f, -L + .13f), dark, Mat.CarGlass);
            m.Quad(X(.8f, 2.32f, -L - .03f), X(-.8f, 2.32f, -L - .03f), X(-.8f, 2.66f, -L - .0f), X(.8f, 2.66f, -L - .0f), dark, Mat.Solid); m.Quad(X(-W + .3f, 2.9f, L + .02f), X(W - .3f, 2.9f, L + .02f), X(W - .3f, 3.6f, L + .02f), X(-W + .3f, 3.6f, L + .02f), dark, Mat.CarGlass);
        }
        else
        {
            // body side outline (z,y), front at -L
            bool van = s.Kind == CarKind.Van; float bonnet = van ? 1.05f : .88f, belt = van ? 1.12f : .95f, top = van ? 2.0f : s.Kind == CarKind.Hatch ? 1.46f : 1.44f;
            Shell(m, [new(-L + .05f, .22f), new(L - .06f, .24f), new(L, .55f), new(L - .05f, belt - .06f), new(L - .25f, belt), new(-L * (van ? .55f : .36f), belt), new(-L + .22f, bonnet - .1f), new(-L, .55f)], W, .09f, white, Mat.Paint);
            float zf = van ? -L * .60f : -L * .40f, zr = s.Kind switch { CarKind.Saloon => L * .62f, CarKind.Hatch => L * .93f, _ => L * .97f }, rf = zf + (van ? .75f : .85f), rr = zr - (s.Kind switch { CarKind.Saloon => .75f, CarKind.Hatch => .45f, CarKind.Van => .05f, _ => .3f });
            float bw = W - .07f, tw = W - (van ? .16f : .24f); // cabin: painted shell with glass laid on
            Vector3 P(float x, float y, float z) => X(x, y, z); var a0 = P(-bw, belt - .02f, zf); var a1 = P(bw, belt - .02f, zf); var a2 = P(bw, belt - .02f, zr); var a3 = P(-bw, belt - .02f, zr); var b0 = P(-tw, top, rf); var b1 = P(tw, top, rf); var b2 = P(tw, top, rr); var b3 = P(-tw, top, rr);
            m.Quad(a1, a0, b0, b1, white, Mat.Paint); m.Quad(a3, a2, b2, b3, white, Mat.Paint); m.Quad(a2, a1, b1, b2, white, Mat.Paint); m.Quad(a0, a3, b3, b0, white, Mat.Paint); m.Quad(b3 + X(0, .035f, 0) + X(.12f, 0, -.1f), b2 + X(-.12f, .035f, -.1f), b1 + X(-.12f, .035f, .1f), b0 + X(.12f, .035f, .1f), white, Mat.Paint);
            m.Quad(b3, b2, b2 + X(-.12f, .035f, -.1f), b3 + X(.12f, .035f, -.1f), white, Mat.Paint); m.Quad(b2, b1, b1 + X(-.12f, .035f, .1f), b2 + X(-.12f, .035f, -.1f), white, Mat.Paint); m.Quad(b1, b0, b0 + X(.12f, .035f, .1f), b1 + X(-.12f, .035f, .1f), white, Mat.Paint); m.Quad(b0, b3, b3 + X(.12f, .035f, -.1f), b0 + X(.12f, .035f, .1f), white, Mat.Paint);
            void Pane(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u0, float u1, float v0, float v1) { Vector3 B(float u, float v) => Vector3.Lerp(Vector3.Lerp(p0, p1, u), Vector3.Lerp(p3, p2, u), v); var n = Vector3.Normalize(Vector3.Cross(p1 - p0, p3 - p0)) * .012f; m.Quad(B(u0, v0) + n, B(u1, v0) + n, B(u1, v1) + n, B(u0, v1) + n, dark, Mat.CarGlass); }
            Pane(a1, a0, b0, b1, .06f, .94f, .08f, .92f); if (!van) Pane(a3, a2, b2, b3, .08f, .92f, .15f, .9f); else { Pane(a3, a2, b2, b3, .1f, .47f, .5f, .9f); Pane(a3, a2, b2, b3, .53f, .9f, .5f, .9f); }
            float[] cuts = van ? [.02f, .27f] : s.Kind == CarKind.Estate ? [.06f, .40f, .43f, .72f, .75f, .95f] : [.07f, .50f, .54f, .92f];
            for (int i = 0; i < cuts.Length; i += 2) { Pane(a0, a3, b3, b0, cuts[i], cuts[i + 1], .1f, .9f); Pane(a2, a1, b1, b2, 1 - cuts[i + 1], 1 - cuts[i], .1f, .9f); }
            foreach (int sd in new[] { -1, 1 }) { m.Box(X(sd * (W + .07f), belt + .05f, zf + .42f), Vector2.UnitX, .09f, .06f, .05f, white, Mat.Paint, true); m.Box(X(sd * (W - .02f), .27f, 0), Vector2.UnitX, .03f, .06f, wb - .4f, dark, Mat.Solid); }
            m.Box(X(0, .36f, -L), Vector2.UnitX, W - .1f, .1f, .035f, dark, Mat.Solid, true); m.Box(X(0, .36f, L), Vector2.UnitX, W - .1f, .1f, .035f, dark, Mat.Solid, true); m.Box(X(0, .60f, -L + .0f), Vector2.UnitX, W * .42f, .06f, .03f, dark, Mat.Solid, true);
        }
        float hy = s.Kind == CarKind.Bus ? .75f : .64f, ze = L + (s.Kind == CarKind.Bus ? .03f : .01f), lw = .18f;
        foreach (int sd in new[] { -1, 1 })
        {
            float x = sd * (W - .27f); m.Box(X(x, hy, -ze + .03f), Vector2.UnitX, lw, .075f, .045f, white, Mat.HeadLamp, true); float th = s.Kind is CarKind.Van or CarKind.Estate or CarKind.Bus ? .2f : .1f; m.Box(X(sd * (W - .15f), hy + .1f, ze - .04f), Vector2.UnitX, .1f, th, .05f, white, Mat.TailLamp, true);
            foreach (float wz in new[] { -wb, wb }) m.Cylinder(X(sd * (W - .28f), s.WheelR + .03f, wz), X(sd * (W + .006f), s.WheelR + .03f, wz), s.WheelR + .07f, s.WheelR + .07f, 18, M.Hex(0x0a0a0b), Mat.Solid);
        }
        m.Box(X(0, .42f, -L - .045f), Vector2.UnitX, .26f, .055f, .01f, plateW, Mat.Solid); m.Box(X(0, s.Kind == CarKind.Bus ? .6f : .70f, L + .02f), Vector2.UnitX, .26f, .055f, .012f, plateY, Mat.Solid);
        return m;
    }
    /// Unit wheel (radius 1, width 1), axle along x: a fat balloon tyre with five thick spokes.
    public static MeshBuilder Wheel()
    {
        var m = new MeshBuilder(); uint tyre = M.Hex(0x18181c), rim = M.Hex(0x34363c), alloy = M.Hex(0xd6d9de); m.Cylinder(X(-.34f, 0, 0), X(.34f, 0, 0), 1, 1, 22, tyre, Mat.Solid, false);
        foreach (int s in new[] { -1, 1 }) { m.Cylinder(X(s * .34f, 0, 0), X(s * .5f, 0, 0), 1, .84f, 22, tyre, Mat.Solid, false); m.Cylinder(X(s * .5f, 0, 0), X(s * .47f, 0, 0), .84f, .60f, 22, tyre, Mat.Solid, false); m.Cylinder(X(s * .36f, 0, 0), X(s * .40f, 0, 0), .62f, .62f, 16, rim, Mat.Solid); for (int i = 0; i < 5; i++) { float a = i * M.Tau / 5; var d = X(0, MathF.Cos(a), MathF.Sin(a)); var w = X(0, -MathF.Sin(a), MathF.Cos(a)) * .15f; var o = X(s * .47f, 0, 0); m.Quad(o + w, o - w, o - w * .7f + d * .60f, o + w * .7f + d * .60f, alloy, Mat.Solid); } m.Cylinder(X(s * .40f, 0, 0), X(s * .54f, 0, 0), .20f, .14f, 10, alloy, Mat.Solid); }
        return m;
    }
    /// Limb with its pivot at the origin, hanging down 1 unit.
    public static MeshBuilder Limb() { var m = new MeshBuilder(); m.Cylinder(X(0, 0, 0), X(0, -1, 0), .55f, .38f, 7, M.Rgba(1, 1, 1), Mat.Plain); return m; }
    public static MeshBuilder Torso()
    { var m = new MeshBuilder(); uint c = M.Rgba(1, 1, 1); Vector3[] R(float y, float w, float d) => Enumerable.Range(0, 8).Select(i => { float a = (i + .5f) * M.Tau / 8; return X(MathF.Cos(a) * w, y, MathF.Sin(a) * d); }).ToArray(); var rs = new[] { R(0, .17f, .11f), R(.12f, .17f, .115f), R(.42f, .215f, .125f), R(.54f, .19f, .10f), R(.60f, .07f, .07f) };
        for (int k = 0; k < rs.Length - 1; k++) for (int i = 0; i < 8; i++) { int j = (i + 1) % 8; m.Quad(rs[k][j], rs[k][i], rs[k + 1][i], rs[k + 1][j], c, Mat.Plain); } return m; }
    public static MeshBuilder Head() { var m = new MeshBuilder(); m.Blob(X(0, .12f, 0), X(.085f, .115f, .1f), 2, M.Rgba(1, 1, 1), Mat.Plain); m.Cylinder(X(0, -.06f, 0), X(0, .06f, 0), .05f, .05f, 7, M.Rgba(1, 1, 1), Mat.Plain); return m; }
    public static MeshBuilder Hair() { var m = new MeshBuilder(); m.Blob(X(0, .16f, .02f), X(.096f, .095f, .108f), 2, M.Rgba(1, 1, 1), Mat.Plain); return m; }
    public static MeshBuilder Tree(int kind, bool near)
    {
        var m = new MeshBuilder(); var r = new Random(kind * 31 + 7); uint bark = M.Hex(0x4a3b2d), leaf = M.Hex(new[] { 0x5d7a34, 0x4c6b2c, 0x6d8038, 0x587331, 0x7d8a3f, 0x455f2e }[kind % 6]); float H = 5.5f + kind % 3 * .9f;
        m.Cylinder(X(0, -.4f, 0), X(0, H * .62f, 0), .2f, .09f, near ? 7 : 4, bark, Mat.Plain, false);
        if (kind == 5) { for (int i = 0; i < (near ? 4 : 2); i++) { float t = near ? i / 4f : i / 2f; m.Cylinder(X(0, 1 + t * 5.5f, 0), X(0, 3.8f + t * 5.5f, 0), 1.9f * (1 - t * .65f), .05f, near ? 10 : 6, leaf, Mat.Leaf, false); } return m; }
        if (!near) { m.Blob(X(0, H * .78f, 0), X(2.2f, 2.3f, 2.2f), 1, leaf, Mat.Leaf, .13f, kind); return m; }
        for (int i = 0; i < 7; i++) { float a = i * 2.4f + kind, q = i == 0 ? 0 : 1.15f; float s = i == 0 ? 1.75f : 1.0f + (float)r.NextDouble() * .5f; m.Blob(X(MathF.Cos(a) * q, H * .78f + (i == 0 ? .3f : (float)r.NextDouble() * 2.2f - 1.1f), MathF.Sin(a) * q), X(s, s * .88f, s), 2, leaf, Mat.Leaf, .16f, i + kind * 3); }
        return m;
    }
}

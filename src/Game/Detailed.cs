using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Close-up models: lofted, smooth-shaded car bodies, people and foliage. Models.cs holds the cheap versions used at a distance.
public static class Detailed
{
    static Vector3 X(float x, float y, float z) => new(x, y, z);
    static float Key(float[] k, float t) { for (int i = 2; i < k.Length; i += 2) if (t <= k[i]) { float a = M.Clamp((t - k[i - 2]) / MathF.Max(k[i] - k[i - 2], 1e-5f), 0, 1); return M.Lerp(k[i - 1], k[i + 1], a); } return k[^1]; }
    /// Key lookup averaged over a short window, which rounds the corners of the line.
    static float Soft(float[] k, float t, float w) { float s = 0; for (int i = -3; i <= 3; i++) s += Key(k, t + i * w / 3); return s / 7; }

    /// Smooth-shaded grid; `mat` picks colour and material per cell, null leaves a hole.
    static void Grid(MeshBuilder m, Vector3[,] p, Func<int, int, (uint, Mat)?> mat, bool wrap = false)
    {
        int a = p.GetLength(0), b = p.GetLength(1); var n = new Vector3[a, b];
        for (int i = 0; i < a; i++) for (int j = 0; j < b; j++) { var u = p[Math.Min(i + 1, a - 1), j] - p[Math.Max(i - 1, 0), j]; var v = wrap ? p[i, j == b - 1 ? 1 : j + 1] - p[i, j == 0 ? b - 2 : j - 1] : p[i, Math.Min(j + 1, b - 1)] - p[i, Math.Max(j - 1, 0)]; var c = Vector3.Cross(u, v); n[i, j] = c.LengthSquared() > 1e-12f ? Vector3.Normalize(c) : Vector3.UnitY; }
        // point every normal outwards, whichever way round the grid was built
        float sum = 0; var ctr = new Vector3[a]; for (int i = 0; i < a; i++) { if (wrap) { for (int j = 0; j < b - 1; j++) ctr[i] += p[i, j] / (b - 1); } else ctr[i] = X(0, .6f, p[i, 0].Z); for (int j = 0; j < b; j++) sum += Vector3.Dot(n[i, j], p[i, j] - ctr[i]); }
        if (sum < 0) for (int i = 0; i < a; i++) for (int j = 0; j < b; j++) n[i, j] = -n[i, j];
        for (int i = 0; i < a - 1; i++) for (int j = 0; j < b - 1; j++)
        {
            if (mat(i, j) is not { } q) continue; uint k = (uint)m.V.Count; m.V.Add(new(p[i, j], n[i, j], new(0, 0), q.Item1, q.Item2)); m.V.Add(new(p[i + 1, j], n[i + 1, j], new(1, 0), q.Item1, q.Item2)); m.V.Add(new(p[i + 1, j + 1], n[i + 1, j + 1], new(1, 1), q.Item1, q.Item2)); m.V.Add(new(p[i, j + 1], n[i, j + 1], new(0, 1), q.Item1, q.Item2)); foreach (uint z in new uint[] { 0, 1, 2, 0, 2, 3 }) m.I.Add(k + z);
        }
    }

    // ------------------------------------------------------------ cars
    sealed record Shape(float[] Deck, float[] Roof, float[] Pillars, float[] Doors, float GlassEnd);
    static readonly Dictionary<CarKind, Shape> Shapes = new()
    { // z as a fraction of half-length (front -1), then height in metres
        [CarKind.Hatch] = new([-1, .66f, -.94f, .76f, -.45f, .93f, 0, .94f, .9f, 1.0f, 1, .92f], [-1, .66f, -.94f, .76f, -.47f, .94f, .0f, 1.41f, .3f, 1.47f, .68f, 1.42f, .93f, 1.0f, 1, .92f], [.12f, .17f, .60f, .70f], [-.36f, .15f, .62f], .9f),
        [CarKind.Saloon] = new([-1, .64f, -.95f, .74f, -.42f, .91f, 0, .93f, .65f, .98f, .95f, .97f, 1, .88f], [-1, .64f, -.95f, .74f, -.42f, .92f, -.05f, 1.37f, .18f, 1.43f, .38f, 1.38f, .70f, 1.0f, .95f, .97f, 1, .88f], [.10f, .15f, .47f, .52f], [-.34f, .13f, .50f], .68f),
        [CarKind.Estate] = new([-1, .65f, -.95f, .75f, -.43f, .92f, 0, .94f, .9f, 1.0f, 1, .92f], [-1, .65f, -.95f, .75f, -.43f, .93f, -.05f, 1.40f, .2f, 1.46f, .84f, 1.42f, .97f, 1.02f, 1, .92f], [.10f, .15f, .48f, .54f], [-.35f, .13f, .51f], .93f),
        [CarKind.Van] = new([-1, .80f, -.95f, .95f, -.72f, 1.10f, 0, 1.14f, 1, 1.12f], [-1, .80f, -.95f, .95f, -.72f, 1.12f, -.42f, 1.84f, -.25f, 1.96f, .9f, 1.97f, 1, 1.93f], [-.08f, 1.1f, 2, 3], [-.52f, -.10f], .0f),
    };
    public static MeshBuilder Car(CarSpec s)
    {
        if (s.Kind == CarKind.Bus) return Models.Car(s);
        var m = new MeshBuilder(); var sh = Shapes[s.Kind]; bool van = s.Kind == CarKind.Van; float L = s.Len / 2, W = s.Wid / 2, wb = s.Base / 2, R = s.WheelR + .055f; uint paint = M.Rgba(1, 1, 1), dark = M.Hex(0x141517), chrome = M.Hex(0xb4b8bc);
        float[] plan = van ? [-1, .84f, -.93f, .95f, -.75f, 1, .97f, 1, 1, .97f] : [-1, .74f, -.95f, .87f, -.8f, .965f, -.5f, 1, .5f, 1, .82f, .97f, .96f, .89f, 1, .80f];
        var zs = new List<float>(); for (int i = 0; i <= 74; i++) zs.Add(M.Lerp(-L, L, i / 74f)); foreach (float w in new[] { -wb, wb }) foreach (int q in new[] { -1, 1 }) zs.Add(w + q * MathF.Sqrt(R * R - .01f)); foreach (float q in new[] { -.985f, -.96f, .96f, .985f }) zs.Add(q * L); zs.Sort(); int nz = zs.Count;
        float Bottom(float z) { float y = .21f + .09f * M.Smooth(.86f, 1, MathF.Abs(z / L)); foreach (float w in new[] { -wb, wb }) { float d = R * R - (z - w) * (z - w); if (d > 0) y = MathF.Max(y, s.WheelR + MathF.Sqrt(d)); } return y; }
        const int NP = 13; Vector3 P(float z, int j, float o = 0)
        {
            float t = z / L, b = Soft(sh.Deck, t, .035f), r = MathF.Max(Soft(sh.Roof, t, .045f), b), y0 = Bottom(z), w = W * Soft(plan, t, .02f), g = M.Smooth(.02f, .35f, r - b); float top = van ? .86f : .70f;
            (float x, float y) q = j switch { 0 => (.93f, y0), 1 => (.985f, y0 + .035f), 2 => (1, M.Lerp(y0, b, .3f)), 3 => (1.0f, M.Lerp(y0, b, .55f)), 4 => (.985f, M.Lerp(y0, b, .78f)), 5 => (.965f, b - .045f), 6 => (.925f, b), 7 => (M.Lerp(.87f, .905f, g), M.Lerp(b, r, .05f)), 8 => (M.Lerp(.80f, (.9f + top) / 2 + .015f, g), M.Lerp(b, r, .5f)), 9 => (M.Lerp(.70f, top + .02f, g), M.Lerp(b, r, .9f)), 10 => (M.Lerp(.55f, top - .05f, g), M.Lerp(b, r, .985f)), 11 => (top * .5f, r + .012f), _ => (0, r + .018f) };
            return X(q.x * w + o, q.y + (j > 6 ? .03f * (1 - q.x * q.x) * (1 - g) : 0), z);
        }
        foreach (int sd in new[] { -1, 1 })
        {
            var p = new Vector3[nz, NP]; for (int i = 0; i < nz; i++) for (int j = 0; j < NP; j++) { var q = P(zs[i], j); p[i, j] = X(q.X * sd, q.Y, q.Z); }
            Grid(m, p, (i, j) =>
            {
                float t = (zs[i] + zs[i + 1]) / 2 / L, b = Soft(sh.Deck, t, .035f), r = Soft(sh.Roof, t, .045f), slope = (Soft(sh.Roof, t + .02f, .045f) - Soft(sh.Roof, t - .02f, .045f)) / (.04f * L);
                if (j == 0) return (dark, Mat.Solid);
                if (j is 3 or 4 && t < -.83f && !van || van && j is 3 or 4 && t < -.9f) return (paint, Mat.HeadLamp); if (j is 3 or 4 && t > (van ? .97f : .90f)) return (paint, Mat.TailLamp);
                if (j is 7 or 8 && r - b > .16f && t < sh.GlassEnd) { for (int k = 0; k + 1 < sh.Pillars.Length; k += 2) if (t > sh.Pillars[k] && t < sh.Pillars[k + 1]) return (van ? paint : dark, van ? Mat.Paint : Mat.Solid); return (dark, Mat.CarGlass); }
                if (j >= 10 && t > -.78f && MathF.Abs(slope) > .38f && r - b > .05f && (t < 0 || t < .97f && !van)) return (dark, Mat.CarGlass); if (j == 6 && r - b > .12f && !van) return (dark, Mat.Solid); return (paint, Mat.Paint);
            });
            // nose and tail
            foreach (int e in new[] { 0, nz - 1 }) for (int j = 0; j < NP - 1; j++) { var a = p[e, j]; var b = p[e, j + 1]; m.Quad(X(0, a.Y, a.Z), a, b, X(0, b.Y, b.Z), j < 2 ? dark : paint, j < 2 ? Mat.Solid : Mat.Paint); }
            // shut lines, handles, mirrors
            void Seam(float z, int j0, int j1) { for (int j = j0; j < j1; j++) { var a = P(z - .006f, j, .004f); var b = P(z + .006f, j, .004f); var c = P(z + .006f, j + 1, .004f); var d = P(z - .006f, j + 1, .004f); m.Quad(X(a.X * sd, a.Y, a.Z), X(b.X * sd, b.Y, b.Z), X(c.X * sd, c.Y, c.Z), X(d.X * sd, d.Y, d.Z), dark, Mat.Solid); } }
            foreach (float d in sh.Doors) Seam(d * L, 1, 7); for (int i = 1; i < sh.Doors.Length; i++) { float hz = sh.Doors[i] * L - .16f; var h = P(hz, 5, .012f); m.Box(X(h.X * sd, h.Y - .05f, hz), Vector2.UnitX, .014f, .016f, .075f, paint, Mat.Paint, true); }
            float mz = (van ? -.60f : -.31f) * L; var mp = P(mz, 7); m.Blob(X((mp.X + .10f) * sd, mp.Y + .07f, mz), X(.11f, van ? .13f : .075f, .055f), 2, paint, Mat.Paint); m.Quad(X((mp.X + .02f) * sd, mp.Y + .02f, mz + .056f), X((mp.X + .18f) * sd, mp.Y + .02f, mz + .056f), X((mp.X + .18f) * sd, mp.Y + .12f, mz + .056f), X((mp.X + .02f) * sd, mp.Y + .12f, mz + .056f), dark, Mat.CarGlass); m.Box(X((mp.X + .02f) * sd, mp.Y + .02f, mz), Vector2.UnitX, .05f, .015f, .025f, dark, Mat.Solid, true);
            float hy = P(-L, 4).Y; m.Box(X(sd * W * .52f, hy - .03f, -L - .004f), Vector2.UnitX, W * .19f, .05f, .012f, paint, Mat.HeadLamp, true); float ty = P(L, 4).Y; m.Box(X(sd * W * (van ? .86f : .62f), ty - (van ? .1f : .02f), L + .004f), Vector2.UnitX, van ? .06f : W * .15f, van ? .2f : .065f, .012f, paint, Mat.TailLamp, true); m.Box(X(sd * W * .56f, .37f, -L - .004f), Vector2.UnitX, .07f, .035f, .012f, chrome, Mat.Solid, true);
            m.Box(X(sd * W * .5f, .30f, L - .04f), Vector2.UnitX, .035f, .02f, .05f, M.Hex(0x55585b), Mat.Solid, true);
        }
        m.Box(X(0, .5f, 0), Vector2.UnitX, W - .3f, .25f, L * .72f, dark, Mat.Solid, true); m.Box(X(0, .43f, 0), Vector2.UnitX, W - .27f, .2f, L - .16f, dark, Mat.Solid, true);
        float gy = P(-L, 3).Y; m.Box(X(0, gy + .035f, -L - .004f), Vector2.UnitX, W * .30f, .055f, .012f, dark, Mat.Solid, true); m.Cylinder(X(0, gy + .045f, -L - .01f), X(0, gy + .045f, -L - .026f), .04f, .038f, 14, chrome, Mat.Solid); m.Box(X(0, .335f, -L - .004f), Vector2.UnitX, W * .42f, .05f, .012f, dark, Mat.Solid, true);
        m.Box(X(0, .435f, -L - .018f), Vector2.UnitX, .26f, .055f, .008f, M.Hex(0xf2f2ee), Mat.Solid); float py = van ? .52f : s.Kind == CarKind.Saloon ? .70f : .66f; m.Box(X(0, py, L + .012f), Vector2.UnitX, .26f, .055f, .008f, M.Hex(0xf0c21c), Mat.Solid); if (van) { m.Box(X(0, 1.1f, L + .004f), Vector2.UnitX, .008f, .75f, .004f, dark, Mat.Solid); foreach (int sd in new[] { -1, 1 }) m.Box(X(sd * .42f, 1.5f, L + .006f), Vector2.UnitX, .3f, .24f, .006f, dark, Mat.CarGlass); }
        else if (s.Kind == CarKind.Estate) foreach (int sd in new[] { -1, 1 }) m.Cylinder(X(sd * W * .66f, 1.47f, 0), X(sd * W * .66f, 1.46f, L * .75f), .014f, .014f, 6, chrome, Mat.Solid); m.Cylinder(X(0, Soft(sh.Roof, .1f, .04f), L * .45f), X(0, Soft(sh.Roof, .1f, .04f) + .2f, L * .56f), .006f, .003f, 5, dark, Mat.Solid);
        return m;
    }

    // ------------------------------------------------------------ people
    static void Rings(MeshBuilder m, (float y, float rx, float rz, float z)[] r, int seg, uint c, Mat mat = Mat.Plain)
    { var p = new Vector3[r.Length, seg + 1]; for (int i = 0; i < r.Length; i++) for (int j = 0; j <= seg; j++) { float a = j * M.Tau / seg; p[i, j] = X(MathF.Cos(a) * r[i].rx, r[i].y, MathF.Sin(a) * r[i].rz + r[i].z); } Grid(m, p, (_, _) => (c, mat), true); }
    static readonly uint White = M.Rgba(1, 1, 1);
    public static MeshBuilder Limb() { var m = new MeshBuilder(); Rings(m, [(.10f, .02f, .02f, 0), (.085f, .28f, .28f, 0), (.03f, .44f, .44f, 0), (-.08f, .49f, .50f, 0), (-.3f, .51f, .53f, 0), (-.6f, .48f, .49f, 0), (-.9f, .44f, .45f, 0), (-1.02f, .42f, .43f, 0), (-1.08f, .27f, .27f, 0), (-1.1f, .02f, .02f, 0)], 12, White); for (int i = 0; i < m.V.Count; i++) { var v = m.V[i]; if (v.P.Y > -1.03f) { var n = new Vector3(v.P.X, .1f * MathF.Sign(v.N.Y), v.P.Z); if (n.X * n.X + n.Z * n.Z > .01f) v.N = Vector3.Normalize(n); } m.V[i] = v; } return m; }
    public static MeshBuilder Torso()
    { var m = new MeshBuilder(); Rings(m, [(-.11f, .02f, .02f, 0), (-.10f, .168f, .118f, .004f), (0, .172f, .12f, .004f), (.14f, .155f, .108f, 0), (.30f, .176f, .118f, -.006f), (.42f, .198f, .122f, -.006f), (.50f, .205f, .108f, 0), (.555f, .165f, .088f, .006f), (.59f, .10f, .072f, .01f), (.625f, .068f, .066f, .006f), (.63f, .02f, .02f, 0)], 24, White);
      uint trim = M.Rgba(.62f, .62f, .66f), dark = M.Hex(0x23252b); Rings(m, [(-.125f, .160f, .112f, .004f), (-.120f, .176f, .126f, .004f), (-.060f, .177f, .126f, .004f), (-.055f, .165f, .115f, .004f)], 24, trim); Rings(m, [(.555f, .098f, .080f, .008f), (.600f, .082f, .078f, .008f), (.655f, .076f, .074f, .010f), (.650f, .062f, .060f, .010f), (.600f, .060f, .058f, .010f)], 20, trim);          // knitted hem and stand-up collar
      foreach (var (y0, y1, z0, z1) in new[] { (-.11f, .14f, -.123f, -.110f), (.14f, .24f, -.110f, -.121f), (.24f, .32f, -.121f, -.1275f), (.32f, .42f, -.1275f, -.1305f), (.42f, .47f, -.1305f, -.122f), (.47f, .56f, -.122f, -.086f) }) m.Quad(X(-.004f, y0, z0 - .002f), X(-.004f, y1, z1 - .002f), X(.004f, y1, z1 - .002f), X(.004f, y0, z0 - .002f), dark, Mat.Solid);
      return m; }
    public static MeshBuilder Coat() { var m = new MeshBuilder(); Rings(m, [(.14f, .165f, .118f, 0), (0, .183f, .135f, .004f), (-.18f, .195f, .148f, .004f), (-.34f, .205f, .155f, .006f)], 18, White); m.Box(X(0, .1f, -.128f), Vector2.UnitX, .006f, .22f, .004f, M.Hex(0x101114), Mat.Solid); return m; }
    /// Film anime face: narrow jaw, tall painted eyes with a lash line, the nose and mouth barely drawn.
    public static MeshBuilder Head()
    {
        var m = new MeshBuilder(); uint lash = M.Hex(0x1b1418), white = M.Hex(0xf1eeea), iris = M.Hex(0x4a3527), deep = M.Hex(0x20161a), glow = M.Hex(0x8a6a4c), mouth = M.Hex(0x9a5046); Rings(m, [(-.09f, .050f, .050f, .012f), (-.03f, .044f, .046f, .012f), (.05f, .043f, .046f, .012f)], 14, White);
        Rings(m, [(-.002f, .003f, .003f, -.062f), (.003f, .016f, .018f, -.058f), (.014f, .030f, .038f, -.044f), (.034f, .048f, .062f, -.026f), (.060f, .062f, .080f, -.012f), (.090f, .070f, .089f, -.005f), (.120f, .074f, .095f, -.002f), (.155f, .077f, .100f, .002f), (.190f, .072f, .094f, .006f), (.218f, .054f, .072f, .008f), (.236f, .026f, .034f, .008f), (.240f, .002f, .002f, .008f)], 28, White);
        m.Tri(X(-.0065f, .068f, -.0915f), X(.0065f, .068f, -.0915f), X(0, .086f, -.0955f), White, Mat.Plain); m.Tri(X(-.0065f, .068f, -.0915f), X(0, .064f, -.1035f), X(.0065f, .068f, -.0915f), White, Mat.Plain); m.Tri(X(-.0065f, .068f, -.0915f), X(0, .086f, -.0955f), X(0, .064f, -.1035f), White, Mat.Plain); m.Tri(X(.0065f, .068f, -.0915f), X(0, .064f, -.1035f), X(0, .086f, -.0955f), White, Mat.Plain);
        // eyes are flat paint wrapped on the face: z follows the head's own curve
        float Z(float x, float y) { float t = M.Clamp((y - .06f) / .06f, 0, 1.6f), rx = M.Lerp(.062f, .074f, MathF.Min(t, 1)), rz = M.Lerp(.080f, .095f, MathF.Min(t, 1)), z = M.Lerp(-.012f, -.002f, MathF.Min(t, 1)); return z - rz * MathF.Sqrt(MathF.Max(0, 1 - x * x / (rx * rx))); }
        void Oval(float cx, float cy, float rx, float ry, float lift, uint c, float flat = 1) { const int n = 14; var o = X(cx, cy, Z(cx, cy) - lift); for (int i = 0; i < n; i++) { Vector3 P(int k) { float a = k * M.Tau / n; float x = cx + MathF.Cos(a) * rx, y = cy + MathF.Sin(a) * ry * (MathF.Sin(a) > 0 ? flat : 1); return X(x, y, Z(x, y) - lift); } m.Tri(o, P(i), P(i + 1), c, Mat.Solid); m.Tri(o, P(i + 1), P(i), c, Mat.Solid); } }
        void Line((float x, float y, float w)[] p, float lift, uint c) { for (int i = 0; i + 1 < p.Length; i++) { Vector3 P(int k, float s) => X(p[k].x, p[k].y + p[k].w * s, Z(p[k].x, p[k].y) - lift); m.Quad(P(i, -1), P(i + 1, -1), P(i + 1, 1), P(i, 1), c, Mat.Solid); m.Quad(P(i, 1), P(i + 1, 1), P(i + 1, -1), P(i, -1), c, Mat.Solid); } }
        foreach (int s in new[] { -1, 1 })
        {
            float ex = s * .0315f, ey = .098f; Oval(ex, ey, .0150f, .0125f, .0008f, white, .85f); Oval(ex - s * .0005f, ey, .0088f, .0122f, .0016f, iris, .88f); Oval(ex - s * .0005f, ey - .0052f, .0062f, .0055f, .0020f, glow); Oval(ex - s * .0005f, ey + .001f, .0040f, .0062f, .0024f, deep); Oval(ex - .0030f, ey + .0055f, .0024f, .0030f, .0030f, white);
            Line([(ex - s * .0155f, ey + .0035f, .0008f), (ex - s * .009f, ey + .0100f, .0016f), (ex, ey + .0122f, .0020f), (ex + s * .010f, ey + .0092f, .0022f), (ex + s * .0175f, ey + .0030f, .0010f)], .0034f, lash); Line([(ex - s * .003f, ey - .0128f, .0003f), (ex + s * .006f, ey - .0120f, .0007f), (ex + s * .0125f, ey - .0070f, .0004f)], .0026f, lash);
            Line([(ex - s * .013f, ey + .0235f, .0009f), (ex, ey + .0275f, .0017f), (ex + s * .016f, ey + .0235f, .0005f)], .0022f, lash); m.Blob(X(s * .075f, .092f, .010f), X(.008f, .025f, .015f), 2, White, Mat.Plain);
        }
        Line([(-.0125f, .0385f, .0004f), (-.004f, .0375f, .0011f), (.004f, .0375f, .0011f), (.0125f, .0385f, .0004f)], .0030f, mouth); return m;
    }
    /// 0 layered crop, 1 long hair, 2 beanie. Hair is a close cap with tapered locks laid over it.
    public static MeshBuilder Hair(int kind)
    {
        var m = new MeshBuilder(); uint Strand = M.Rgba(1, 1, 1, .7f); var r = new Random(kind + 5); float R() => (float)r.NextDouble(); Vector3 On(float a, float t, float o) { float y = .150f + .100f * MathF.Cos(t), k = MathF.Sin(MathF.Min(t, 1.62f)); if (t > 1.57f) y = .150f - (t - 1.57f) * .105f; return X(MathF.Cos(a) * (.079f + o) * k, y + o * MathF.Max(0, MathF.Cos(t)), MathF.Sin(a) * (.103f + o) * k + .006f); }
        float Edge(float a) { float f = -MathF.Sin(a); return f > .45f ? 1.05f : f > .05f ? M.Lerp(1.75f, 1.05f, (f - .05f) / .40f) : 2.25f; }
        const int S = 28, T = 9; var cap = new Vector3[T, S + 1]; for (int i = 0; i < T; i++) for (int j = 0; j <= S; j++) { float a = j * M.Tau / S; cap[i, j] = On(a, .02f + (Edge(a) - .02f) * (1 - i / (T - 1f)), kind == 2 ? .010f : .007f); } Grid(m, cap, (_, _) => (Strand, Mat.Plain), true);
        if (kind == 2) { var hat = new Vector3[8, S + 1]; for (int i = 0; i < 8; i++) for (int j = 0; j <= S; j++) hat[i, j] = On(j * M.Tau / S, .02f + 1.16f * (1 - i / 7f), .017f + (i < 2 ? .007f : 0)); Grid(m, hat, (_, _) => (Strand, Mat.Plain), true); return m; }
        void Lock(float a, float t0, float t1, float w, float lift, float sweep, float drop = 0)
        { const int n = 7; Vector3 C(int i) { float u = i / (float)n; var q = On(a + sweep * u * u, M.Lerp(t0, t1, u), .009f + lift * MathF.Sin(u * 2.5f)); q.Y -= drop * u * u; return q; } for (int i = 0; i < n; i++) { float W(int k) { float u = k / (float)n; return w * MathF.Pow(MathF.Max(0, 1 - MathF.Pow(u, 2.2f)), .8f) * M.Smooth(-.25f, .3f, u) + .0004f; } var c0 = C(i); var c1 = C(i + 1); var o = Vector3.Normalize(c0 - X(0, .13f, .006f)); var side = Vector3.Normalize(Vector3.Cross(o, Vector3.Normalize(c1 - c0))); Vector3 l0 = c0 - side * W(i), r0 = c0 + side * W(i), l1 = c1 - side * W(i + 1), r1 = c1 + side * W(i + 1), h0 = c0 + o * W(i) * .38f, h1 = c1 + o * W(i + 1) * .38f; int k0 = m.V.Count; m.Quad(l0, h0, h1, l1, Strand, Mat.Plain); m.Quad(l1, h1, h0, l0, Strand, Mat.Plain); m.Quad(h0, r0, r1, h1, Strand, Mat.Plain); m.Quad(h1, r1, r0, h0, Strand, Mat.Plain); for (int k = k0; k < m.V.Count; k++) { var v = m.V[k]; float e = Vector3.Dot(v.P - (c0 + c1) / 2, side) / MathF.Max(W(i), .002f); v.N = Vector3.Normalize(Vector3.Normalize(v.P - X(0, .13f, .006f)) + side * M.Clamp(e, -1, 1) * .45f); m.V[k] = v; } } }
        float front = -M.Pi / 2; for (int i = 0; i < 9; i++) { float k = (i - 4) / 4f; Lock(front + k * .95f, .42f, 1.40f + .10f * R() + .22f * MathF.Abs(k) * MathF.Abs(k), .0165f + .004f * R(), .006f + .004f * R(), (k < -.2f ? -.22f : .26f) * (.5f + R() * .7f)); }
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 2; i++) Lock(front + s * (1.12f + i * .28f), .55f, kind == 1 ? 2.35f : 1.98f - i * .05f, .015f, .005f, s * .08f, kind == 1 ? .03f : 0);
        for (int i = 0; i < 16; i++) { float a = .1f + (M.Pi - .2f) * i / 15f; Lock(a, .30f + .25f * R(), 2.15f + .25f * R(), .021f, kind == 0 ? .007f + .008f * R() : .006f, (R() - .5f) * .35f, kind == 1 ? .10f + .05f * R() : 0); } for (int i = 0; i < 9; i++) Lock(i * .7f, .05f, .95f + .25f * R(), .022f, .009f + .006f * R(), .3f);
        return m;
    }
    public static MeshBuilder Hand() { var m = new MeshBuilder(); m.Blob(X(0, -.055f, 0), X(.02f, .06f, .036f), 2, White, Mat.Plain); m.Blob(X(0, -.035f, -.036f), X(.012f, .033f, .012f), 1, White, Mat.Plain); return m; }
    public static MeshBuilder Shoe() { var m = new MeshBuilder(); m.Blob(X(0, -.005f, -.055f), X(.047f, .042f, .135f), 2, White, Mat.Plain); m.Box(X(0, -.038f, -.055f), Vector2.UnitX, .042f, .009f, .125f, M.Hex(0xc9c6be), Mat.Solid, true); return m; }

    // ------------------------------------------------------------ foliage
    /// Trees as a film background painter would: a proper branching trunk and a broken crown of leaf clusters round shaded masses.
    public static MeshBuilder Tree(int kind)
    {
        var m = new MeshBuilder(); var r = new Random(kind * 31 + 7); float R() => (float)r.NextDouble(); uint bark = M.Hex(new[] { 0x5a4a3c, 0x4e4238, 0x66574a }[kind % 3]), leaf = M.Hex(new[] { 0x6a8240, 0x587238, 0x788a48, 0x627c3e, 0x86924e, 0x3f5c38 }[kind % 6]); float H = 6.4f + kind % 3 * 1.1f;
        void Clump(Vector3 c, Vector3 s, int cards, float size)
        {
            m.Blob(c, s * .80f, 2, leaf, Mat.Leaf, .10f, r.Next(99)); for (int i = 0; i < cards; i++)
            {
                float y = 1 - 2 * (i + .5f) / cards, q = MathF.Sqrt(1 - y * y), a = i * 2.39996f + R() * .5f; var n = X(MathF.Cos(a) * q, y, MathF.Sin(a) * q); var p = c + n * s * (.80f + .24f * R()); var t = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Y) > .9f ? Vector3.UnitX : Vector3.UnitY)); var b = Vector3.Cross(n, t); float roll = R() * 6.28f, tilt = (R() - .5f) * 1.5f; var u = t * MathF.Cos(roll) + b * MathF.Sin(roll); var v = Vector3.Normalize((b * MathF.Cos(roll) - t * MathF.Sin(roll)) + n * tilt); float z = size * (.75f + .5f * R());
                int k0 = m.V.Count; m.Quad(p - u * z - v * z, p + u * z - v * z, p + u * z + v * z, p - u * z + v * z, (leaf & 0xffffff) | (uint)(R() * 255) << 24, Mat.LeafCard, -Vector2.One, Vector2.One); for (int k = k0; k < m.V.Count; k++) { var w = m.V[k]; w.N = n; m.V[k] = w; }
            }
        }
        if (kind == 5) { m.Cylinder(X(0, -.4f, 0), X(0, 2.2f, 0), .22f, .16f, 9, bark, Mat.Render, false); for (int i = 0; i < 7; i++) { float t = i / 6f, w = 1.75f * (1 - t * .80f); Clump(X(.10f * MathF.Sin(i * 2.1f), 1.7f + t * 6.2f, .10f * MathF.Cos(i * 1.7f)), X(w, .85f - .2f * t, w), 34, .34f); } return m; }
        var a0 = X(0, -.4f, 0); float ra = .27f; for (int i = 1; i <= 6; i++) { float t = i / 6f; var b = X(.24f * MathF.Sin(t * 3.1f + kind), H * .70f * t, .20f * MathF.Sin(t * 2.6f + kind * 2)); float rb = .27f - .19f * MathF.Pow(t, .7f); m.Cylinder(a0, b, ra, rb, 10, bark, Mat.Render, false); a0 = b; ra = rb; }
        for (int i = 0; i < 12; i++) { float an = i * 2.39996f + kind, q = i == 0 ? 0 : .95f + .95f * R(), s = i == 0 ? 1.45f : .72f + .50f * R(); var c = X(MathF.Cos(an) * q, H * .78f + (i == 0 ? .7f : R() * 2.7f - 1.35f), MathF.Sin(an) * q); Clump(c, X(s, s * .80f, s), i == 0 ? 60 : 34, .34f); if (i % 2 == 1) m.Cylinder(X(0, H * (.34f + .02f * i), 0), c, .075f, .02f, 6, bark, Mat.Render, false); }
        return m;
    }
}

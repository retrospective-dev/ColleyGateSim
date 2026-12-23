using System.Numerics;
using ColleyGate.Engine;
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
    { var m = new MeshBuilder(); Rings(m, [(-.11f, .02f, .02f, 0), (-.10f, .168f, .118f, .004f), (0, .172f, .12f, .004f), (.14f, .155f, .108f, 0), (.30f, .176f, .118f, -.006f), (.42f, .198f, .122f, -.006f), (.50f, .205f, .108f, 0), (.555f, .165f, .088f, .006f), (.59f, .10f, .072f, .01f), (.625f, .068f, .066f, .006f), (.63f, .02f, .02f, 0)], 18, White); return m; }
    public static MeshBuilder Coat() { var m = new MeshBuilder(); Rings(m, [(.14f, .165f, .118f, 0), (0, .183f, .135f, .004f), (-.18f, .195f, .148f, .004f), (-.34f, .205f, .155f, .006f)], 18, White); m.Box(X(0, .1f, -.128f), Vector2.UnitX, .006f, .22f, .004f, M.Hex(0x101114), Mat.Solid); return m; }
    public static MeshBuilder Head()
    {
        var m = new MeshBuilder(); Rings(m, [(-.10f, .05f, .052f, .012f), (0, .048f, .05f, .008f)], 12, White); Rings(m, [(-.005f, .01f, .01f, -.035f), (.0f, .032f, .045f, -.032f), (.025f, .052f, .072f, -.018f), (.06f, .066f, .088f, -.006f), (.11f, .075f, .096f, 0), (.16f, .078f, .1f, .004f), (.205f, .066f, .088f, .006f), (.235f, .038f, .055f, .008f), (.245f, .004f, .004f, .008f)], 18, White);
        m.Tri(X(-.014f, .075f, -.090f), X(.014f, .075f, -.090f), X(0, .085f, -.118f), White, Mat.Plain); m.Tri(X(.014f, .075f, -.090f), X(0, .125f, -.094f), X(0, .085f, -.118f), White, Mat.Plain); m.Tri(X(0, .125f, -.094f), X(-.014f, .075f, -.090f), X(0, .085f, -.118f), White, Mat.Plain);
        foreach (int s in new[] { -1, 1 }) { m.Blob(X(s * .078f, .11f, .012f), X(.012f, .03f, .02f), 1, White, Mat.Plain); m.Blob(X(s * .029f, .122f, -.0885f), X(.0125f, .0075f, .006f), 1, M.Hex(0xeeeeea), Mat.Solid); m.Blob(X(s * .029f, .122f, -.093f), X(.006f, .0065f, .004f), 1, M.Hex(0x231a14), Mat.Solid); m.Box(X(s * .029f, .143f, -.093f), Vector2.UnitX, .016f, .0035f, .004f, M.Hex(0x3a2a20), Mat.Solid); }
        m.Box(X(0, .046f, -.088f), Vector2.UnitX, .02f, .004f, .004f, M.Hex(0x9a5a50), Mat.Solid); return m;
    }
    /// 0 short crop, 1 long hair, 2 beanie.
    public static MeshBuilder Hair(int kind)
    {
        var m = new MeshBuilder(); float front = kind == 2 ? .165f : .185f; int seg = 18; float[] ys = kind == 1 ? [-.05f, 0, .05f, .10f, .15f, .19f, .22f, .242f, .254f, .260f] : kind == 2 ? [.13f, .165f, .2f, .235f, .265f, .28f] : [.07f, .10f, .13f, .16f, .19f, .215f, .235f, .248f, .255f]; var p = new Vector3[ys.Length, seg + 1];
        for (int i = 0; i < ys.Length; i++) for (int j = 0; j <= seg; j++) { float a = j * M.Tau / seg, f = MathF.Max(0, -MathF.Sin(a)); float y = MathF.Max(ys[i], M.Lerp(ys[i], front, M.Smooth(.1f, .75f, f))); float k = MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(M.Clamp((y - .14f) / (ys[^1] - .139f), 0, 1), 2))); if (kind == 0) y = MathF.Max(y, M.Lerp(y, .135f, MathF.Pow(MathF.Abs(MathF.Cos(a)), 3))); float g = kind == 2 ? .012f : .006f + .004f * MathF.Sin(a * 5 + i); p[i, j] = X(MathF.Cos(a) * ((.079f + g) * k + .001f), y, MathF.Sin(a) * ((.1f + g) * k + .001f) + .006f + (y < .06f ? .012f : 0)); }
        Grid(m, p, (_, _) => (White, Mat.Plain), true); return m;
    }
    public static MeshBuilder Hand() { var m = new MeshBuilder(); m.Blob(X(0, -.055f, 0), X(.02f, .06f, .036f), 2, White, Mat.Plain); m.Blob(X(0, -.035f, -.036f), X(.012f, .033f, .012f), 1, White, Mat.Plain); return m; }
    public static MeshBuilder Shoe() { var m = new MeshBuilder(); m.Blob(X(0, -.005f, -.055f), X(.047f, .042f, .135f), 2, White, Mat.Plain); m.Box(X(0, -.038f, -.055f), Vector2.UnitX, .042f, .009f, .125f, M.Hex(0xc9c6be), Mat.Solid, true); return m; }

    // ------------------------------------------------------------ foliage
    public static MeshBuilder Tree(int kind)
    {
        if (kind == 5) { var c = new MeshBuilder(); c.Cylinder(X(0, -.4f, 0), X(0, 6.5f, 0), .16f, .03f, 7, M.Hex(0x4a3b2d), Mat.Plain, false); var q = new Random(5); for (int i = 0; i < 330; i++) { float t = MathF.Sqrt((float)q.NextDouble()), a = i * 2.39996f, y = 7.4f - t * 6.4f, r = .1f + t * 1.9f * (.7f + .3f * (float)q.NextDouble()); Card(c, X(MathF.Cos(a) * r, y, MathF.Sin(a) * r), Vector3.Normalize(X(MathF.Cos(a), .5f, MathF.Sin(a))), .42f, M.Hex(0x35502c), q); } return c; }
        var m = new MeshBuilder(); var rd = new Random(kind * 31 + 7); float H = 5.5f + kind % 3 * .9f; uint bark = M.Hex(0x51463a), leaf = M.Hex(new[] { 0x5d7a34, 0x4c6b2c, 0x6d8038, 0x587331, 0x7d8a3f }[kind % 5]); m.Cylinder(X(0, -.4f, 0), X(0, H * .5f, 0), .2f, .12f, 9, bark, Mat.Plain, false); var hub = new List<(Vector3 c, float r)>();
        for (int i = 0; i < 9; i++) { float a = i * 2.39996f + kind, d = i == 0 ? 0 : 1.0f + (float)rd.NextDouble() * .55f; var c = X(MathF.Cos(a) * d, H * (i == 0 ? .98f : .62f + .32f * (float)rd.NextDouble()), MathF.Sin(a) * d); hub.Add((c, .95f + (float)rd.NextDouble() * .4f)); m.Cylinder(X(0, H * (.32f + .02f * i), 0), c, .075f, .02f, 5, bark, Mat.Plain, false); }
        foreach (var (c, r) in hub) for (int i = 0; i < 46; i++) { float u = 1 - 2 * (i + .5f) / 46, a = i * 2.39996f, s = MathF.Sqrt(1 - u * u); var n = X(MathF.Cos(a) * s, u, MathF.Sin(a) * s); Card(m, c + n * r * (.72f + .3f * (float)rd.NextDouble()), Vector3.Normalize(n + (c - X(0, H * .72f, 0)) * .35f), .46f, leaf, rd); }
        return m;
    }
    /// A leaf cluster card. The normal follows the crown rather than the card, so the tree shades as one volume.
    static void Card(MeshBuilder m, Vector3 c, Vector3 n, float s, uint col, Random r)
    { var q = Vector3.Normalize(X((float)r.NextDouble() - .5f, (float)r.NextDouble() - .5f, (float)r.NextDouble() - .5f) + n * .5f); var u = Vector3.Normalize(Vector3.Cross(q, X(.31f, .9f, .27f))) * s; var v = Vector3.Normalize(Vector3.Cross(q, u)) * s; uint k = (uint)m.V.Count; uint cc = col & 0xffffff | (uint)r.Next(256) << 24; m.V.Add(new(c - u - v, n, new(-1, -1), cc, Mat.LeafCard)); m.V.Add(new(c + u - v, n, new(1, -1), cc, Mat.LeafCard)); m.V.Add(new(c + u + v, n, new(1, 1), cc, Mat.LeafCard)); m.V.Add(new(c - u + v, n, new(-1, 1), cc, Mat.LeafCard)); foreach (uint z in new uint[] { 0, 1, 2, 0, 2, 3 }) m.I.Add(k + z); }
}

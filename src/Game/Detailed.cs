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

    // ------------------------------------------------------------ foliage
    /// Trees as a film background painter would: a proper branching trunk and a broken crown of leaf clusters round shaded masses.
    public static MeshBuilder Tree(int kind, int lod = 0)
    {
        var m = new MeshBuilder(); var r = new Random(kind * 31 + 7); float R() => (float)r.NextDouble(); uint bark = M.Hex(new[] { 0x5a4a3c, 0x4e4238, 0x66574a }[kind % 3]), leaf = M.Hex(new[] { 0x6a8240, 0x587238, 0x788a48, 0x627c3e, 0x86924e, 0x3f5c38 }[kind % 6]); float H = 6.4f + kind % 3 * 1.1f;
        void Clump(Vector3 c, Vector3 s, int cards, float size)
        {
            if (lod > 0) { cards = Math.Max(4, cards / (lod == 1 ? 3 : 8)); size *= lod == 1 ? 1.65f : 2.5f; }
            m.Blob(c, s * .80f, lod == 0 ? 2 : 1, leaf, Mat.Leaf, .10f, r.Next(99)); for (int i = 0; i < cards; i++)
            {
                float y = 1 - 2 * (i + .5f) / cards, q = MathF.Sqrt(1 - y * y), a = i * 2.39996f + R() * .5f; var n = X(MathF.Cos(a) * q, y, MathF.Sin(a) * q); var p = c + n * s * (.80f + .24f * R()); var t = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Y) > .9f ? Vector3.UnitX : Vector3.UnitY)); var b = Vector3.Cross(n, t); float roll = R() * 6.28f, tilt = (R() - .5f) * 1.5f; var u = t * MathF.Cos(roll) + b * MathF.Sin(roll); var v = Vector3.Normalize((b * MathF.Cos(roll) - t * MathF.Sin(roll)) + n * tilt); float z = size * (.75f + .5f * R());
                int k0 = m.V.Count; m.Quad(p - u * z - v * z, p + u * z - v * z, p + u * z + v * z, p - u * z + v * z, (leaf & 0xffffff) | (uint)(R() * 255) << 24, Mat.LeafCard, -Vector2.One, Vector2.One); for (int k = k0; k < m.V.Count; k++) { var w = m.V[k]; w.N = n; m.V[k] = w; }
            }
        }
        if (kind == 5) { m.Cylinder(X(0, -.4f, 0), X(0, 2.2f, 0), .22f, .16f, lod == 0 ? 9 : 4, bark, Mat.Render, false); for (int i = 0; i < 7; i++) { float t = i / 6f, w = 1.75f * (1 - t * .80f); Clump(X(.10f * MathF.Sin(i * 2.1f), 1.7f + t * 6.2f, .10f * MathF.Cos(i * 1.7f)), X(w, .85f - .2f * t, w), 34, .34f); } return m; }
        var a0 = X(0, -.4f, 0); float ra = .27f; for (int i = 1; i <= 6; i++) { float t = i / 6f; var b = X(.24f * MathF.Sin(t * 3.1f + kind), H * .70f * t, .20f * MathF.Sin(t * 2.6f + kind * 2)); float rb = .27f - .19f * MathF.Pow(t, .7f); m.Cylinder(a0, b, ra, rb, lod == 0 ? 10 : 4, bark, Mat.Render, false); a0 = b; ra = rb; }
        for (int i = 0; i < (lod == 2 ? 8 : 12); i++) { float an = i * 2.39996f + kind, q = i == 0 ? 0 : .95f + .95f * R(), s = i == 0 ? 1.45f : .72f + .50f * R(); var c = X(MathF.Cos(an) * q, H * .78f + (i == 0 ? .7f : R() * 2.7f - 1.35f), MathF.Sin(an) * q); Clump(c, X(s, s * .80f, s), i == 0 ? 60 : 34, .34f); if (i % 2 == 1 && lod < 2) m.Cylinder(X(0, H * (.34f + .02f * i), 0), c, .075f, .02f, lod == 0 ? 6 : 3, bark, Mat.Render, false); }
        return m;
    }
}

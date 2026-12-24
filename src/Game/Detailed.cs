using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Close-up models: lofted, smooth-shaded car bodies, people and foliage. Models.cs holds the cheap versions used at a distance.
public static partial class Detailed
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
        [CarKind.Hatch] = new([-1, .74f, -.94f, .88f, -.45f, 1.02f, 0, 1.02f, .9f, 1.08f, 1, .98f], [-1, .74f, -.94f, .88f, -.47f, 1.03f, .0f, 1.41f, .3f, 1.47f, .68f, 1.42f, .93f, 1.0f, 1, .92f], [.12f, .17f, .60f, .70f], [-.36f, .15f, .62f], .9f),
        [CarKind.Nova] = new([-1, .74f, -.975f, .85f, -.44f, .95f, 0, .96f, .92f, 1.0f, 1, .95f], [-1, .74f, -.975f, .85f, -.44f, .96f, -.12f, 1.32f, .04f, 1.375f, .68f, 1.36f, .93f, 1.01f, 1, .95f], [.13f, .19f, .66f, .78f], [-.38f, .23f], .92f),
        [CarKind.Saloon] = new([-1, .74f, -.95f, .87f, -.42f, 1.0f, 0, 1.0f, .65f, 1.05f, .95f, 1.05f, 1, .94f], [-1, .74f, -.95f, .87f, -.42f, 1.01f, -.05f, 1.37f, .18f, 1.43f, .38f, 1.38f, .66f, 1.07f, .95f, 1.05f, 1, .94f], [.10f, .15f, .47f, .52f], [-.34f, .13f, .50f], .68f),
        [CarKind.Estate] = new([-1, .74f, -.95f, .87f, -.43f, 1.01f, 0, 1.02f, .9f, 1.07f, 1, .98f], [-1, .74f, -.95f, .87f, -.43f, 1.02f, -.05f, 1.40f, .2f, 1.46f, .84f, 1.42f, .97f, 1.02f, 1, .92f], [.10f, .15f, .48f, .54f], [-.35f, .13f, .51f], .93f),
        [CarKind.Van] = new([-1, .80f, -.95f, .95f, -.72f, 1.10f, 0, 1.14f, 1, 1.12f], [-1, .80f, -.95f, .95f, -.72f, 1.12f, -.42f, 1.84f, -.25f, 1.96f, .9f, 1.97f, 1, 1.93f], [-.08f, 1.1f, 2, 3], [-.52f, -.10f], .0f),
        [CarKind.Sports] = new([-1, .60f, -.95f, .72f, -.38f, .94f, 0, .90f, .7f, 1.04f, .97f, 1.08f, 1, .95f], [-1, .60f, -.95f, .72f, -.36f, .95f, .06f, 1.22f, .26f, 1.27f, .48f, 1.20f, .80f, 1.06f, .97f, 1.08f, 1, .95f], [.20f, .25f, .56f, .62f], [-.26f, .30f], .66f),
        [CarKind.Mini] = new([-1, .74f, -.93f, .88f, -.55f, .98f, 0, .99f, .9f, 1.02f, 1, .92f], [-1, .74f, -.93f, .88f, -.55f, .99f, -.28f, 1.36f, .0f, 1.46f, .55f, 1.44f, .82f, 1.30f, .97f, 1.02f, 1, .92f], [.10f, .17f, .62f, .74f], [-.42f, .20f], .92f),
        [CarKind.Muscle] = new([-1, .80f, -.97f, .92f, -.30f, 1.03f, .1f, 1.0f, .7f, 1.06f, .97f, 1.09f, 1, .98f], [-1, .80f, -.97f, .92f, -.22f, 1.04f, .06f, 1.32f, .24f, 1.38f, .44f, 1.34f, .74f, 1.07f, .97f, 1.09f, 1, .98f], [.18f, .22f, .52f, .60f], [-.16f, .36f], .70f),
        [CarKind.Pickup] = new([-1, 1.02f, -.97f, 1.16f, -.45f, 1.26f, 0, 1.24f, .12f, 1.22f, 1, 1.24f], [-1, 1.02f, -.97f, 1.16f, -.45f, 1.27f, -.24f, 1.72f, -.12f, 1.80f, .10f, 1.79f, .17f, 1.23f, 1, 1.24f], [-.10f, -.05f, 2, 3], [-.38f, .10f], .13f),
        [CarKind.IceCream] = new([-1, .92f, -.96f, 1.08f, -.76f, 1.18f, 0, 1.16f, 1, 1.14f], [-1, .92f, -.96f, 1.08f, -.76f, 1.20f, -.50f, 1.86f, -.32f, 2.04f, .9f, 2.06f, 1, 2.0f], [-.16f, 1.1f, 2, 3], [-.56f, -.18f], .0f),
        [CarKind.Rocket] = new([-1, .46f, -.94f, .60f, -.40f, .90f, 0, .92f, .7f, 1.04f, .97f, 1.06f, 1, .96f], [-1, .46f, -.94f, .60f, -.30f, .91f, .04f, 1.24f, .22f, 1.30f, .44f, 1.24f, .80f, 1.06f, .97f, 1.06f, 1, .96f], [.16f, .20f, .50f, .58f], [-.20f, .32f], .60f),
        [CarKind.Police] = new([-1, .74f, -.95f, .87f, -.42f, 1.0f, 0, 1.0f, .65f, 1.05f, .95f, 1.05f, 1, .94f], [-1, .74f, -.95f, .87f, -.42f, 1.01f, -.05f, 1.37f, .18f, 1.43f, .38f, 1.38f, .66f, 1.07f, .95f, 1.05f, 1, .94f], [.10f, .15f, .47f, .52f], [-.34f, .13f, .50f], .68f),
    };
    /// `far` is the same car with fewer slices and no trimmings.
    static bool simple;
    /// The one in between: same shape, painted glass and no small parts.
    public static MeshBuilder MidCar(CarSpec s) { simple = true; try { return Car(s); } finally { simple = false; } }
    public static MeshBuilder Car(CarSpec s, bool far = false)
    {
        bool plain = far || simple;         if (s.Kind == CarKind.Bus) { var bus = Models.Car(s); if (!plain) Garnish(bus, s); return bus; } if (Custom(s) is { } own) { if (!plain) Garnish(own, s); return own; } var glass = plain ? Mat.CarGlass : Mat.Pane;
        var m = new MeshBuilder(); var sh = Shapes[s.Kind]; bool van = s.Kind is CarKind.Van or CarKind.IceCream, truck = s.Kind == CarKind.Pickup; float L = s.Len / 2, W = s.Wid / 2, wb = s.Base / 2, R = s.WheelR + .06f; uint paint = M.Rgba(1, 1, 1), dark = M.Hex(0x141517), chrome = M.Hex(0xb4b8bc);
        float[] plan = van ? [-1, .84f, -.93f, .95f, -.75f, 1, .97f, 1, 1, .97f] : [-1, .74f, -.95f, .87f, -.8f, .965f, -.5f, 1, .5f, 1, .82f, .97f, .96f, .89f, 1, .80f];
        var zs = new List<float>(); int slices = far ? 20 : 74; for (int i = 0; i <= slices; i++) zs.Add(M.Lerp(-L, L, i / (float)slices)); foreach (float w in new[] { -wb, wb }) foreach (int q in new[] { -1, 1 }) zs.Add(w + q * MathF.Sqrt(R * R - .01f)); foreach (float q in new[] { -.985f, -.96f, .96f, .985f }) zs.Add(q * L); zs.Sort(); int nz = zs.Count;
        float Bottom(float z) { float y = (truck ? .36f : .24f) + .09f * M.Smooth(.86f, 1, MathF.Abs(z / L)); foreach (float w in new[] { -wb, wb }) { float d = R * R - (z - w) * (z - w); if (d > 0) y = MathF.Max(y, s.WheelR + MathF.Sqrt(d)); } return y; }
        float Hump(float z) => MathF.Max(M.Smooth(R * 1.75f, R * .7f, MathF.Abs(z - wb)), M.Smooth(R * 1.75f, R * .7f, MathF.Abs(z + wb))); // arches swell round the wheels
        const int NP = 13; Vector3 P(float z, int j, float o = 0)
        {
            float t = z / L, b = Soft(sh.Deck, t, .035f), r = MathF.Max(Soft(sh.Roof, t, .045f), b), y0 = Bottom(z), w = W * Soft(plan, t, .02f) * (j is > 0 and < 6 ? 1 + .055f * Hump(z) : 1), g = M.Smooth(.02f, .35f, r - b); float top = van ? .86f : .70f;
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
                if (j is 3 or 4 && t > (van ? .97f : .90f)) return (paint, Mat.TailLamp);
                if (j is 7 or 8 && r - b > .16f && t < sh.GlassEnd) { for (int k = 0; k + 1 < sh.Pillars.Length; k += 2) if (t > sh.Pillars[k] && t < sh.Pillars[k + 1]) return (van || truck ? paint : dark, van || truck ? Mat.Paint : Mat.Solid); return (dark, glass); }
                if (j >= 10 && t > -.78f && MathF.Abs(slope) > .38f && r - b > .05f && (t < 0 || t < .97f && !van)) return (dark, glass); if (j == 6 && r - b > .12f && !van && !truck) return (dark, Mat.Solid); return (paint, Mat.Paint);
            });
            // nose and tail
            foreach (int e in new[] { 0, nz - 1 }) for (int j = 0; j < NP - 1; j++) { var a = p[e, j]; var b = p[e, j + 1]; m.Quad(X(0, a.Y, a.Z), a, b, X(0, b.Y, b.Z), j < 2 ? dark : paint, j < 2 ? Mat.Solid : Mat.Paint); }
            Trim(m, s, P, sd, L, W, wb, R, far); if (far) continue;
            // shut lines, handles, mirrors
            void Seam(float z, int j0, int j1) { for (int j = j0; j < j1; j++) { var a = P(z - .011f, j, .006f); var b = P(z + .011f, j, .006f); var c = P(z + .011f, j + 1, .006f); var d = P(z - .011f, j + 1, .006f); m.Quad(X(a.X * sd, a.Y, a.Z), X(b.X * sd, b.Y, b.Z), X(c.X * sd, c.Y, c.Z), X(d.X * sd, d.Y, d.Z), dark, Mat.Solid); } }
            foreach (float d in sh.Doors) Seam(d * L, 1, 7); for (int i = 1; i < sh.Doors.Length; i++) { float hz = sh.Doors[i] * L - .16f; _ = hz; }
            float mz = (van ? -.60f : -.31f) * L; var mp = P(mz, 7); m.Blob(X((mp.X + .10f) * sd, mp.Y + .07f, mz), X(.13f, van ? .15f : .095f, .07f), 2, paint, Mat.Paint); m.Quad(X((mp.X + .02f) * sd, mp.Y + .02f, mz + .072f), X((mp.X + .18f) * sd, mp.Y + .02f, mz + .072f), X((mp.X + .18f) * sd, mp.Y + .12f, mz + .072f), X((mp.X + .02f) * sd, mp.Y + .12f, mz + .072f), dark, Mat.CarGlass); m.Box(X((mp.X + .02f) * sd, mp.Y + .02f, mz), Vector2.UnitX, .05f, .015f, .025f, dark, Mat.Solid, true);
        }
        if (plain) { m.Box(X(0, .5f, 0), Vector2.UnitX, W - .3f, .25f, L * .72f, dark, Mat.Solid, true); m.Box(X(0, .43f, 0), Vector2.UnitX, W - .27f, .2f, L - .16f, dark, Mat.Solid, true); } else { Cabin(m, s, sh, L, W); Fittings(m, s, sh, P, L, W, wb, R); } if (far) { if (van) m.Box(X(0, 1.1f, L + .004f), Vector2.UnitX, .3f, .24f, .006f, dark, Mat.CarGlass); return m; } Dress(m, s, P, L, W);
        float gy = P(-L, 3).Y; Grille(m, s.Kind, X(0, gy + .05f, -L - .002f), W * (s.Kind is CarKind.Mini ? .34f : .40f), truck || van ? .13f : .095f); m.Cylinder(X(0, gy + .05f, -L - .03f), X(0, gy + .05f, -L - .062f), .048f, .044f, 18, chrome, Mat.Solid); m.Cylinder(X(0, gy + .05f, -L - .062f), X(0, gy + .05f, -L - .066f), .032f, .032f, 14, M.Hex(0xe5401c), Mat.Solid); Grille(m, CarKind.Van, X(0, truck ? .42f : .29f, -L - .02f), W * .52f, .055f); foreach (int q in new[] { -1, 1 }) { m.Cylinder(X(q * W * .68f, truck ? .42f : .30f, -L + .02f), X(q * W * .68f, truck ? .42f : .30f, -L - .05f), .062f, .058f, 16, dark, Mat.Solid); m.Blob(X(q * W * .68f, truck ? .42f : .30f, -L - .05f), X(.046f, .046f, .018f), 2, Clear, Mat.HeadLamp); } 
        Plate(m, s.Kind, X(0, truck ? .60f : .44f, -L - .185f), true); float py = van ? .72f : .74f; Plate(m, s.Kind, X(0, py, L + .024f), false); if (van) { m.Box(X(0, 1.1f, L + .004f), Vector2.UnitX, .008f, .75f, .004f, dark, Mat.Solid); foreach (int sd in new[] { -1, 1 }) m.Box(X(sd * .42f, 1.5f, L + .006f), Vector2.UnitX, .3f, .24f, .006f, dark, Mat.CarGlass); }
        if (s.Kind == CarKind.Estate) foreach (int sd in new[] { -1, 1 }) m.Cylinder(X(sd * W * .66f, 1.47f, 0), X(sd * W * .66f, 1.46f, L * .75f), .014f, .014f, 6, chrome, Mat.Solid); m.Cylinder(X(0, Soft(sh.Roof, .1f, .04f), L * .45f), X(0, Soft(sh.Roof, .1f, .04f) + .2f, L * .56f), .006f, .003f, 5, dark, Mat.Solid);
        if (s.Kind == CarKind.Sports) { foreach (int sd in new[] { -1, 1 }) m.Box(X(sd * W * .55f, 1.18f, L - .16f), Vector2.UnitX, .03f, .13f, .07f, dark, Mat.Solid, true); m.Box(X(0, 1.33f, L - .10f), Vector2.UnitX, W * .92f, .032f, .19f, paint, Mat.Paint, true); m.Box(X(0, .23f, -L + .10f), Vector2.UnitX, W * .72f, .02f, .16f, dark, Mat.Solid, true); }
        if (s.Kind == CarKind.Police)
        { // blue and yellow squares down the sides, and a light bar
            foreach (int sd in new[] { -1, 1 }) for (int k = 0; k < 9; k++) for (int row = 0; row < 2; row++) { float z0 = -L * .74f + k * .40f, z1 = z0 + .40f; int j = 3 + row; var a = P(z0, j, .008f); var b = P(z1, j, .008f); var c = P(z1, j + 1, .008f); var d = P(z0, j + 1, .008f); uint q = (k + row) % 2 == 0 ? M.Hex(0x1438b0) : M.Hex(0xf2e21a); Vector3 Y(Vector3 v) => X(v.X * sd, v.Y, v.Z); if (sd > 0) m.Quad(Y(b), Y(a), Y(d), Y(c), q, Mat.Solid); else m.Quad(Y(a), Y(b), Y(c), Y(d), q, Mat.Solid); }
            m.Box(X(0, 1.47f, .16f), Vector2.UnitX, .56f, .03f, .13f, dark, Mat.Solid, true); foreach (int sd in new[] { -1, 1 }) m.Box(X(sd * .36f, 1.54f, .16f), Vector2.UnitX, .19f, .055f, .11f, M.Hex(0x1a50e0), Mat.Solid, true);
        }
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
    /// Storybook face: round head, big eyes, a dab of a nose.
    public static MeshBuilder Head()
    {
        var m = new MeshBuilder(); uint black = M.Hex(0x1a1014), eye = M.Hex(0xfffdf4), mouth = M.Hex(0x7a2a2a); Rings(m, [(-.06f, .034f, .034f, .008f), (.04f, .034f, .034f, .004f)], 10, White);
        Rings(m, [(.004f, .006f, .006f, -.02f), (.010f, .036f, .044f, -.018f), (.035f, .066f, .074f, -.008f), (.07f, .088f, .092f, 0), (.11f, .098f, .099f, 0), (.15f, .097f, .099f, .003f), (.19f, .083f, .088f, .005f), (.22f, .055f, .06f, .006f), (.236f, .004f, .004f, .006f)], 22, White);
        m.Blob(X(0, .082f, -.098f), X(.014f, .011f, .016f), 2, White, Mat.Plain); m.Box(X(0, .044f, -.0845f), Vector2.UnitX, .019f, .0035f, .004f, mouth, Mat.Solid);
        foreach (int s in new[] { -1, 1 })
        {
            m.Blob(X(s * .098f, .095f, .008f), X(.014f, .028f, .019f), 2, White, Mat.Plain); m.Blob(X(s * .039f, .112f, -.0815f), X(.0235f, .033f, .012f), 2, eye, Mat.Solid); m.Blob(X(s * .036f, .110f, -.0905f), X(.0125f, .023f, .0065f), 2, black, Mat.Solid); m.Blob(X(s * .036f - .004f, .120f, -.0965f), X(.0042f, .006f, .003f), 1, eye, Mat.Solid);
            m.Quad(X(s * .039f - .027f, .156f - s * .004f, -.0885f), X(s * .039f + .027f, .156f + s * .004f, -.0885f), X(s * .039f + .025f, .167f + s * .003f, -.0865f), X(s * .039f - .025f, .167f - s * .003f, -.0865f), black, Mat.Solid);
        }
        return m;
    }
    /// 0 short crop, 1 long hair, 2 beanie, 3 a plain crop to build on.
    public static MeshBuilder Hair(int kind)
    {
        var m = new MeshBuilder(); float front = kind == 2 ? .165f : .185f; int seg = 18; float[] ys = kind == 1 ? [-.05f, 0, .05f, .10f, .15f, .19f, .22f, .242f, .254f, .260f] : kind == 2 ? [.13f, .165f, .2f, .235f, .265f, .28f] : [.07f, .10f, .13f, .16f, .19f, .215f, .235f, .248f, .255f]; var p = new Vector3[ys.Length, seg + 1];
        for (int i = 0; i < ys.Length; i++) for (int j = 0; j <= seg; j++) { float a = j * M.Tau / seg, f = MathF.Max(0, -MathF.Sin(a)); float y = MathF.Max(ys[i], M.Lerp(ys[i], front, M.Smooth(.1f, .75f, f))); float k = MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(M.Clamp((y - .14f) / (ys[^1] - .139f), 0, 1), 2))); if (kind is 0 or 3) y = MathF.Max(y, M.Lerp(y, .135f, MathF.Pow(MathF.Abs(MathF.Cos(a)), 3))); float g = kind == 2 ? .012f : .006f + .004f * MathF.Sin(a * 5 + i); p[i, j] = X(MathF.Cos(a) * ((.100f + g) * k + .001f), y, MathF.Sin(a) * ((.102f + g) * k + .001f) + .006f + (y < .06f ? .012f : 0)); }
        Grid(m, p, (_, _) => (White, Mat.Plain), true);
        if (kind == 0) foreach (var (x, y, z, dx, dy, dz, r) in new[] { (-.045f, .215f, -.06f, -.035f, .015f, -.055f, .034f), (.01f, .225f, -.065f, .03f, .01f, -.055f, .036f), (.055f, .21f, -.045f, .05f, .01f, -.035f, .03f), (0, .245f, .02f, .01f, .05f, .05f, .04f), (-.04f, .20f, .085f, -.02f, .01f, .06f, .036f), (.045f, .17f, .09f, .02f, -.01f, .055f, .036f) }) m.Cylinder(X(x, y, z), X(x + dx, y + dy, z + dz), r, .002f, 7, White, Mat.Plain, false);
        if (kind == 1) m.Blob(X(0, .02f, .085f), X(.07f, .11f, .05f), 2, White, Mat.Plain); if (kind == 2) { m.Cylinder(X(0, .128f, .004f), X(0, .162f, .004f), .112f, .114f, 18, White, Mat.Plain); m.Blob(X(0, .295f, .01f), X(.026f, .026f, .026f), 1, White, Mat.Plain); }
        return m;
    }
    public static MeshBuilder Hand() { var m = new MeshBuilder(); m.Blob(X(0, -.055f, 0), X(.02f, .06f, .036f), 2, White, Mat.Plain); m.Blob(X(0, -.035f, -.036f), X(.012f, .033f, .012f), 1, White, Mat.Plain); return m; }
    public static MeshBuilder Shoe() { var m = new MeshBuilder(); m.Blob(X(0, -.005f, -.055f), X(.047f, .042f, .135f), 2, White, Mat.Plain); m.Box(X(0, -.038f, -.055f), Vector2.UnitX, .042f, .009f, .125f, M.Hex(0xc9c6be), Mat.Solid, true); return m; }

    // ------------------------------------------------------------ foliage
    /// Trees as an ink painter would block them in: a bent trunk and a few big rounded masses.
    public static MeshBuilder Tree(int kind, int lod = 0)
    {
        var m = new MeshBuilder(); var r = new Random(kind * 31 + 7); float R() => (float)r.NextDouble(); uint bark = M.Hex(0x6b4630), leaf = M.Hex(new[] { 0x5d7a34, 0x4c6b2c, 0x6d8038, 0x587331, 0x7d8a3f, 0x3f6238 }[kind % 6]); float H = 5.5f + kind % 3 * .9f;
        if (kind == 5) { m.Cylinder(X(0, -.4f, 0), X(0, 2, 0), .2f, .15f, 9 - lod * 2, bark, Mat.Plain, false); for (int i = 0; i < 5; i++) { float t = i / 4f, w = 1.95f * (1 - t * .72f); m.Blob(X(.08f * MathF.Sin(i * 2.1f), 1.7f + t * 5.0f, .08f * MathF.Cos(i * 1.7f)), X(w, .95f - .2f * t, w), 3 - lod, leaf, Mat.Leaf, .07f, i + 3); } return m; }
        var a = X(0, -.4f, 0); float ra = .30f; for (int i = 1; i <= 5; i++) { float t = i / 5f; var b = X(.32f * MathF.Sin(t * 3.1f + kind), H * .66f * t, .26f * MathF.Sin(t * 2.6f + kind * 2)); float rb = .30f - .19f * MathF.Pow(t, .6f); m.Cylinder(a, b, ra, rb, 9 - lod * 2, bark, Mat.Plain, false); a = b; ra = rb; }
        for (int i = 0; i < 9; i++) { float an = i * 2.39996f + kind, q = i == 0 ? 0 : 1.25f + .35f * R(), s = i == 0 ? 1.7f : .85f + .45f * R(); var c = X(MathF.Cos(an) * q, H * .78f + (i == 0 ? .5f : R() * 2.1f - 1.0f), MathF.Sin(an) * q); m.Blob(c, X(s, s * .84f, s), 3 - lod, leaf, Mat.Leaf, .09f, i + kind * 3); if (i % 2 == 1 && lod < 2) m.Cylinder(X(0, H * .42f, 0), c, .09f, .03f, 6 - lod * 2, bark, Mat.Plain, false); }
        return m;
    }
}

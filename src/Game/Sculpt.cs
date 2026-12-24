using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Tools for close-up models: swept tubes, and cloth-like shells that pockets, seams and patches can be laid on.
public static partial class Detailed
{
    static uint Shade(float k) => M.Rgba(k, k, k);
    static Vector3[] Curve(Vector3[] k, int n)
    { // Catmull-Rom through the keys
        var o = new Vector3[n + 1]; for (int i = 0; i <= n; i++) { float t = i / (float)n * (k.Length - 1); int a = Math.Min((int)t, k.Length - 2); float f = t - a; Vector3 P(int q) => k[Math.Clamp(q, 0, k.Length - 1)]; var (p0, p1, p2, p3) = (P(a - 1), P(a), P(a + 1), P(a + 2)); o[i] = .5f * (2 * p1 + (p2 - p0) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f * f + (3 * p1 - p0 - 3 * p2 + p3) * f * f * f); } return o;
    }
    /// A tube through `keys`; `rad` is spread along its length, `flat` squashes it across `wide`.
    static void Tube(MeshBuilder m, Vector3[] keys, float[] rad, int steps, int seg, uint c, Mat mat = Mat.Plain, float flat = 1, Vector3? wide = null, bool caps = true)
    {
        var path = Curve(keys, steps); int extra = caps ? 2 : 0; var g = new Vector3[steps + 1 + extra, seg + 1]; var u = wide ?? default; bool fixed_ = wide != null;
        for (int i = 0; i <= steps; i++)
        {
            var d = path[Math.Min(i + 1, steps)] - path[Math.Max(i - 1, 0)]; d = d.LengthSquared() < 1e-12f ? Vector3.UnitY : Vector3.Normalize(d); if (i == 0 && !fixed_) u = MathF.Abs(d.Y) > .9f ? Vector3.UnitX : Vector3.UnitY; u -= d * Vector3.Dot(u, d); u = u.LengthSquared() < 1e-9f ? Vector3.Normalize(Vector3.Cross(d, MathF.Abs(d.X) > .8f ? Vector3.UnitZ : Vector3.UnitX)) : Vector3.Normalize(u); var w = Vector3.Cross(d, u);
            float t = i / (float)steps * (rad.Length - 1); int a = Math.Min((int)t, Math.Max(rad.Length - 2, 0)); float r = rad.Length == 1 ? rad[0] : M.Lerp(rad[a], rad[a + 1], t - a); for (int j = 0; j <= seg; j++) { float an = j * M.Tau / seg; var q = u * MathF.Cos(an) * r + w * MathF.Sin(an) * r * flat; g[i + (caps ? 1 : 0), j] = path[i] + q; if (caps && i == 0) g[0, j] = path[0] + q * .05f - d * r * .25f; if (caps && i == steps) g[steps + 2, j] = path[steps] + q * .05f + d * r * .25f; }
            if (fixed_) u = wide!.Value;
        }
        Grid(m, g, (_, _) => (c, mat), true);
    }
    static void Tube(MeshBuilder m, Vector3 a, Vector3 b, float r, uint c, Mat mat = Mat.Solid, int seg = 8) => Tube(m, [a, b], [r], 1, seg, c, mat);
    public static void Ring(MeshBuilder m, Vector3 c, Vector3 u, Vector3 v, float r, float thick, uint col, Mat mat, int n = 24, int seg = 6)
    { var g = new Vector3[n + 1, seg + 1]; var w = Vector3.Normalize(Vector3.Cross(u, v)); for (int i = 0; i <= n; i++) for (int j = 0; j <= seg; j++) { float a = i * M.Tau / n, b = j * M.Tau / seg; var d = u * MathF.Cos(a) + v * MathF.Sin(a); g[i, j] = c + d * (r + MathF.Cos(b) * thick) + w * MathF.Sin(b) * thick; } Grid(m, g, (_, _) => (col, mat), true); }

    const float Front = -M.Pi / 2, Back = M.Pi / 2;
    /// A shell of rings about the y axis. `a` runs round it (Front, Back; 0 is the right) and `y` up it.
    sealed class Cloth(MeshBuilder m, Func<float, (float rx, float rz, float cz)> prof, Func<float, float, float>? warp = null, float square = 1)
    {
        public Vector3 At(float a, float y, float o = 0) { var (rx, rz, cz) = prof(y); float w = o + (warp?.Invoke(a, y) ?? 0), c = MathF.Cos(a), s = MathF.Sin(a); if (square != 1) { c = MathF.Sign(c) * MathF.Pow(MathF.Abs(c), square); s = MathF.Sign(s) * MathF.Pow(MathF.Abs(s), square); } return X(c * MathF.Max(rx + w, .001f), y, s * MathF.Max(rz + w, .001f) + cz); }
        public void Body(float y0, float y1, int n, int seg, Func<float, float, (uint, Mat)?>? col = null) { var p = new Vector3[n + 1, seg + 1]; for (int i = 0; i <= n; i++) for (int j = 0; j <= seg; j++) p[i, j] = At(j * M.Tau / seg, M.Lerp(y0, y1, i / (float)n)); Grid(m, p, (i, j) => col == null ? (White, Mat.Plain) : col((j + .5f) * M.Tau / seg, M.Lerp(y0, y1, (i + .5f) / n)), true); }
        /// A raised panel, with a thin edge all round.
        public void Patch(float a0, float a1, float y0, float y1, float o, uint c, Mat mat = Mat.Plain, int na = 6, int ny = 5)
        {
            Vector3 P(int i, int j, float q) => At(M.Lerp(a0, a1, i / (float)na), M.Lerp(y0, y1, j / (float)ny), q); void Q(Vector3 a, Vector3 b, Vector3 d, Vector3 e, uint cc) => m.Quad(a, b, d, e, cc, mat);
            for (int i = 0; i < na; i++) for (int j = 0; j < ny; j++) { uint k = (uint)m.V.Count; Vector3 a = P(i, j, o), b = P(i + 1, j, o), d = P(i + 1, j + 1, o), e = P(i, j + 1, o); var n = Vector3.Cross(b - a, e - a); n = n.LengthSquared() < 1e-14f ? Vector3.UnitY : Vector3.Normalize(n); if (Vector3.Dot(n, a - X(0, a.Y, prof(a.Y).cz)) < 0) n = -n; foreach (var v in new[] { a, b, d, e }) m.V.Add(new(v, n, default, c, mat)); foreach (uint z in new uint[] { 0, 1, 2, 0, 2, 3 }) m.I.Add(k + z); }
            for (int i = 0; i < na; i++) { Q(P(i, 0, -.002f), P(i + 1, 0, -.002f), P(i + 1, 0, o), P(i, 0, o), c); Q(P(i, ny, -.002f), P(i + 1, ny, -.002f), P(i + 1, ny, o), P(i, ny, o), c); } for (int j = 0; j < ny; j++) { Q(P(0, j, -.002f), P(0, j + 1, -.002f), P(0, j + 1, o), P(0, j, o), c); Q(P(na, j, -.002f), P(na, j + 1, -.002f), P(na, j + 1, o), P(na, j, o), c); }
        }
        /// A seam or drawstring that lies on the surface.
        public void Line((float a, float y)[] k, float r, uint c, Mat mat = Mat.Plain, float o = 0, int steps = 8, int seg = 5) { var p = new Vector3[steps + 1]; for (int i = 0; i <= steps; i++) { float t = i / (float)steps * (k.Length - 1); int q = Math.Min((int)t, k.Length - 2); p[i] = At(M.Lerp(k[q].a, k[q + 1].a, t - q), M.Lerp(k[q].y, k[q + 1].y, t - q), o); } Tube(m, p, [r], steps, seg, c, mat); }
    }
}

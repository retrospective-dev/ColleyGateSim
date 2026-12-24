using System.Numerics;
namespace Phyrexian;

/// Sculpting with distances: shapes that melt into one another, and the mesh that wraps them.
public static class Clay
{
    public delegate float Shape(Vector3 p);
    public static float Min(float a, float b, float k) { float h = MathF.Max(k - MathF.Abs(a - b), 0) / k; return MathF.Min(a, b) - h * h * k * .25f; }
    public static float Max(float a, float b, float k) => -Min(-a, -b, k);
    public static float Ball(Vector3 p, Vector3 c, float r) => Vector3.Distance(p, c) - r;
    public static float Egg(Vector3 p, Vector3 c, Vector3 r) { p -= c; float a = (p / r).Length(), b = (p / (r * r)).Length(); return b < 1e-6f ? -MathF.Min(r.X, MathF.Min(r.Y, r.Z)) : a * (a - 1) / b; }
    public static float Rod(Vector3 p, Vector3 a, Vector3 b, float r) { var ab = b - a; return Vector3.Distance(p, a + ab * Math.Clamp(Vector3.Dot(p - a, ab) / ab.LengthSquared(), 0, 1)) - r; }
    /// A rod thicker at one end than the other.
    public static float Cone(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
    {
        var ba = b - a; float l2 = ba.LengthSquared(), rr = ra - rb, a2 = l2 - rr * rr, il2 = 1 / l2; var pa = p - a; float y = Vector3.Dot(pa, ba), z = y - l2; var xx = pa * l2 - ba * y; float x2 = xx.LengthSquared(), y2 = y * y * l2, z2 = z * z * l2, k = MathF.Sign(rr) * rr * rr * x2;
        if (a2 <= 0) return MathF.Min(Vector3.Distance(p, a) - ra, Vector3.Distance(p, b) - rb); if (MathF.Sign(z) * a2 * z2 > k) return MathF.Sqrt(x2 + z2) * il2 - rb; if (MathF.Sign(y) * a2 * y2 < k) return MathF.Sqrt(x2 + y2) * il2 - ra; return (MathF.Sqrt(x2 * a2 * il2) + y * rr) * il2 - ra;
    }
    public static float Box(Vector3 p, Vector3 c, Vector3 h, float r) { var q = Vector3.Abs(p - c) - h + new Vector3(r); return Vector3.Max(q, default).Length() + MathF.Min(MathF.Max(q.X, MathF.Max(q.Y, q.Z)), 0) - r; }
    /// Presses a line into a surface, as a seam or a fold.
    public static float Groove(float d, float line, float depth, float soft) => Max(d, -(line - depth), soft);

    /// Wraps a shape in triangles about `h` across, with every corner pulled onto the true surface.
    public static (List<Vector3> p, List<Vector3> n, List<uint> i) Wrap(Shape f, Vector3 lo, Vector3 hi, float h)
    {
        var s = hi - lo; int nx = (int)MathF.Ceiling(s.X / h) + 1, ny = (int)MathF.Ceiling(s.Y / h) + 1, nz = (int)MathF.Ceiling(s.Z / h) + 1; var v = new float[nx * ny * nz]; Array.Fill(v, 1f); int At(int x, int y, int z) => (z * ny + y) * nx + x; const int B = 5;
        for (int bz = 0; bz < nz; bz += B) for (int by = 0; by < ny; by += B) for (int bx = 0; bx < nx; bx += B)
                { // skip blocks that are nowhere near the surface
                    float d = f(lo + new Vector3(bx + (B - 1) / 2f, by + (B - 1) / 2f, bz + (B - 1) / 2f) * h); if (MathF.Abs(d) > h * B * 1.75f) { if (d < 0) for (int z = bz; z < Math.Min(bz + B, nz); z++) for (int y = by; y < Math.Min(by + B, ny); y++) for (int x = bx; x < Math.Min(bx + B, nx); x++) v[At(x, y, z)] = -1; continue; }
                    for (int z = bz; z < Math.Min(bz + B, nz); z++) for (int y = by; y < Math.Min(by + B, ny); y++) for (int x = bx; x < Math.Min(bx + B, nx); x++) v[At(x, y, z)] = f(lo + new Vector3(x, y, z) * h);
                }
        var id = new int[v.Length]; Array.Fill(id, -1); var P = new List<Vector3>(); var N = new List<Vector3>(); var I = new List<uint>(); Span<float> c = stackalloc float[8]; float e = MathF.Max(h * .3f, .0012f);
        Vector3 Grad(Vector3 p) { var g = new Vector3(f(p + new Vector3(e, 0, 0)) - f(p - new Vector3(e, 0, 0)), f(p + new Vector3(0, e, 0)) - f(p - new Vector3(0, e, 0)), f(p + new Vector3(0, 0, e)) - f(p - new Vector3(0, 0, e))); return g / (2 * e); }
        for (int z = 0; z < nz - 1; z++) for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++)
                {
                    int m = 0; for (int k = 0; k < 8; k++) { c[k] = v[At(x + (k & 1), y + (k >> 1 & 1), z + (k >> 2))]; if (c[k] < 0) m |= 1 << k; } if (m is 0 or 255) continue; Vector3 q = default; int n = 0;
                    for (int a = 0; a < 8; a++) for (int ax = 0; ax < 3; ax++) { int b = a | 1 << ax; if (b == a || (c[a] < 0) == (c[b] < 0)) continue; float t = c[a] / (c[a] - c[b]); var pa = new Vector3(a & 1, a >> 1 & 1, a >> 2); var pb = new Vector3(b & 1, b >> 1 & 1, b >> 2); q += Vector3.Lerp(pa, pb, t); n++; }
                    var p = lo + (new Vector3(x, y, z) + q / n) * h; var g = Grad(p); for (int k = 0; k < 2; k++) { float l = g.LengthSquared(); if (l < .04f) break; var step = g * (f(p) / l); if (step.Length() > h * .7f) step = Vector3.Normalize(step) * h * .7f; p -= step; if (k == 0) g = Grad(p); }
                    id[At(x, y, z)] = P.Count; P.Add(p); N.Add(g.LengthSquared() > 1e-8f ? Vector3.Normalize(g) : Vector3.UnitY);
                }
        void Face(int a, int b, int d, int q)
        {
            if (a < 0 || b < 0 || d < 0 || q < 0) return; var k = Vector3.Cross(P[b] - P[a], P[d] - P[a]) + Vector3.Cross(P[d] - P[a], P[q] - P[a]); if (Vector3.Dot(k, N[a] + N[b] + N[d] + N[q]) < 0) (b, q) = (q, b);
            if (Vector3.DistanceSquared(P[a], P[d]) <= Vector3.DistanceSquared(P[b], P[q])) I.AddRange([(uint)a, (uint)b, (uint)d, (uint)a, (uint)d, (uint)q]); else I.AddRange([(uint)a, (uint)b, (uint)q, (uint)b, (uint)d, (uint)q]);
        }
        for (int z = 1; z < nz - 1; z++) for (int y = 1; y < ny - 1; y++) for (int x = 1; x < nx - 1; x++)
                {
                    bool s0 = v[At(x, y, z)] < 0; if (s0 != v[At(x + 1, y, z)] < 0) Face(id[At(x, y - 1, z - 1)], id[At(x, y, z - 1)], id[At(x, y, z)], id[At(x, y - 1, z)]); if (s0 != v[At(x, y + 1, z)] < 0) Face(id[At(x - 1, y, z - 1)], id[At(x, y, z - 1)], id[At(x, y, z)], id[At(x - 1, y, z)]); if (s0 != v[At(x, y, z + 1)] < 0) Face(id[At(x - 1, y - 1, z)], id[At(x, y - 1, z)], id[At(x, y, z)], id[At(x - 1, y, z)]);
                }
        return (P, N, I);
    }
}

using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
namespace Phyrexian;

[StructLayout(LayoutKind.Sequential)] public struct Skin(byte a, byte b, byte wb, byte palette) { public byte A = a, B = b, WeightB = wb, Palette = palette; }

/// Triangles whose corners each follow up to two bones and take their colour from the figure's palette.
public sealed class SkinBuilder
{
    public readonly List<Vertex> V = new(); public readonly List<Skin> S = new(); public readonly List<uint> I = new();
    public int Tris => I.Count / 3;
    /// A smooth sheet of points, n along and m across; `wrap` closes it into a tube.
    public void Sheet(int n, int m, Func<int, int, Vector3> at, Func<int, int, Skin> skin, Func<int, int, (Vector2 uv, uint col)> paint, Mat mat, Vector3? inside = null, Func<int, int, Vector3, Vector3>? bend = null, bool wrap = true)
    {
        uint k = (uint)V.Count; var P = new Vector3[n, m]; for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) P[i, j] = at(i, j);
        for (int i = 0; i < n; i++)
        {
            var mid = Vector3.Zero; for (int j = 0; j < m; j++) mid += P[i, j] / m;
            for (int j = 0; j < m; j++)
            {
                int l = j == 0 ? wrap ? m - 2 : 0 : j - 1, r = j == m - 1 ? wrap ? 1 : m - 1 : j + 1; var a = P[Math.Min(i + 1, n - 1), j] - P[Math.Max(i - 1, 0), j]; var c = P[i, r] - P[i, l]; var q = Vector3.Cross(a, c); var o = P[i, j] - (inside ?? mid);
                var N = q.LengthSquared() > 1e-16f ? Vector3.Normalize(q) : o.LengthSquared() > 1e-12f ? Vector3.Normalize(o) : Vector3.UnitY; if (Vector3.Dot(N, o) < 0) N = -N; if (bend != null) N = Vector3.Normalize(bend(i, j, N)); var (uv, col) = paint(i, j); V.Add(new(P[i, j], N, uv, col, mat)); S.Add(skin(i, j));
            }
        }
        for (int i = 0; i + 1 < n; i++) for (int j = 0; j + 1 < m; j++) { uint a = k + (uint)(i * m + j), b = a + 1, c = a + (uint)m, d = c + 1; I.AddRange([a, c, d, a, d, b]); }
    }
}

/// A skinned mesh with two lists of figures to draw: those in view and those near enough to cast a shadow.
public sealed class SkinnedMesh
{
    readonly int vao, vbo, sbo, ibo, inst, count; public readonly List<int> View = new(), Cast = new(); int nv, nc; public int Tris => count / 3;
    public unsafe SkinnedMesh(SkinBuilder b)
    {
        count = b.I.Count; vao = GL.GenVertexArray(); GL.BindVertexArray(vao); vbo = GL.GenBuffer(); sbo = GL.GenBuffer(); ibo = GL.GenBuffer(); inst = GL.GenBuffer(); var v = CollectionsMarshal.AsSpan(b.V); var s = CollectionsMarshal.AsSpan(b.S); var i = CollectionsMarshal.AsSpan(b.I);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo); fixed (Vertex* p = v) GL.BufferData(BufferTarget.ArrayBuffer, v.Length * Vertex.Size, (nint)p, BufferUsageHint.StaticDraw); void A(int l, int n, VertexAttribPointerType t, bool norm, int off) { GL.EnableVertexAttribArray(l); GL.VertexAttribPointer(l, n, t, norm, Vertex.Size, off); }
        A(0, 3, VertexAttribPointerType.Float, false, 0); A(1, 3, VertexAttribPointerType.Float, false, 12); A(2, 2, VertexAttribPointerType.Float, false, 24); A(3, 4, VertexAttribPointerType.UnsignedByte, true, 32); A(4, 1, VertexAttribPointerType.Float, false, 36);
        GL.BindBuffer(BufferTarget.ArrayBuffer, sbo); fixed (Skin* p = s) GL.BufferData(BufferTarget.ArrayBuffer, s.Length * 4, (nint)p, BufferUsageHint.StaticDraw); GL.EnableVertexAttribArray(10); GL.VertexAttribIPointer(10, 4, VertexAttribIntegerType.UnsignedByte, 4, 0);
        GL.BindBuffer(BufferTarget.ArrayBuffer, inst); GL.EnableVertexAttribArray(11); GL.VertexAttribIPointer(11, 1, VertexAttribIntegerType.Int, 4, 0); GL.VertexAttribDivisor(11, 1);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ibo); fixed (uint* p = i) GL.BufferData(BufferTarget.ElementArrayBuffer, i.Length * 4, (nint)p, BufferUsageHint.StaticDraw); GL.BindVertexArray(0);
    }
    public unsafe void Upload() { nv = View.Count; nc = Cast.Count; if (nv + nc == 0) return; var all = View.Concat(Cast).ToArray(); GL.BindBuffer(BufferTarget.ArrayBuffer, inst); GL.BufferData(BufferTarget.ArrayBuffer, all.Length * 4, all, BufferUsageHint.StreamDraw); }
    public void Draw(bool shadow) { int n = shadow ? nc : nv; if (n == 0) return; GL.BindVertexArray(vao); GL.DrawElementsInstancedBaseInstance(PrimitiveType.Triangles, count, DrawElementsType.UnsignedInt, 0, n, shadow ? nv : 0); }
}

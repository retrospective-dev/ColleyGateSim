using System.IO.Compression;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
namespace Bostin;

/// Helpers for the embedded, gzipped assets.
public static class Assets
{
    static readonly List<Assembly> from = [typeof(Assets).Assembly];
    /// Lets a game add its own embedded files; they are found after the engine's.
    public static void Register(Assembly a) { lock (from) if (!from.Contains(a)) from.Add(a); }
    public static byte[] Bytes(string name)
    {
        using var s = from.Select(a => a.GetManifestResourceStream(name)).FirstOrDefault(x => x != null) ?? throw new FileNotFoundException(name);
        using var m = new MemoryStream();
        if (name.EndsWith(".gz")) { using var g = new GZipStream(s, CompressionMode.Decompress); g.CopyTo(m); } else s.CopyTo(m);
        return m.ToArray();
    }
    public static string Text(string name) => System.Text.Encoding.UTF8.GetString(Bytes(name));
}

public static class M
{
    public const float Pi = MathF.PI, Tau = MathF.PI * 2;
    public static float Clamp(float v, float a, float b) => MathF.Min(MathF.Max(v, a), b);
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static float Smooth(float a, float b, float x) { x = Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    /// Frame-rate independent approach factor.
    public static float Damp(float rate, float dt) => 1 - MathF.Exp(-rate * dt);
    public static float Wrap(float a) { a %= Tau; return a > Pi ? a - Tau : a < -Pi ? a + Tau : a; }
    /// Headings are compass style: 0 = north (-z), clockwise.
    public static Vector2 Fwd(float yaw) => new(MathF.Sin(yaw), -MathF.Cos(yaw));
    public static Vector2 Right(float yaw) => new(MathF.Cos(yaw), MathF.Sin(yaw));
    public static Vector2 RightOf(Vector2 f) => new(-f.Y, f.X);
    public static float Yaw(Vector2 f) => MathF.Atan2(f.X, -f.Y);
    public static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    public static Vector2 Norm(Vector2 v) { float l = v.Length(); return l > 1e-6f ? v / l : Vector2.UnitX; }
    public static uint Rgba(float r, float g, float b, float a = 1) =>
        (uint)(Clamp(r, 0, 1) * 255) | (uint)(Clamp(g, 0, 1) * 255) << 8 | (uint)(Clamp(b, 0, 1) * 255) << 16 | (uint)(Clamp(a, 0, 1) * 255) << 24;
    public static uint Hex(int rgb, float a = 1) => Rgba((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);
}

/// Surface shading models implemented in scene.frag.
public enum Mat { Plain, Brick, Roof, Asphalt, Paving, Grass, Window, ShopGlass, Leaf, Cladding, Water, NightGlow, Paint, Text, Blocks, Render, Marking, Yard, Woodland, Glow, HeadLamp, TailLamp, CarGlass, Field, Door, Solid, LeafCard, Ballast, Boards, FloorTile, Wallpaper, Carpet, Pane, Face, Skin }

[StructLayout(LayoutKind.Sequential)]
public struct Vertex(Vector3 p, Vector3 n, Vector2 uv, uint c, Mat m)
{
    public Vector3 P = p, N = n; public Vector2 UV = uv; public uint C = c; public float M = (float)m;
    public const int Size = 40;
}

/// Growable triangle list used to assemble static geometry on the CPU.
public sealed class MeshBuilder
{
    public readonly List<Vertex> V = new(); public readonly List<uint> I = new();
    /// For things only seen from far off: rounded boxes come out square and curves get few sides.
    public bool Rough;
    public void Tri(Vector3 a, Vector3 b, Vector3 c, uint col, Mat m, Vector2 ua = default, Vector2 ub = default, Vector2 uc = default)
    {
        var n = Vector3.Cross(b - a, c - a); float l = n.Length(); if (l < 1e-7f) return; n /= l;
        uint k = (uint)V.Count; V.Add(new(a, n, ua, col, m)); V.Add(new(b, n, ub, col, m)); V.Add(new(c, n, uc, col, m)); I.Add(k); I.Add(k + 1); I.Add(k + 2);
    }
    /// Counter-clockwise quad seen from the front; uv runs a(0,0) b(u,0) c(u,v) d(0,v) unless given.
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint col, Mat m, Vector2 uv0, Vector2 uv1)
    {
        var n = Vector3.Cross(b - a, d - a); if (n.LengthSquared() < 1e-12f) n = Vector3.Cross(c - b, d - b); n = Vector3.Normalize(n);
        uint k = (uint)V.Count;
        V.Add(new(a, n, uv0, col, m)); V.Add(new(b, n, new(uv1.X, uv0.Y), col, m)); V.Add(new(c, n, uv1, col, m)); V.Add(new(d, n, new(uv0.X, uv1.Y), col, m));
        I.Add(k); I.Add(k + 1); I.Add(k + 2); I.Add(k); I.Add(k + 2); I.Add(k + 3);
    }
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint col, Mat m) => Quad(a, b, c, d, col, m, Vector2.Zero, new((b - a).Length(), (d - a).Length()));
    /// Box from a centre, a horizontal axis and half extents.
    public void Box(Vector3 c, Vector2 axis, float hx, float hy, float hz, uint col, Mat m, bool bottom = false)
    {
        var x = new Vector3(axis.X, 0, axis.Y) * hx; var z = new Vector3(-axis.Y, 0, axis.X) * hz; var y = new Vector3(0, hy, 0);
        Quad(c - x + z - y, c + x + z - y, c + x + z + y, c - x + z + y, col, m);
        Quad(c + x - z - y, c - x - z - y, c - x - z + y, c + x - z + y, col, m);
        Quad(c + x + z - y, c + x - z - y, c + x - z + y, c + x + z + y, col, m);
        Quad(c - x - z - y, c - x + z - y, c - x + z + y, c - x - z + y, col, m);
        Quad(c - x + z + y, c + x + z + y, c + x - z + y, c - x - z + y, col, m);
        if (bottom) Quad(c - x - z - y, c + x - z - y, c + x + z - y, c - x + z - y, col, m);
    }
    /// A box with its edges rounded off by `rad`; more `seg` is rounder.
    public void Soft(Vector3 c, Vector2 axis, float hx, float hy, float hz, float rad, uint col, Mat m, int seg = 2)
    {
        float least = MathF.Min(hx, MathF.Min(hy, hz)); if (Rough || least < .012f || rad < .003f) { Box(c, axis, hx, hy, hz, col, m, true); return; } rad = MathF.Min(rad, least * .98f); seg = Math.Max(1, seg);
        var X = new Vector3(axis.X, 0, axis.Y); var Z = new Vector3(-axis.Y, 0, axis.X); var h = new Vector3(hx, hy, hz); int n = seg * 2 + 1; // steps across a face: a curve, the flat, a curve
        for (int f = 0; f < 6; f++)
        {
            int d = f / 2, u = (d + 1) % 3, v = (d + 2) % 3; float s = f % 2 == 0 ? 1 : -1; uint k = (uint)V.Count;
            for (int i = 0; i <= n; i++) for (int j = 0; j <= n; j++)
            {
                float Lean(int t) => t <= seg ? -MathF.Tan(MathF.PI / 4 * (seg - t) / seg) : MathF.Tan(MathF.PI / 4 * (t - seg - 1) / seg); Vector3 q = default, o = default; q[d] = s; q[u] = Lean(i); q[v] = Lean(j) * s; q = Vector3.Normalize(q); o[d] = s * (h[d] - rad); o[u] = (i <= seg ? -1 : 1) * (h[u] - rad); o[v] = (j <= seg ? -1 : 1) * s * (h[v] - rad);
                var p = o + q * rad; V.Add(new(c + X * p.X + Vector3.UnitY * p.Y + Z * p.Z, X * q.X + Vector3.UnitY * q.Y + Z * q.Z, new(p[u], p[v]), col, m));
            }
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { uint a = k + (uint)(i * (n + 1) + j), b = a + (uint)n + 1; I.Add(a); I.Add(b); I.Add(b + 1); I.Add(a); I.Add(b + 1); I.Add(a + 1); }
        }
    }
    public void Cylinder(Vector3 a, Vector3 b, float ra, float rb, int seg, uint col, Mat m, bool caps = true)
    {
        if (Rough) seg = Math.Min(seg, 7); var d = Vector3.Normalize(b - a); var u = Vector3.Normalize(Vector3.Cross(d, MathF.Abs(d.Y) > .9f ? Vector3.UnitX : Vector3.UnitY)); var w = Vector3.Cross(d, u);
        uint k = (uint)V.Count;
        for (int i = 0; i <= seg; i++)
        {
            float t = i * M.Tau / seg; var n = u * MathF.Cos(t) + w * MathF.Sin(t);
            V.Add(new(a + n * ra, n, new(t, 0), col, m)); V.Add(new(b + n * rb, n, new(t, 1), col, m));
        }
        for (uint i = 0; i < seg; i++) { uint q = k + i * 2; I.Add(q); I.Add(q + 2); I.Add(q + 3); I.Add(q); I.Add(q + 3); I.Add(q + 1); }
        if (!caps) return;
        for (int s = 0; s < 2; s++)
        {
            var (p, n, r) = s == 0 ? (a, -d, ra) : (b, d, rb); if (r < .001f) continue; uint c = (uint)V.Count; V.Add(new(p, n, default, col, m));
            for (int i = 0; i <= seg; i++) { float t = i * M.Tau / seg; V.Add(new(p + (u * MathF.Cos(t) + w * MathF.Sin(t)) * r, n, default, col, m)); }
            for (uint i = 0; i < seg; i++) { I.Add(c); I.Add(c + 1 + (s == 0 ? i + 1 : i)); I.Add(c + 1 + (s == 0 ? i : i + 1)); }
        }
    }
    /// Lumpy sphere (subdivided octahedron) for foliage and heads.
    public void Blob(Vector3 c, Vector3 r, int sub, uint col, Mat m, float lump = 0, int seed = 0)
    {
        if (Rough) sub = Math.Min(sub, 1); var pts = new List<Vector3> { new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1) };
        var tri = new List<int> { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 4, 3, 0, 1, 3, 4, 5, 3, 1, 0, 3, 5 };
        for (int s = 0; s < sub; s++)
        {
            var mid = new Dictionary<(int, int), int>(); var nt = new List<int>();
            int Mid(int a, int b) { var k = a < b ? (a, b) : (b, a); if (!mid.TryGetValue(k, out int i)) { i = pts.Count; pts.Add(Vector3.Normalize(pts[a] + pts[b])); mid[k] = i; } return i; }
            for (int i = 0; i < tri.Count; i += 3) { int a = tri[i], b = tri[i + 1], d = tri[i + 2], x = Mid(a, b), y = Mid(b, d), z = Mid(d, a); nt.AddRange([a, x, z, x, b, y, z, y, d, x, y, z]); }
            tri = nt;
        }
        uint k0 = (uint)V.Count;
        foreach (var p in pts)
        {
            float l = 1 + lump * (MathF.Sin(p.X * 5.1f + seed) * MathF.Sin(p.Y * 4.7f + seed * 1.7f) + .6f * MathF.Sin(p.Z * 8.3f + p.X * 6 + seed * 2.3f));
            V.Add(new(c + p * r * l, Vector3.Normalize(p / r), new(p.X + p.Z, p.Y), col, m));
        }
        foreach (int i in tri) I.Add(k0 + (uint)i);
    }
    public Mesh Build() => new(CollectionsMarshal.AsSpan(V), CollectionsMarshal.AsSpan(I));
}

public sealed class Mesh
{
    public readonly int Vao, Count; readonly int vbo, ibo;
    public unsafe Mesh(ReadOnlySpan<Vertex> v, ReadOnlySpan<uint> i)
    {
        Count = i.Length; Vao = GL.GenVertexArray(); GL.BindVertexArray(Vao); vbo = GL.GenBuffer(); ibo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo); fixed (Vertex* p = v) GL.BufferData(BufferTarget.ArrayBuffer, v.Length * Vertex.Size, (nint)p, BufferUsageHint.StaticDraw);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ibo); fixed (uint* p = i) GL.BufferData(BufferTarget.ElementArrayBuffer, i.Length * 4, (nint)p, BufferUsageHint.StaticDraw);
        void A(int l, int n, VertexAttribPointerType t, bool norm, int off) { GL.EnableVertexAttribArray(l); GL.VertexAttribPointer(l, n, t, norm, Vertex.Size, off); }
        A(0, 3, VertexAttribPointerType.Float, false, 0); A(1, 3, VertexAttribPointerType.Float, false, 12); A(2, 2, VertexAttribPointerType.Float, false, 24);
        A(3, 4, VertexAttribPointerType.UnsignedByte, true, 32); A(4, 1, VertexAttribPointerType.Float, false, 36); GL.BindVertexArray(0);
    }
    public void Dispose() { GL.DeleteVertexArray(Vao); GL.DeleteBuffer(vbo); GL.DeleteBuffer(ibo); }
    public void Draw() { GL.BindVertexArray(Vao); GL.DrawElements(PrimitiveType.Triangles, Count, DrawElementsType.UnsignedInt, 0); }
    /// Part of the mesh as it is on the graphics card, and a way to change it there.
    public unsafe Vertex[] Vertices(int first, int n) { var v = new Vertex[n]; GL.BindBuffer(BufferTarget.ArrayBuffer, vbo); fixed (Vertex* p = v) GL.GetBufferSubData(BufferTarget.ArrayBuffer, first * Vertex.Size, n * Vertex.Size, (nint)p); return v; }
    public unsafe uint[] Indices(int first, int n) { var v = new uint[n]; GL.BindVertexArray(0); GL.BindBuffer(BufferTarget.ArrayBuffer, ibo); fixed (uint* p = v) GL.GetBufferSubData(BufferTarget.ArrayBuffer, first * 4, n * 4, (nint)p); return v; }
    public unsafe void Replace(int first, Vertex[] v) { GL.BindBuffer(BufferTarget.ArrayBuffer, vbo); fixed (Vertex* p = v) GL.BufferSubData(BufferTarget.ArrayBuffer, first * Vertex.Size, v.Length * Vertex.Size, (nint)p); }
    public void DrawRange(int first, int count) { if (count > 0) { GL.BindVertexArray(Vao); GL.DrawElements(PrimitiveType.Triangles, count, DrawElementsType.UnsignedInt, first * 4); } }
}

[StructLayout(LayoutKind.Sequential)] public struct Instance(Matrix4x4 m, Vector4 tint) { public Matrix4x4 M = m; public Vector4 Tint = tint; }

/// A mesh drawn many times per frame from a streamed per-instance buffer.
public sealed class InstancedMesh
{
    readonly Mesh mesh; readonly int buf; public readonly List<Instance> Items = new();
    public InstancedMesh(MeshBuilder b)
    {
        mesh = b.Build(); buf = GL.GenBuffer(); GL.BindVertexArray(mesh.Vao); GL.BindBuffer(BufferTarget.ArrayBuffer, buf);
        for (int i = 0; i < 5; i++) { GL.EnableVertexAttribArray(5 + i); GL.VertexAttribPointer(5 + i, 4, VertexAttribPointerType.Float, false, 80, i * 16); GL.VertexAttribDivisor(5 + i, 1); }
        GL.BindVertexArray(0);
    }
    public int Tris => mesh.Count / 3;
    public void Dispose() { mesh.Dispose(); GL.DeleteBuffer(buf); }
    public void Add(in Matrix4x4 m, Vector4 tint) => Items.Add(new(m, tint));
    public unsafe void Upload()
    {
        if (Items.Count == 0) return; GL.BindBuffer(BufferTarget.ArrayBuffer, buf);
        fixed (Instance* p = CollectionsMarshal.AsSpan(Items)) GL.BufferData(BufferTarget.ArrayBuffer, Items.Count * 80, (nint)p, BufferUsageHint.StreamDraw);
    }
    public int Triangles => mesh.Count / 3 * Items.Count; public void Draw() { if (Items.Count == 0) return; GL.BindVertexArray(mesh.Vao); GL.DrawElementsInstanced(PrimitiveType.Triangles, mesh.Count, DrawElementsType.UnsignedInt, 0, Items.Count); }
}

public sealed class Shader
{
    readonly int id; readonly Dictionary<string, int> loc = new();
    public Shader(string vert, string frag, string defines = "")
    {
        int C(ShaderType t, string f)
        {
            int s = GL.CreateShader(t); GL.ShaderSource(s, "#version 450 core\n" + defines + "\n" + Assets.Text(f)); GL.CompileShader(s);
            GL.GetShader(s, ShaderParameter.CompileStatus, out int ok); if (ok == 0) throw new Exception(f + ": " + GL.GetShaderInfoLog(s)); return s;
        }
        id = GL.CreateProgram(); int a = C(ShaderType.VertexShader, vert), b = C(ShaderType.FragmentShader, frag); GL.AttachShader(id, a); GL.AttachShader(id, b); GL.LinkProgram(id);
        GL.GetProgram(id, GetProgramParameterName.LinkStatus, out int k); if (k == 0) throw new Exception(vert + "+" + frag + ": " + GL.GetProgramInfoLog(id)); GL.DeleteShader(a); GL.DeleteShader(b);
    }
    int L(string n) { if (!loc.TryGetValue(n, out int l)) loc[n] = l = GL.GetUniformLocation(id, n); return l; }
    public Shader Use() { GL.UseProgram(id); return this; }
    public unsafe void Set(string n, Matrix4x4 m) => GL.UniformMatrix4(L(n), 1, false, (float*)&m);   // row-vector layout == GL column-major
    public unsafe void Set(string n, Matrix4x4[] m) { fixed (Matrix4x4* p = m) GL.UniformMatrix4(L(n), m.Length, false, (float*)p); }
    public unsafe void Set(string n, Vector4[] v, int count) { if (count > 0) fixed (Vector4* p = v) GL.Uniform4(L(n), count, (float*)p); }
    public void Set(string n, Vector4 v) => GL.Uniform4(L(n), v.X, v.Y, v.Z, v.W);
    public void Set(string n, Vector3 v) => GL.Uniform3(L(n), v.X, v.Y, v.Z);
    public void Set(string n, Vector2 v) => GL.Uniform2(L(n), v.X, v.Y);
    public void Set(string n, float v) => GL.Uniform1(L(n), v);
    public void Set(string n, int v) => GL.Uniform1(L(n), v);
}

public struct Frustum
{
    Vector4 l, r, b, t, n;
    public Frustum(Matrix4x4 m)
    {
        Vector4 C(int i) => new(m[0, i], m[1, i], m[2, i], m[3, i]);
        static Vector4 N(Vector4 p) => p / new Vector3(p.X, p.Y, p.Z).Length();
        var w = C(3); l = N(w + C(0)); r = N(w - C(0)); b = N(w + C(1)); t = N(w - C(1)); n = MathF.Abs(w.X) + MathF.Abs(w.Y) + MathF.Abs(w.Z) > .001f ? N(w) : new(0, 0, 0, 1e9f);
    }
    public readonly bool Sphere(Vector3 c, float rad)
    {
        var p = new Vector4(c, 1);
        return Vector4.Dot(l, p) > -rad && Vector4.Dot(r, p) > -rad && Vector4.Dot(b, p) > -rad && Vector4.Dot(t, p) > -rad && Vector4.Dot(n, p) > -rad;
    }
}

/// Minimal PNG writer for screenshots.
public static class Png
{
    public static void Save(string path, int w, int h, byte[] rgbBottomUp)
    {
        using var f = File.Create(path); f.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        void Chunk(string t, byte[] d)
        {
            var b = new byte[d.Length + 4]; System.Text.Encoding.ASCII.GetBytes(t, b); d.CopyTo(b, 4); uint c = ~0u;
            foreach (byte x in b) { c ^= x; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ c >> 1 : c >> 1; }
            f.Write(BE(d.Length)); f.Write(b); f.Write(BE((int)~c));
        }
        static byte[] BE(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
        Chunk("IHDR", [.. BE(w), .. BE(h), 8, 2, 0, 0, 0]);
        using var m = new MemoryStream(); using (var z = new ZLibStream(m, CompressionLevel.Fastest, true)) for (int y = h - 1; y >= 0; y--) { z.WriteByte(0); z.Write(rgbBottomUp, y * w * 3, w * 3); }
        Chunk("IDAT", m.ToArray()); Chunk("IEND", []);
    }
}

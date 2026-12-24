using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
namespace Phyrexian;

/// A corner of a mesh that bends: up to four bones pull on it.
[StructLayout(LayoutKind.Sequential)]
public struct SkinVertex { public Vector3 P, N; public uint C; public float M; public uint Bones, Weights; public const int Size = 40; }

/// One drawn copy: where its bones start, a colour, and two sets of numbers the shader can use (faces use them for expression and eye colour).
[StructLayout(LayoutKind.Sequential)]
public struct SkinInstance { public Vector4 Tint, A, B; public int First; public const int Size = 52; }

/// Every bone of everybody drawn this frame, in one buffer on the graphics card.
public sealed class Skeletons
{
    readonly int buf = GL.GenBuffer(); public readonly List<Matrix4x4> Bones = new();
    public int Add(ReadOnlySpan<Matrix4x4> pose) { int at = Bones.Count; Bones.AddRange(pose); return at; }
    public unsafe void Upload()
    {
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, buf); int n = Math.Max(Bones.Count, 1); var span = CollectionsMarshal.AsSpan(Bones); fixed (Matrix4x4* p = span) GL.BufferData(BufferTarget.ShaderStorageBuffer, n * 64, (nint)p, BufferUsageHint.StreamDraw); Bind();
    }
    public void Bind() => GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, buf);
}

/// A bending mesh drawn many times a frame.
public sealed class SkinnedMesh
{
    readonly int vao, vbo, ibo, buf; public readonly int Count; public readonly List<SkinInstance> Items = new(); public int Tris => Count / 3;
    public unsafe SkinnedMesh(SkinVertex[] v, uint[] i)
    {
        Count = i.Length; vao = GL.GenVertexArray(); GL.BindVertexArray(vao); vbo = GL.GenBuffer(); ibo = GL.GenBuffer(); buf = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo); fixed (SkinVertex* p = v) GL.BufferData(BufferTarget.ArrayBuffer, v.Length * SkinVertex.Size, (nint)p, BufferUsageHint.StaticDraw);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ibo); fixed (uint* p = i) GL.BufferData(BufferTarget.ElementArrayBuffer, i.Length * 4, (nint)p, BufferUsageHint.StaticDraw);
        void A(int l, int n, VertexAttribPointerType t, bool norm, int off, int stride, int div) { GL.EnableVertexAttribArray(l); GL.VertexAttribPointer(l, n, t, norm, stride, off); if (div > 0) GL.VertexAttribDivisor(l, div); }
        A(0, 3, VertexAttribPointerType.Float, false, 0, 40, 0); A(1, 3, VertexAttribPointerType.Float, false, 12, 40, 0); A(3, 4, VertexAttribPointerType.UnsignedByte, true, 24, 40, 0); A(4, 1, VertexAttribPointerType.Float, false, 28, 40, 0);
        GL.EnableVertexAttribArray(5); GL.VertexAttribIPointer(5, 4, VertexAttribIntegerType.UnsignedByte, 40, 32); A(6, 4, VertexAttribPointerType.UnsignedByte, true, 36, 40, 0);
        GL.BindBuffer(BufferTarget.ArrayBuffer, buf); A(7, 4, VertexAttribPointerType.Float, false, 0, SkinInstance.Size, 1); A(8, 4, VertexAttribPointerType.Float, false, 16, SkinInstance.Size, 1); A(9, 4, VertexAttribPointerType.Float, false, 32, SkinInstance.Size, 1);
        GL.EnableVertexAttribArray(10); GL.VertexAttribIPointer(10, 1, VertexAttribIntegerType.Int, SkinInstance.Size, 48); GL.VertexAttribDivisor(10, 1); GL.BindVertexArray(0);
    }
    public void Add(int first, Vector4 tint, Vector4 a = default, Vector4 b = default) => Items.Add(new() { First = first, Tint = tint, A = a, B = b });
    public unsafe void Upload() { if (Items.Count == 0) return; GL.BindBuffer(BufferTarget.ArrayBuffer, buf); fixed (SkinInstance* p = CollectionsMarshal.AsSpan(Items)) GL.BufferData(BufferTarget.ArrayBuffer, Items.Count * SkinInstance.Size, (nint)p, BufferUsageHint.StreamDraw); }
    public void Draw() { if (Items.Count == 0) return; GL.BindVertexArray(vao); GL.DrawElementsInstanced(PrimitiveType.Triangles, Count, DrawElementsType.UnsignedInt, 0, Items.Count); }
}

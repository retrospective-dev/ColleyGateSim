using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
namespace Bostin;

/// Signed-distance-field font, shared by the HUD and by signs in the world.
public sealed class Font
{
    public struct Glyph { public Vector2 A, B; public float W, H, Adv; }
    public readonly int Texture; public readonly float Em, Pad, Ascent; readonly Dictionary<char, Glyph> g = new();
    /// Added to u on signs in the world, so the shader knows which font's picture to read.
    public float Shift;
    public Font(bool gpu = true, string asset = "font")
    {
        var b = Assets.Bytes(asset + ".bin.gz"); int I(int o) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(o)); float F(int o) => BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(o));
        int w = I(0), h = I(4), n = I(8); Em = I(12); Pad = I(16); Ascent = I(20); int p = 24;
        for (int i = 0; i < n; i++, p += 24) g[(char)I(p)] = new() { A = new(F(p + 4) / w, F(p + 8) / h), B = new((F(p + 4) + F(p + 12)) / w, (F(p + 8) + F(p + 16)) / h), W = F(p + 12), H = F(p + 16), Adv = F(p + 20) };
        if (!gpu) return;
        Texture = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, Texture); GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.R8, w, h, 0, PixelFormat.Red, PixelType.UnsignedByte, b[p..]); GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)All.LinearMipmapLinear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)All.Linear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 3);
    }
    public Glyph this[char c] => g.TryGetValue(c, out var x) ? x : g['?'];
    public float Width(string s, float size) { float w = 0; foreach (char c in s) w += this[c].Adv; return w * size / Em; }
    /// Lay text out on a plane in the world, centred on `c`.
    public void World(MeshBuilder m, string s, Vector3 c, Vector3 right, float size, uint col)
    {
        float k = size / Em; var up = Vector3.UnitY; var o = c - right * Width(s, size) / 2 + up * size * .36f;
        foreach (char ch in s)
        {
            var q = this[ch]; var tl = o - right * Pad * k + up * (Pad + Ascent - Em * .74f) * k; var r = right * q.W * k; var d = -up * q.H * k;
            m.Quad(tl + d, tl + d + r, tl + r, tl, col, Mat.Text, new(q.A.X + Shift, q.B.Y), new(q.B.X + Shift, q.A.Y)); o += right * q.Adv * k;
        }
    }
}

/// Immediate-mode 2D batch: rounded panels, images and text in one shader.
public sealed class Ui
{
    [StructLayout(LayoutKind.Sequential)] struct V { public Vector2 P, UV; public uint C; public float Mode; public Vector2 Size; public float R; }
    readonly List<V> v = new(); readonly Shader sh = new("ui.vert", "ui.frag"); readonly int vao, vbo; readonly Font font, hand = new(true, "comic"); public int HandTexture => hand.Texture; public int MapTexture; public Vector2 Screen; public float Scale = 1;
    public Ui(Font f)
    {
        font = f; vao = GL.GenVertexArray(); vbo = GL.GenBuffer(); GL.BindVertexArray(vao); GL.BindBuffer(BufferTarget.ArrayBuffer, vbo); const int S = 36;
        void A(int l, int n, VertexAttribPointerType t, bool norm, int o) { GL.EnableVertexAttribArray(l); GL.VertexAttribPointer(l, n, t, norm, S, o); }
        A(0, 2, VertexAttribPointerType.Float, false, 0); A(1, 2, VertexAttribPointerType.Float, false, 8); A(2, 4, VertexAttribPointerType.UnsignedByte, true, 16); A(3, 1, VertexAttribPointerType.Float, false, 20); A(4, 2, VertexAttribPointerType.Float, false, 24); A(5, 1, VertexAttribPointerType.Float, false, 32);
    }
    public void Begin(int w, int h) { v.Clear(); Scale = MathF.Max(.6f, h / 900f); Screen = new(w / Scale, h / Scale); }
    /// Turns or slides everything drawn while it is set.
    public Matrix3x2? Turn;
    void Q(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, uint col, float mode, Vector2 size = default, float r = 0)
    { V X(Vector2 p, Vector2 u) => new() { P = Turn is { } t ? Vector2.Transform(p, t) : p, UV = u, C = col, Mode = mode, Size = size, R = r }; v.Add(X(a, ua)); v.Add(X(b, ub)); v.Add(X(c, uc)); v.Add(X(a, ua)); v.Add(X(c, uc)); v.Add(X(d, ud)); }
    public void Rect(float x, float y, float w, float h, uint col, float radius = 0) => Q(new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h), new(0, 0), new(1, 0), new(1, 1), new(0, 1), col, 0, new(w, h), radius);
    public void Line(Vector2 a, Vector2 b, float t, uint col) { var d = M.RightOf(M.Norm(b - a)) * t / 2; Q(a - d, b - d, b + d, a + d, default, new(1, 0), new(1, 1), new(0, 1), col, 0, new(999, 999)); }
    public void Tri(Vector2 a, Vector2 b, Vector2 c, uint col) => Q(a, b, c, c, default, new(1, 0), new(1, 1), new(1, 1), col, 0, new(999, 999));
    /// Map image; uv corners given, radius rounds the panel.
    public void Map(float x, float y, float w, float h, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, float radius, float alpha = 1)
    { // screen-space rounding reuses Size/R with a second UV set packed in colour-free mode 2
        Q(new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h), ua, ub, uc, ud, M.Rgba(1, 1, 1, alpha), 2, new(x + w / 2, y + h / 2), radius); }
    public float Text(string s, float x, float y, float size, uint col, float align = 0) => Write(font, 1, s, x, y, size, col, align);
    float Write(Font font, float mode, string s, float x, float y, float size, uint col, float align)
    {
        float k = size / font.Em; x -= font.Width(s, size) * align;
        foreach (char c in s) { var g = font[c]; float gx = x - font.Pad * k, gy = y - font.Pad * k; Q(new(gx, gy), new(gx + g.W * k, gy), new(gx + g.W * k, gy + g.H * k), new(gx, gy + g.H * k), g.A, new(g.B.X, g.A.Y), g.B, new(g.A.X, g.B.Y), col, mode); x += g.Adv * k; }
        return x;
    }
    public float Width(string s, float size) => font.Width(s, size);
    /// Slanted comic panel with an ink edge and a hard drop shadow.
    public void Brush(float x, float y, float w, float h, uint col) => Q(new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h), new(0, 0), new(1, 0), new(1, 1), new(0, 1), col, 3, new(w, h), 1);
    /// Heavy ring, `turn` of the way round; or the whole disc when filled.
    public void Enso(float cx, float cy, float r, float turn, uint col, bool fill = false) { float e = r * 1.2f; Q(new(cx - e, cy - e), new(cx + e, cy - e), new(cx + e, cy + e), new(cx - e, cy + e), new(-1.2f, -1.2f), new(1.2f, -1.2f), new(1.2f, 1.2f), new(-1.2f, 1.2f), col, 5, new(turn, r), fill ? 1 : 0); }
    /// Comic lettering.
    public float BrushText(string s, float x, float y, float size, uint col, float align = 0) => Write(hand, 4, s, x, y, size, col, align);
    public float BrushWidth(string s, float size) => hand.Width(s, size);
    public unsafe void End()
    {
        if (v.Count == 0) return; GL.Disable(EnableCap.DepthTest); GL.Enable(EnableCap.Blend); GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        sh.Use(); sh.Set("uScreen", Screen); sh.Set("uFont", 0); sh.Set("uMap", 1); sh.Set("uHand", 2); GL.ActiveTexture(TextureUnit.Texture2); GL.BindTexture(TextureTarget.Texture2D, hand.Texture); GL.ActiveTexture(TextureUnit.Texture1); GL.BindTexture(TextureTarget.Texture2D, MapTexture); GL.ActiveTexture(TextureUnit.Texture0); GL.BindTexture(TextureTarget.Texture2D, font.Texture);
        GL.BindVertexArray(vao); GL.BindBuffer(BufferTarget.ArrayBuffer, vbo); fixed (V* p = CollectionsMarshal.AsSpan(v)) GL.BufferData(BufferTarget.ArrayBuffer, v.Count * 36, (nint)p, BufferUsageHint.StreamDraw); GL.DrawArrays(PrimitiveType.Triangles, 0, v.Count); GL.Disable(EnableCap.Blend);
    }
}

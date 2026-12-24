using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using StbImageSharp;
namespace Phyrexian;

public sealed class Picture { public int W, H; public byte[] Rgba = []; }
public sealed class ModelPart { public readonly MeshBuilder Mesh = new(); public Picture? Image; }
/// A model as read from disk: triangles grouped by texture, before any engine styling.
public sealed class ModelData
{
    public readonly List<ModelPart> Parts = new(); public Vector3 Min = new(1e9f), Max = new(-1e9f); public readonly List<string> Notes = new();
    public int Triangles => Parts.Sum(p => p.Mesh.I.Count) / 3; public Vector3 Size => Max - Min;
}

/// Reads glTF 2.0: .glb, or .gltf with its buffers and pictures alongside. Meshes, node transforms, vertex colours, base colours and base textures.
public static class Gltf
{
    const int MaxVertices = 3_000_000;
    public static ModelData Load(string path)
    {
        var file = File.ReadAllBytes(path); byte[]? bin = null; ReadOnlyMemory<byte> text = file;
        if (file.Length >= 12 && BinaryPrimitives.ReadUInt32LittleEndian(file) == 0x46546C67)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4)) != 2) throw new InvalidDataException("Only glTF version 2 files can be read"); int o = 12; text = default;
            while (o + 8 <= file.Length) { int len = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(o)); uint type = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(o + 4)); o += 8; if (len < 0 || o + len > file.Length) throw new InvalidDataException("The file is cut short"); if (type == 0x4E4F534A) text = file.AsMemory(o, len); else if (type == 0x004E4942) bin ??= file[o..(o + len)]; o += len; }
        }
        using var doc = JsonDocument.Parse(text); return new Reader(doc.RootElement, bin, System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!).Read();
    }
    /// Names of the other files a .gltf needs, so an import can copy them too.
    public static List<string> Needs(string path)
    {
        var l = new List<string>(); if (!path.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase)) return l; using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        foreach (string k in new[] { "buffers", "images" }) if (doc.RootElement.TryGetProperty(k, out var a)) foreach (var e in a.EnumerateArray()) if (e.TryGetProperty("uri", out var u) && u.GetString() is { } s && !s.StartsWith("data:")) l.Add(Uri.UnescapeDataString(s)); return l;
    }
    /// A path inside `dir`, or an error: a model file must not be able to reach anything else on the disk.
    public static string Inside(string dir, string rel)
    { string root = System.IO.Path.GetFullPath(dir + System.IO.Path.DirectorySeparatorChar), full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, rel)); return full.StartsWith(root, StringComparison.Ordinal) ? full : throw new InvalidDataException("The model refers to a file outside its own folder: " + rel); }

    sealed class Reader(JsonElement j, byte[]? bin, string dir)
    {
        readonly ModelData m = new(); readonly Dictionary<int, byte[]> buffers = new(); readonly Dictionary<int, Picture?> pics = new(); readonly Dictionary<int, ModelPart> parts = new(); int vertices;
        JsonElement At(string list, int i) => j.TryGetProperty(list, out var a) && i >= 0 && i < a.GetArrayLength() ? a[i] : throw new InvalidDataException($"The file is missing {list} {i}");
        static int Int(JsonElement e, string k, int d) => e.TryGetProperty(k, out var v) ? v.GetInt32() : d;
        static float[] Floats(JsonElement e) => e.EnumerateArray().Select(x => x.GetSingle()).ToArray();
        void Note(string s) { if (!m.Notes.Contains(s)) m.Notes.Add(s); }
        public ModelData Read()
        {
            if (j.TryGetProperty("extensionsRequired", out var ex)) foreach (var e in ex.EnumerateArray()) { string n = e.GetString() ?? ""; if (n is "KHR_draco_mesh_compression" or "EXT_meshopt_compression") throw new InvalidDataException("This model is compressed. Export it again with compression switched off."); if (n is not ("KHR_materials_unlit" or "KHR_texture_transform" or "KHR_mesh_quantization")) Note("Uses " + n + ", which is ignored"); }
            if (j.TryGetProperty("animations", out var an) && an.GetArrayLength() > 0) Note("Animations are not imported yet"); if (j.TryGetProperty("skins", out var sk) && sk.GetArrayLength() > 0) Note("Bones are not imported yet: shown in its rest pose");
            if (j.TryGetProperty("scenes", out var sc) && sc.GetArrayLength() > 0) { var s = At("scenes", Int(j, "scene", 0)); if (s.TryGetProperty("nodes", out var ns)) foreach (var n in ns.EnumerateArray()) Node(n.GetInt32(), Matrix4x4.Identity, 0); }
            else if (j.TryGetProperty("meshes", out var ms)) for (int i = 0; i < ms.GetArrayLength(); i++) Mesh(i, Matrix4x4.Identity);
            m.Parts.AddRange(parts.Values.Where(p => p.Mesh.I.Count > 0)); if (m.Parts.Count == 0) throw new InvalidDataException("There are no triangles in this model"); return m;
        }
        void Node(int i, Matrix4x4 parent, int depth)
        {
            if (depth > 64) throw new InvalidDataException("The model's parts are nested in a loop"); var n = At("nodes", i); var t = Matrix4x4.Identity;
            if (n.TryGetProperty("matrix", out var mx)) { var f = Floats(mx); if (f.Length == 16) t = new(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11], f[12], f[13], f[14], f[15]); }
            else
            {
                if (n.TryGetProperty("scale", out var s)) { var f = Floats(s); t *= Matrix4x4.CreateScale(f[0], f[1], f[2]); } if (n.TryGetProperty("rotation", out var r)) { var f = Floats(r); t *= Matrix4x4.CreateFromQuaternion(new(f[0], f[1], f[2], f[3])); }
                if (n.TryGetProperty("translation", out var p)) { var f = Floats(p); t *= Matrix4x4.CreateTranslation(f[0], f[1], f[2]); }
            }
            t *= parent; if (n.TryGetProperty("mesh", out var me)) Mesh(me.GetInt32(), t); if (n.TryGetProperty("children", out var ch)) foreach (var c in ch.EnumerateArray()) Node(c.GetInt32(), t, depth + 1);
        }
        void Mesh(int i, Matrix4x4 t)
        {
            Matrix4x4.Invert(t, out var inv); var nt = Matrix4x4.Transpose(inv); bool flip = t.GetDeterminant() < 0;
            foreach (var p in At("meshes", i).GetProperty("primitives").EnumerateArray())
            {
                if (Int(p, "mode", 4) != 4) { Note("Lines, points and strips are skipped"); continue; } var at = p.GetProperty("attributes"); if (!at.TryGetProperty("POSITION", out var pa)) continue;
                var pos = Read(pa.GetInt32(), out int pc); int nv = pos.Length / pc; if ((vertices += nv) > MaxVertices) throw new InvalidDataException("The model is too detailed: over 3 million points");
                float[]? nor = at.TryGetProperty("NORMAL", out var na) ? Read(na.GetInt32(), out _) : null, uv = at.TryGetProperty("TEXCOORD_0", out var ta) ? Read(ta.GetInt32(), out _) : null; int cc = 4; float[]? col = at.TryGetProperty("COLOR_0", out var ca) ? Read(ca.GetInt32(), out cc) : null;
                var tint = Vector4.One; int tex = -1; if (p.TryGetProperty("material", out var mi)) { var mt = At("materials", mi.GetInt32()); if (mt.TryGetProperty("pbrMetallicRoughness", out var pbr)) { if (pbr.TryGetProperty("baseColorFactor", out var bf)) { var f = Floats(bf); tint = new(f[0], f[1], f[2], f[3]); } if (pbr.TryGetProperty("baseColorTexture", out var bt)) tex = Int(At("textures", bt.GetProperty("index").GetInt32()), "source", -1); } }
                var pic = tex >= 0 ? Image(tex) : null; if (pic == null) tex = -1; if (!parts.TryGetValue(tex, out var part)) parts[tex] = part = new() { Image = pic }; var b = part.Mesh;
                int[] idx = p.TryGetProperty("indices", out var ia) ? Read(ia.GetInt32(), out _, true).Select(x => (int)x).ToArray() : Enumerable.Range(0, nv).ToArray(); foreach (int q in idx) if (q < 0 || q >= nv) throw new InvalidDataException("The model's triangle list is damaged");
                Vertex V(int q) { var w = Vector3.Transform(new(pos[q * pc], pos[q * pc + 1], pos[q * pc + 2]), t); if (!float.IsFinite(w.X + w.Y + w.Z)) throw new InvalidDataException("The model contains invalid positions"); m.Min = Vector3.Min(m.Min, w); m.Max = Vector3.Max(m.Max, w); var n = nor != null ? Vector3.TransformNormal(new(nor[q * 3], nor[q * 3 + 1], nor[q * 3 + 2]), nt) : Vector3.UnitY; n = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitY; var c = tint; if (col != null) c *= new Vector4(col[q * cc], col[q * cc + 1], col[q * cc + 2], 1); static float S(float x) => MathF.Pow(M.Clamp(x, 0, 1), 1 / 2.2f); return new(w, n, uv != null ? new(uv[q * 2], uv[q * 2 + 1]) : default, M.Rgba(S(c.X), S(c.Y), S(c.Z)), Mat.Plain); }
                if (nor != null) { uint k = (uint)b.V.Count; for (int q = 0; q < nv; q++) b.V.Add(V(q)); for (int q = 0; q + 2 < idx.Length; q += 3) { b.I.Add(k + (uint)idx[q]); b.I.Add(k + (uint)idx[flip ? q + 2 : q + 1]); b.I.Add(k + (uint)idx[flip ? q + 1 : q + 2]); } }
                else for (int q = 0; q + 2 < idx.Length; q += 3) { var v0 = V(idx[q]); var v1 = V(idx[flip ? q + 2 : q + 1]); var v2 = V(idx[flip ? q + 1 : q + 2]); var n = Vector3.Cross(v1.P - v0.P, v2.P - v0.P); if (n.LengthSquared() < 1e-16f) continue; v0.N = v1.N = v2.N = Vector3.Normalize(n); uint k = (uint)b.V.Count; b.V.Add(v0); b.V.Add(v1); b.V.Add(v2); b.I.Add(k); b.I.Add(k + 1); b.I.Add(k + 2); }
            }
        }
        byte[] Buffer(int i)
        {
            if (buffers.TryGetValue(i, out var b)) return b; var e = At("buffers", i);
            if (!e.TryGetProperty("uri", out var u)) b = bin ?? throw new InvalidDataException("The model's data block is missing"); else b = Uri_(u.GetString()!); return buffers[i] = b;
        }
        byte[] Uri_(string u) { if (!u.StartsWith("data:")) return File.ReadAllBytes(Inside(dir, Uri.UnescapeDataString(u))); int c = u.IndexOf(','); return Convert.FromBase64String(u[(c + 1)..]); }
        ReadOnlySpan<byte> View(int i, out int stride) { var v = At("bufferViews", i); stride = Int(v, "byteStride", 0); return Buffer(v.GetProperty("buffer").GetInt32()).AsSpan(Int(v, "byteOffset", 0), v.GetProperty("byteLength").GetInt32()); }
        float[] Read(int i, out int comps, bool raw = false)
        {
            var a = At("accessors", i); int n = a.GetProperty("count").GetInt32(), ty = a.GetProperty("componentType").GetInt32(); comps = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => throw new InvalidDataException("Unsupported data layout") };
            if (n < 0 || n > MaxVertices * 4) throw new InvalidDataException("The model is too detailed"); var o = new float[n * comps]; if (a.TryGetProperty("sparse", out _)) Note("Shape keys stored as sparse data are ignored"); if (!a.TryGetProperty("bufferView", out var bv)) return o;
            var s = View(bv.GetInt32(), out int st); int off = Int(a, "byteOffset", 0), sz = ty is 5120 or 5121 ? 1 : ty is 5122 or 5123 ? 2 : 4; if (st == 0) st = sz * comps; bool nm = !raw && a.TryGetProperty("normalized", out var nn) && nn.GetBoolean();
            for (int k = 0; k < n; k++) for (int c = 0; c < comps; c++) { var q = s.Slice(off + k * st + c * sz, sz); o[k * comps + c] = ty switch { 5126 => BinaryPrimitives.ReadSingleLittleEndian(q), 5125 => BinaryPrimitives.ReadUInt32LittleEndian(q), 5123 => BinaryPrimitives.ReadUInt16LittleEndian(q) * (nm ? 1 / 65535f : 1), 5122 => BinaryPrimitives.ReadInt16LittleEndian(q) * (nm ? 1 / 32767f : 1), 5121 => q[0] * (nm ? 1 / 255f : 1), 5120 => (sbyte)q[0] * (nm ? 1 / 127f : 1), _ => throw new InvalidDataException("Unsupported number type") }; } return o;
        }
        Picture? Image(int i)
        {
            if (pics.TryGetValue(i, out var p)) return p;
            try { var e = At("images", i); var b = e.TryGetProperty("bufferView", out var bv) ? View(bv.GetInt32(), out _).ToArray() : Uri_(e.GetProperty("uri").GetString()!); var r = ImageResult.FromMemory(b, ColorComponents.RedGreenBlueAlpha); p = new() { W = r.Width, H = r.Height, Rgba = r.Data }; }
            catch (InvalidDataException) { throw; } catch (Exception) { Note("A picture could not be read (PNG and JPEG work): plain colour used instead"); } return pics[i] = p;
        }
    }
}

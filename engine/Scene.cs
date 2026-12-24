using System.Numerics;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
namespace Phyrexian;

/// What a game shows the editor: the ground to build on and how to draw it.
public interface IStage
{
    float Height(float x, float z); Vector3 Home { get; }
    void DrawScene(Frustum f, Vector3 eye, Shader s, Shader inst, float detail); void DrawShadow(int cascade, Frustum f, Vector3 eye, Shader s, Shader inst);
}
public enum Collide { None, Box, Round }
/// An imported model and how the engine should treat it.
public sealed class ModelDef
{
    public string Name { get; set; } = ""; public string File { get; set; } = ""; public float Scale { get; set; } = 1; public string Style { get; set; } = "Plain"; public float[] Tint { get; set; } = [1, 1, 1]; public Collide Collision { get; set; } = Collide.Box;
    /// Stand the model on the ground at its centre, wherever its origin was.
    public bool Centre { get; set; } = true;
}
/// One thing in the world: a placed model, or a place where players appear. Lift is height above the ground, so scenery follows the terrain.
public sealed class Entity
{
    public int Id { get; set; } public string Kind { get; set; } = "model"; public string Model { get; set; } = ""; public float X { get; set; } public float Z { get; set; } public float Lift { get; set; }
    public float Yaw { get; set; } public float Pitch { get; set; } public float Roll { get; set; } public float Scale { get; set; } = 1;
    public Matrix4x4 Matrix(float ground) { const float D = M.Pi / 180; return Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateRotationZ(Roll * D) * Matrix4x4.CreateRotationX(Pitch * D) * Matrix4x4.CreateRotationY(-Yaw * D) * Matrix4x4.CreateTranslation(X, ground + Lift, Z); }
}
public sealed class Scene
{
    public string Engine { get; set; } = "Phyrexian"; public int Version { get; set; } = 1; public List<ModelDef> Models { get; set; } = new(); public List<Entity> Entities { get; set; } = new();
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    public string ToJson() => JsonSerializer.Serialize(this, Opt);
    public static Scene FromJson(string s) { var c = JsonSerializer.Deserialize<Scene>(s, Opt) ?? new(); if (c.Version > 1) throw new InvalidDataException("This world was saved by a newer version of the engine"); return c; }
    public ModelDef? Def(string n) => Models.Find(m => m.Name == n); public int NextId() => Entities.Count == 0 ? 1 : Entities.Max(e => e.Id) + 1;
}

/// The content folder: world.json plus the imported models.
public sealed class Project(string root)
{
    public readonly string Root = root; public string WorldFile => System.IO.Path.Combine(Root, "world.json"); public string ModelDir => System.IO.Path.Combine(Root, "models"); public Scene Scene = new();
    /// Looks beside the program, then upwards from the current folder.
    public static Project Open(string? dir = null)
    {
        dir ??= Candidates().FirstOrDefault(d => File.Exists(System.IO.Path.Combine(d, "world.json"))) ?? System.IO.Path.Combine(AppContext.BaseDirectory, "content"); var p = new Project(dir); p.Load(); return p;
        static IEnumerable<string> Candidates() { yield return System.IO.Path.Combine(AppContext.BaseDirectory, "content"); for (var d = new DirectoryInfo(Environment.CurrentDirectory); d != null; d = d.Parent) yield return System.IO.Path.Combine(d.FullName, "content"); }
    }
    public void Load() => Scene = File.Exists(WorldFile) ? Scene.FromJson(File.ReadAllText(WorldFile)) : new();
    /// Written to a temporary file first, so a crash part-way cannot lose the old one.
    public void Save() { Directory.CreateDirectory(ModelDir); string t = WorldFile + ".tmp"; File.WriteAllText(t, Scene.ToJson()); File.Move(t, WorldFile, true); }
    /// Differs whenever two copies of the world would look or collide differently.
    public string Fingerprint()
    {
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256); h.AppendData(System.Text.Encoding.UTF8.GetBytes(Scene.ToJson().ReplaceLineEndings("\n"))); foreach (var d in Scene.Models) try { h.AppendData(File.ReadAllBytes(PathOf(d))); } catch (Exception e) when (e is IOException or InvalidDataException) { h.AppendData([0]); }
        return Convert.ToHexString(h.GetHashAndReset())[..16];
    }
    public string PathOf(ModelDef d) => Gltf.Inside(ModelDir, d.File);
    /// Checks that a model can be read, copies it into the project and adds it to the scene.
    public ModelDef Import(string file, out ModelData data)
    {
        string ext = System.IO.Path.GetExtension(file).ToLowerInvariant(); if (ext is not (".glb" or ".gltf")) throw new InvalidDataException($"{(ext == "" ? "That file" : ext)} can't be imported. Export it as glTF (.glb); Blender does this from File > Export.");
        data = Gltf.Load(file); string stem = System.IO.Path.GetFileNameWithoutExtension(file), name = stem; for (int i = 2; Scene.Def(name) != null || Directory.Exists(System.IO.Path.Combine(ModelDir, name)); i++) name = $"{stem} {i}";
        string to = System.IO.Path.Combine(ModelDir, name); Directory.CreateDirectory(to); string leaf = System.IO.Path.GetFileName(file); File.Copy(file, System.IO.Path.Combine(to, leaf), true);
        foreach (string n in Gltf.Needs(file)) { string dst = Gltf.Inside(to, n); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dst)!); File.Copy(Gltf.Inside(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file))!, n), dst, true); }
        var d = new ModelDef { Name = name, File = name + "/" + leaf }; Scene.Models.Add(d); return d;
    }
}

/// An imported model on the graphics card, in the engine's painted style.
public sealed class ModelAsset : IDisposable
{
    public static readonly string[] Styles = ["Plain", "Paint", "Brick", "Roof", "Render", "Cladding", "Door", "Grass", "Solid"];
    public readonly List<(InstancedMesh mesh, int tex)> Parts = new(); public readonly Vector3 Min, Max; public readonly ModelData Data;
    public ModelAsset(ModelData d, ModelDef def, bool gpu = true)
    {
        Data = d; var off = def.Centre ? new Vector3(-(d.Min.X + d.Max.X) / 2, -d.Min.Y, -(d.Min.Z + d.Max.Z) / 2) : Vector3.Zero; Min = (d.Min + off) * def.Scale; Max = (d.Max + off) * def.Scale; if (!gpu) return; var mat = Enum.TryParse<Mat>(def.Style, out var q) && Styles.Contains(def.Style) ? q : Mat.Plain;
        foreach (var p in d.Parts)
        {
            var b = new MeshBuilder(); b.I.AddRange(p.Mesh.I); bool own = mat is Mat.Brick or Mat.Roof or Mat.Render or Mat.Cladding or Mat.Door; float t0 = def.Tint[0], t1 = def.Tint[1], t2 = def.Tint[2];
            foreach (var v in p.Mesh.V) { var c = v; c.P = (v.P + off) * def.Scale; if (own && mat != Mat.Door) c.UV = MathF.Abs(v.N.X) > MathF.Abs(v.N.Z) ? new(c.P.Z, c.P.Y) : new(c.P.X, c.P.Y); if (own && mat != Mat.Door && MathF.Abs(v.N.Y) > .7f) c.UV = new(c.P.X, c.P.Z); c.M = (float)mat; uint k = v.C; c.C = M.Rgba((k & 255) / 255f * t0, (k >> 8 & 255) / 255f * t1, (k >> 16 & 255) / 255f * t2); b.V.Add(c); }
            int tex = 0; if (p.Image is { } im) { tex = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, tex); GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Srgb8Alpha8, im.W, im.H, 0, PixelFormat.Rgba, PixelType.UnsignedByte, im.Rgba); GL.GenerateMipmap(GenerateMipmapTarget.Texture2D); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)All.LinearMipmapLinear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)All.Linear); }
            Parts.Add((new InstancedMesh(b), tex));
        }
    }
    public void Dispose() { foreach (var (m, t) in Parts) { m.Dispose(); if (t != 0) GL.DeleteTexture(t); } Parts.Clear(); }
}

/// Draws a scene's entities. Models that fail to load are listed in Errors and skipped.
public sealed class SceneView(Project project, Func<float, float, float> height)
{
    readonly Dictionary<string, (string key, ModelAsset? asset)> assets = new(); readonly Dictionary<string, ModelData> data = new(); public readonly Dictionary<string, string> Errors = new();
    public ModelAsset? Asset(string name)
    {
        var d = project.Scene.Def(name); if (d == null) return null; string key = $"{d.File}|{d.Scale}|{d.Style}|{string.Join(',', d.Tint)}|{d.Centre}"; if (assets.TryGetValue(name, out var a) && a.key == key) return a.asset; a.asset?.Dispose(); ModelAsset? n = null;
        try { if (!data.TryGetValue(d.File, out var md)) data[d.File] = md = Gltf.Load(project.PathOf(d)); n = new(md, d); Errors.Remove(name); } catch (Exception e) { Errors[name] = e.Message; } assets[name] = (key, n); return n;
    }
    public void Reset() { foreach (var (_, a) in assets.Values) a?.Dispose(); assets.Clear(); data.Clear(); Errors.Clear(); }
    public void Prepare(Vector3 eye, IEnumerable<Entity>? extra = null, float far = 700)
    {
        foreach (var d in project.Scene.Models) if (Asset(d.Name) is { } a) foreach (var (m, _) in a.Parts) m.Items.Clear();
        foreach (var e in project.Scene.Entities.Concat(extra ?? [])) if (e.Kind == "model" && Vector2.DistanceSquared(new(e.X, e.Z), new(eye.X, eye.Z)) < far * far && Asset(e.Model) is { } a) foreach (var (m, _) in a.Parts) m.Add(e.Matrix(height(e.X, e.Z)), new(1, 1, 1, 0));
        foreach (var (_, a) in assets.Values) if (a != null) foreach (var (m, _) in a.Parts) m.Upload();
    }
    public void Draw(Shader inst)
    {
        inst.Use(); foreach (var (_, a) in assets.Values) if (a != null) foreach (var (m, t) in a.Parts) { if (m.Items.Count == 0) continue; inst.Set("uTexOn", t != 0 ? 1 : 0); if (t != 0) { GL.ActiveTexture(TextureUnit.Texture4); GL.BindTexture(TextureTarget.Texture2D, t); GL.ActiveTexture(TextureUnit.Texture0); } m.Draw(); } inst.Set("uTexOn", 0);
    }
    /// Collision outline of an entity: four corners on the ground and the height of its top above ground.
    public static (Vector2[] corners, float top)? Footprint(Entity e, Vector3 min, Vector3 max, float ground)
    {
        var m = e.Matrix(ground); float lo = 1e9f, hi = -1e9f; var pts = new Vector3[8]; for (int i = 0; i < 8; i++) { pts[i] = Vector3.Transform(new((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z), m); lo = MathF.Min(lo, pts[i].Y); hi = MathF.Max(hi, pts[i].Y); }
        if (lo - ground > 2.1f || hi - ground < .15f) return null; Vector2 F(int i) => new(pts[i].X, pts[i].Z); // high enough to walk under, or flat enough to walk over
        if (MathF.Abs(e.Pitch) + MathF.Abs(e.Roll) > 1) { var a = new Vector2(pts.Min(p => p.X), pts.Min(p => p.Z)); var b = new Vector2(pts.Max(p => p.X), pts.Max(p => p.Z)); return ([a, new(b.X, a.Y), b, new(a.X, b.Y)], hi - ground); } return ([F(0), F(1), F(5), F(4)], hi - ground);
    }
}

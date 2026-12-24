using System.Globalization;
using System.Numerics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using Phyrexian;
namespace Phyrexian.Editing;

/// One frame of input, so the editor can be driven by a window or by a test.
public sealed class Input
{
    public Vector2 Mouse, Delta; public float Wheel; public bool Left, Right, Ctrl, Shift; public string Text = "";
    public readonly HashSet<Keys> Pressed = new(), Held = new(); public readonly List<string> Dropped = new();
    public bool Hit(Keys k) => Pressed.Contains(k);
}

/// The editor itself: imports models, places them in a world and saves. Knows nothing about any particular game.
public sealed class Editor
{
    const float LeftW = 270, RightW = 270, TopH = 46, BottomH = 34;
    static readonly uint Paper = M.Hex(0xfbf3df, .96f), Dark = M.Hex(0x2b2320), Soft = M.Hex(0x7c6c5c), Field = M.Hex(0xe9dbb9), Hot = M.Hex(0xdcc48c), Red = M.Hex(0xb3261e), White = M.Hex(0xffffff);

    readonly IStage stage; readonly Renderer rend; readonly Ui ui; readonly SceneView view; public readonly Project Project; public readonly Sky Sky = new() { Hour = 14 };
    public Vector3 Eye; public float Yaw, Pitch = -.45f, Speed = 12; float time;
    public int Selected = -1; public string? Placing; public string? Library; bool placingSpawn; float placeYaw; bool snap;
    public string Message = "Drop a .glb file on this window to import it"; bool bad; float messageT = 30;
    public bool Dirty { get; private set; } public bool Quit { get; private set; } bool asking;
    readonly List<string> undo = new(), redo = new(); string? editing; string editText = ""; string? dragging; float dragFrom, dragValue; bool wasLeft, movingEntity; Vector3 grab; int scroll;
    Input io = new(); bool click; string? hotNow; readonly List<Vector4> panels = new();
    /// Set by the host: opens a file picker, and starts the game at a position.
    public Func<string?>? PickFile; public Action<Vector3>? Play;

    public Editor(IStage stage, Renderer rend, Ui ui, Project project)
    {
        this.stage = stage; this.rend = rend; this.ui = ui; Project = project; view = new(project, stage.Height); Sky.Update(); var h = stage.Home; Eye = h + new Vector3(0, 13, 7); Pitch = -.95f; stamps = Stamps();
    }
    Scene Scene => Project.Scene; public Entity? Current => Scene.Entities.Find(e => e.Id == Selected);
    void Say(string s, bool error = false) { Message = s; bad = error; messageT = error ? 20 : 8; }

    // ---- changes
    /// Call before changing the scene.
    void Mark() { undo.Add(Scene.ToJson()); if (undo.Count > 200) undo.RemoveAt(0); redo.Clear(); Dirty = true; }
    void Step(List<string> from, List<string> to) { if (from.Count == 0) return; to.Add(Scene.ToJson()); Project.Scene = Scene.FromJson(from[^1]); from.RemoveAt(from.Count - 1); Dirty = true; editing = null; dragging = null; movingEntity = false; if (Placing != null && Scene.Def(Placing) == null) Placing = null; if (Library != null && Scene.Def(Library) == null) Library = null; }
    public void Undo() => Step(undo, redo);
    public void Redo() => Step(redo, undo);
    public bool Save() { try { Project.Save(); Dirty = false; Say("Saved. A running game picks this up by itself."); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say("Could not save: " + e.Message, true); return false; } }
    public void Import(string file)
    {
        string before = Scene.ToJson();
        try
        {
            var d = Project.Import(file, out var m); undo.Add(before); redo.Clear(); Dirty = true; Library = d.Name; Placing = d.Name; placingSpawn = false; Selected = -1; float big = MathF.Max(m.Size.X, MathF.Max(m.Size.Y, m.Size.Z));
            string size = big > 60 ? $" It is {big:0} m across: set Scale to 0.01 if it was made in centimetres." : big < .05f ? " It is tiny: raise its Scale." : ""; Say($"Imported {d.Name}, {m.Triangles:n0} triangles. Click the ground to place it.{size} {string.Join(". ", m.Notes)}");
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Say($"{System.IO.Path.GetFileName(file)}: {e.Message}", true); }
    }
    public void Delete() { if (Current is not { } e) return; Mark(); Scene.Entities.Remove(e); Selected = -1; }
    public void Duplicate() { if (Current is not { } e) return; Mark(); var c = Scene.FromJson(new Scene { Entities = { e } }.ToJson()).Entities[0]; c.Id = Scene.NextId(); c.X += 1.5f; Scene.Entities.Add(c); Selected = c.Id; }
    void RemoveModel(ModelDef d) { Mark(); int n = Scene.Entities.RemoveAll(e => e.Kind == "model" && e.Model == d.Name); Scene.Models.Remove(d); if (Placing == d.Name) Placing = null; Library = null; Selected = -1; Say($"Removed {d.Name} and {n} placed. Its file is still in the models folder."); }
    void PlaceAt(Vector3 p)
    {
        Mark(); var e = new Entity { Id = Scene.NextId(), Kind = placingSpawn ? "spawn" : "model", Model = placingSpawn ? "" : Placing!, X = Snap(p.X), Z = Snap(p.Z), Yaw = placeYaw }; Scene.Entities.Add(e); Selected = e.Id; if (!io.Shift) { Placing = null; placingSpawn = false; }
    }
    float Snap(float v) => snap ? MathF.Round(v * 2) / 2 : MathF.Round(v, 3);

    // ---- picking
    Vector3 Ray(Vector2 m)
    {
        var f = Forward; var r = Vector3.Normalize(Vector3.Cross(f, Vector3.UnitY)); var u = Vector3.Cross(r, f); float t = MathF.Tan(.5f), a = ui.Screen.X / ui.Screen.Y;
        return Vector3.Normalize(f + r * ((m.X / ui.Screen.X * 2 - 1) * t * a) + u * ((1 - m.Y / ui.Screen.Y * 2) * t));
    }
    public Vector3 Forward { get { var d = M.Fwd(Yaw); return new(d.X * MathF.Cos(Pitch), MathF.Sin(Pitch), d.Y * MathF.Cos(Pitch)); } }
    public Vector3? GroundHit(Vector2 m)
    {
        var d = Ray(m); float t = 0, last = 0; for (int i = 0; i < 900 && t < 900; i++) { var p = Eye + d * t; if (p.Y < stage.Height(p.X, p.Z)) { float a = last, b = t; for (int k = 0; k < 16; k++) { float c = (a + b) / 2; var q = Eye + d * c; if (q.Y < stage.Height(q.X, q.Z)) b = c; else a = c; } return Eye + d * a; } last = t; t += .25f + t * .012f; }
        return null;
    }
    (Vector3 min, Vector3 max) Bounds(Entity e) => e.Kind == "spawn" ? (new(-.35f, 0, -.35f), new(.35f, 1.8f, .35f)) : view.Asset(e.Model) is { } a ? (a.Min, a.Max) : (new(-.5f, 0, -.5f), new(.5f, 1, .5f));
    int Pick(Vector2 m)
    {
        var d = Ray(m); float best = GroundHit(m) is { } g ? Vector3.Distance(g, Eye) + 1.5f : 900; int id = -1;
        foreach (var e in Scene.Entities)
        {
            if (!Matrix4x4.Invert(e.Matrix(stage.Height(e.X, e.Z)), out var inv)) continue; var o = Vector3.Transform(Eye, inv); var q = Vector3.TransformNormal(d, inv); var (lo, hi) = Bounds(e); float t0 = 0, t1 = best;
            for (int k = 0; k < 3; k++) { float pad = .03f, a = (lo[k] - pad - o[k]) / q[k], b = (hi[k] + pad - o[k]) / q[k]; if (float.IsNaN(a) || float.IsNaN(b)) continue; t0 = MathF.Max(t0, MathF.Min(a, b)); t1 = MathF.Min(t1, MathF.Max(a, b)); }
            if (t0 < t1 && t0 < best) { best = t0; id = e.Id; }
        }
        return id;
    }
    public Vector2? Project2D(Vector3 p) { var c = Vector4.Transform(new Vector4(p, 1), rend.ViewProj); return c.W < .1f ? null : new((c.X / c.W * .5f + .5f) * ui.Screen.X, (.5f - c.Y / c.W * .5f) * ui.Screen.Y); }
    void Outline(Entity e, uint col)
    {
        var (lo, hi) = Bounds(e); var m = e.Matrix(stage.Height(e.X, e.Z)); var p = new Vector2?[8]; for (int i = 0; i < 8; i++) p[i] = Project2D(Vector3.Transform(new((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z), m));
        for (int i = 0; i < 8; i++) for (int b = 1; b < 8; b <<= 1) if ((i & b) == 0 && p[i] is { } x && p[i | b] is { } y) ui.Line(x, y, 2.5f, col);
        if (Project2D(Vector3.Transform(new(0, .1f, 0), m)) is { } s && Project2D(Vector3.Transform(new(0, .1f, lo.Z - .6f), m)) is { } f) ui.Line(s, f, 3, Red); // which way it faces
    }

    // ---- widgets
    bool Over(float x, float y, float w, float h) => io.Mouse.X >= x && io.Mouse.X < x + w && io.Mouse.Y >= y && io.Mouse.Y < y + h && (!asking || modal);
    bool modal;
    void Panel(float x, float y, float w, float h) { ui.Rect(x - 2, y - 2, w + 4, h + 4, Dark, 9); ui.Rect(x, y, w, h, Paper, 8); panels.Add(new(x, y, w, h)); }
    bool Button(string s, float x, float y, float w, bool on = false, float h = 26)
    { bool o = Over(x, y, w, h); ui.Rect(x, y, w, h, on ? Dark : o ? Hot : Field, 6); float sz = 15, tw = ui.Width(s, sz); if (tw > w - 8) sz *= (w - 8) / tw; ui.Text(s, x + w / 2, y + (h - sz) / 2 - 1, sz, on ? White : Dark, .5f); return o && click; }
    /// Drag sideways to change, or click to type.
    void Number(string id, string label, float x, float y, float w, float value, Action<float> set, float step, float min = -1e6f, float max = 1e6f)
    {
        ui.Text(label, x, y + 4, 15, Soft); float bx = x + 92, bw = w - 92; bool o = Over(bx, y, bw, 24), ed = editing == id; ui.Rect(bx, y, bw, 24, ed ? White : o || dragging == id ? Hot : Field, 5); string s = ed ? editText : value.ToString("0.###", CultureInfo.InvariantCulture); float e = ui.Text(s, bx + 8, y + 4, 15, Dark); if (ed) ui.Rect(e + 1, y + 4, 2, 16, Red);
        if (o && click) { dragging = id; dragFrom = io.Mouse.X; dragValue = value; }
        if (dragging == id && !ed) { float dx = io.Mouse.X - dragFrom; if (!io.Left) { dragging = null; if (MathF.Abs(dx) < 3 && !dragMarked) { editing = hotNow = id; editText = ""; } dragMarked = false; } else if (MathF.Abs(dx) >= 3 || dragMarked) { if (!dragMarked) { Mark(); dragMarked = true; } set(M.Clamp(MathF.Round((dragValue + dx * step) / step) * step, min, max)); } }
        if (ed) { hotNow = id; if (io.Hit(Keys.Enter) || io.Hit(Keys.KeyPadEnter) || click && !o) { if (float.TryParse(editText, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v)) { Mark(); set(M.Clamp(v, min, max)); } else if (editText != "") Say("That isn't a number", true); editing = null; } }
    }
    bool dragMarked;

    // ---- frame
    public void Update(Input input, float dt)
    {
        io = input; time += dt; messageT -= dt; click = io.Left && !wasLeft; foreach (string f in io.Dropped) Import(f);
        if (editing != null)
        { foreach (char c in io.Text) if (editText.Length < 14 && (char.IsAsciiDigit(c) || c is '.' or '-')) editText += c; if (io.Hit(Keys.Backspace) && editText.Length > 0) editText = editText[..^1]; if (io.Hit(Keys.Escape)) editing = null; }
        else if (!asking)
        {
            if (io.Ctrl) { if (io.Hit(Keys.S)) Save(); if (io.Hit(Keys.Z)) { if (io.Shift) Redo(); else Undo(); } if (io.Hit(Keys.Y)) Redo(); if (io.Hit(Keys.D)) Duplicate(); if (io.Hit(Keys.O)) Browse(); }
            else if (io.Right)
            {
                Yaw = M.Wrap(Yaw + io.Delta.X * .0035f); Pitch = M.Clamp(Pitch - io.Delta.Y * .0035f, -1.5f, 1.5f); float A(Keys p, Keys n) => (io.Held.Contains(p) ? 1 : 0) - (io.Held.Contains(n) ? 1 : 0); var r = M.RightOf(M.Fwd(Yaw));
                Eye += (Forward * A(Keys.W, Keys.S) + new Vector3(r.X, 0, r.Y) * A(Keys.D, Keys.A) + Vector3.UnitY * A(Keys.E, Keys.Q)) * Speed * (io.Shift ? 4 : 1) * dt; if (io.Wheel != 0) { Speed = M.Clamp(Speed * MathF.Pow(1.2f, io.Wheel), 1, 120); Say($"Flying speed {Speed:0} m/s"); }
            }
            else
            {
                if (io.Hit(Keys.Delete)) Delete(); if (io.Hit(Keys.F)) Focus(); if (io.Hit(Keys.Escape)) { if (Placing != null || placingSpawn) { Placing = null; placingSpawn = false; } else Selected = -1; }
                float turn = (io.Hit(Keys.E) ? 15 : 0) - (io.Hit(Keys.Q) ? 15 : 0); if (turn != 0) { if (Placing != null || placingSpawn) placeYaw = Deg(placeYaw + turn); else if (Current is { } e) { Mark(); e.Yaw = Deg(e.Yaw + turn); } }
                if (io.Wheel != 0 && !panels.Any(p => Over(p.X, p.Y, p.Z, p.W))) Eye += Ray(io.Mouse) * io.Wheel * MathF.Max(1, Speed * .25f);
            }
        }
        Eye.Y = MathF.Max(Eye.Y, stage.Height(Eye.X, Eye.Z) + .4f);
        bool free = !asking && !io.Right && !panels.Any(p => Over(p.X, p.Y, p.Z, p.W)); ghost = null;
        if ((Placing != null || placingSpawn) && free && GroundHit(io.Mouse) is { } g) { ghost = new() { Kind = placingSpawn ? "spawn" : "model", Model = Placing ?? "", X = Snap(g.X), Z = Snap(g.Z), Yaw = placeYaw }; if (click) { PlaceAt(g); ghost = null; click = false; wasLeft = true; return; } }
        else if (free && click && editing == null) { Selected = Pick(io.Mouse); if (Current is { } e && GroundHit(io.Mouse) is { } p) { Library = e.Kind == "model" ? e.Model : Library; movingEntity = true; moved = false; downAt = io.Mouse; grab = new(e.X - p.X, 0, e.Z - p.Z); } }
        if (movingEntity) { if (!io.Left || Current is not { } e) movingEntity = false; else if ((moved || Vector2.Distance(io.Mouse, downAt) > 5) && GroundHit(io.Mouse) is { } p) { if (!moved) { Mark(); moved = true; } e.X = Snap(p.X + grab.X); e.Z = Snap(p.Z + grab.Z); } }
        wasLeft = io.Left; if ((stampT -= dt) < 0) { stampT = 1; var s = Stamps(); if (s != stamps) { stamps = s; view.Reset(); } }
    }
    Entity? ghost; bool moved; Vector2 downAt; string stamps; float stampT;
    static float Deg(float a) { a %= 360; return a < 0 ? a + 360 : a; }
    /// Notices when a model file is exported again over the old one.
    string Stamps() => string.Join('|', Scene.Models.Select(d => { try { return File.GetLastWriteTimeUtc(Project.PathOf(d)).Ticks.ToString(); } catch (Exception) { return "-"; } }));
    void Focus() { if (Current is not { } e) return; var (lo, hi) = Bounds(e); float r = MathF.Max(3, Vector3.Distance(lo, hi) * e.Scale * 1.3f); Eye = new Vector3(e.X, stage.Height(e.X, e.Z) + e.Lift + hi.Y * e.Scale / 2, e.Z) - Forward * r; }
    void Browse() { if (PickFile == null) { Say("Drop a .glb or .gltf file on this window to import it"); return; } if (PickFile() is { } f) Import(f); }
    /// Closing the window asks first if there is unsaved work.
    public void AskQuit() { if (Dirty) asking = true; else Quit = true; }

    public void Draw(int w, int h, int target)
    {
        rend.Resize(w, h); rend.Time = time; Sky.Update(); rend.SetCamera(Eye, Matrix4x4.CreateLookAt(Eye, Eye + Forward, Vector3.UnitY), 1); rend.Lights.Clear(); view.Prepare(Eye, ghost is { Kind: "model" } ? [ghost] : null);
        rend.Shadows(Sky, (i, f, s, si) => { stage.DrawShadow(i, f, Eye, s, si); view.Draw(si); }); rend.Scene(Sky, (f, s, si) => { stage.DrawScene(f, Eye, s, si, 420); view.Draw(si); }); rend.Post(target, Sky, w, h);
        ui.Begin(w, h); panels.Clear(); hotNow = null; float W = ui.Screen.X, H = ui.Screen.Y;
        foreach (var e in Scene.Entities) if (e.Kind == "spawn" && Vector2.Distance(new(e.X, e.Z), new(Eye.X, Eye.Z)) < 250) { Outline(e, M.Hex(0x2f7fb8)); if (Project2D(new(e.X, stage.Height(e.X, e.Z) + e.Lift + 2.1f, e.Z)) is { } p) ui.Text("Player start", p.X, p.Y - 16, 14, White, .5f); } else if (e.Kind == "model" && view.Asset(e.Model) == null) Outline(e, Red);
        if (ghost != null) Outline(ghost, M.Hex(0xf2c230)); if (Current is { } cur) Outline(cur, M.Hex(0xff8a1f));
        Top(W); Left(H); Right(W); Bottom(W, H); if (asking) Ask(W, H); if (editing != null && hotNow != editing) editing = null; ui.End(); click = false;
    }
    void Top(float W)
    {
        Panel(8, 8, W - 16, TopH - 8); ui.Text("Phyrexian Editor", 22, 17, 19, Dark); float x = 190; if (Button("Import model", x, 14, 116)) Browse(); x += 124; if (Button(Dirty ? "Save *" : "Save", x, 14, 72)) Save(); x += 80; if (Button("Undo", x, 14, 60)) Undo(); x += 68; if (Button("Redo", x, 14, 60)) Redo(); x += 82;
        if (Button("Add player start", x, 14, 130, placingSpawn)) { placingSpawn = !placingSpawn; Placing = null; } x += 138; if (Button("Snap 0.5 m", x, 14, 96, snap)) snap = !snap; x += 104; if (Button($"Time {(int)Sky.Hour:00}:00", x, 14, 94)) Sky.Hour = ((int)Sky.Hour + 2) % 24; x += 102; if (Play != null && Button("Play from here", x, 14, 122)) { if (Save()) { Play(Eye); Say("Starting the game. Save here to update it while it runs."); } }
    }
    void Left(float H)
    {
        float x = 8, y = TopH + 10, h = H - TopH - BottomH - 28; Panel(x, y, LeftW, h); x += 12; y += 10; ui.Text("Models", x, y, 18, Dark); y += 28; var l = Scene.Models; int rows = Math.Max(3, (int)((h - 330) / 30)); if (io.Wheel != 0 && Over(8, TopH, LeftW, h)) scroll -= (int)MathF.Sign(io.Wheel); scroll = Math.Clamp(scroll, 0, Math.Max(0, l.Count - rows));
        if (l.Count == 0) { ui.Text("None yet. Drop a .glb file here.", x, y, 14, Soft); ui.Text("Blender: File > Export > glTF 2.0", x, y + 20, 14, Soft); }
        for (int i = scroll; i < Math.Min(l.Count, scroll + rows); i++, y += 30) if (Button(l[i].Name, x, y, LeftW - 24, l[i].Name == Library)) { Library = l[i].Name; Placing = l[i].Name; placingSpawn = false; Selected = -1; Say("Click the ground to place it. Hold Shift to place several, Q and E turn it."); }
        if (Library == null || Scene.Def(Library) is not { } d) return; y = TopH + 10 + h - 270; float w = LeftW - 24; ui.Rect(x, y - 8, w, 2, Field); ui.Text(d.Name, x, y, 17, Dark); y += 24;
        if (view.Asset(d.Name) is { } a) { var s = a.Max - a.Min; ui.Text($"{s.X:0.0#} x {s.Y:0.0#} x {s.Z:0.0#} m, {a.Data.Triangles:n0} triangles", x, y, 13, Soft); } else if (view.Errors.TryGetValue(d.Name, out var er)) ui.Text(er.Length > 40 ? er[..40] + "..." : er, x, y, 13, Red); y += 24;
        Number("mscale", "Scale", x, y, w, d.Scale, v => d.Scale = v, .01f, .0001f, 1000); y += 30;
        ui.Text("Style", x, y + 4, 15, Soft); if (Button(d.Style, x + 92, y, w - 92)) { Mark(); d.Style = ModelAsset.Styles[(Array.IndexOf(ModelAsset.Styles, d.Style) + 1) % ModelAsset.Styles.Length]; } y += 32;
        ui.Text("Collision", x, y + 4, 15, Soft); if (Button(d.Collision.ToString(), x + 92, y, w - 92)) { Mark(); d.Collision = (Collide)(((int)d.Collision + 1) % 3); } y += 32;
        ui.Text("Origin", x, y + 4, 15, Soft); if (Button(d.Centre ? "Centred on ground" : "As exported", x + 92, y, w - 92)) { Mark(); d.Centre = !d.Centre; } y += 32;
        for (int k = 0; k < 3; k++) { int q = k; float cw = (w - 16) / 3, cx = x + k * (cw + 8); var c = new float[3]; ui.Text("Tint " + "RGB"[k], cx, y - 1, 12, Soft); Tint("tint" + k, cx, y + 14, cw, d, q); } y += 48;
        if (Button("Remove from project", x, y, w)) RemoveModel(d);
    }
    /// A small slider; drag it.
    void Tint(string id, float x, float y, float w, ModelDef d, int k)
    {
        bool o = Over(x, y, w, 16); if (o && click) { Mark(); dragging = id; } if (dragging == id) { if (io.Left) d.Tint[k] = MathF.Round(M.Clamp((io.Mouse.X - x) / w, 0, 1), 2); else dragging = null; } ui.Rect(x, y, w, 16, Field, 5); ui.Rect(x, y, MathF.Max(6, w * d.Tint[k]), 16, k == 0 ? M.Hex(0xc9473c) : k == 1 ? M.Hex(0x4d9950) : M.Hex(0x3f74b8), 5);
    }
    void Right(float W)
    {
        if (Current is not { } e) return; float x = W - RightW - 8, y = TopH + 10, w = RightW - 24; Panel(x, y, RightW, e.Kind == "spawn" ? 268 : 355); x += 12; y += 10; ui.Text(e.Kind == "spawn" ? "Player start" : e.Model, x, y, 18, Dark); y += 32; string p = e.Id + ":";
        Number(p + "x", "East", x, y, w, e.X, v => e.X = v, .05f); y += 29; Number(p + "z", "South", x, y, w, e.Z, v => e.Z = v, .05f); y += 29; Number(p + "l", "Height", x, y, w, e.Lift, v => e.Lift = v, .02f, -50, 200); y += 29; Number(p + "y", "Turn", x, y, w, e.Yaw, v => e.Yaw = Deg(v), 1); y += 29;
        if (e.Kind == "model") { Number(p + "p", "Tip", x, y, w, e.Pitch, v => e.Pitch = v, 1, -180, 180); y += 29; Number(p + "r", "Roll", x, y, w, e.Roll, v => e.Roll = v, 1, -180, 180); y += 29; Number(p + "s", "Scale", x, y, w, e.Scale, v => e.Scale = v, .01f, .01f, 100); y += 29; }
        y += 8; if (Button("Sit on ground", x, y, (w - 8) / 2)) { Mark(); e.Lift = 0; } if (Button("Look at", x + (w + 8) / 2, y, (w - 8) / 2)) Focus(); y += 32; if (Button("Duplicate", x, y, (w - 8) / 2)) Duplicate(); if (Button("Delete", x + (w + 8) / 2, y, (w - 8) / 2)) Delete(); y += 36; ui.Text("Drag a number sideways, or click to type", x, y, 12.5f, Soft);
    }
    void Bottom(float W, float H)
    {
        Panel(8, H - BottomH - 8, W - 16, BottomH); float y = H - BottomH; string help = "Right mouse + WASD: fly    Q/E: turn    F: look at    Ctrl+Z: undo"; float hw = ui.Width(help, 13); ui.Text(help, W - hw - 22, y + 2, 13, Soft);
        if (messageT > 0) { string s = Message; float room = W - hw - 70; while (s.Length > 4 && ui.Width(s, 15) > room) s = s[..^5] + "..."; ui.Text(s, 22, y, 15, bad ? Red : Dark); }
    }
    void Ask(float W, float H)
    {
        modal = true; ui.Rect(0, 0, W, H, M.Hex(0x1c1614, .45f)); float x = W / 2 - 210, y = H / 2 - 65; Panel(x, y, 420, 130); ui.Text("Save your changes before closing?", W / 2, y + 24, 19, Dark, .5f);
        if (Button("Save", x + 22, y + 78, 118, true, 32)) { asking = false; if (Save()) Quit = true; } if (Button("Don't save", x + 151, y + 78, 118, false, 32)) Quit = true; if (Button("Cancel", x + 280, y + 78, 118, false, 32) || io.Hit(Keys.Escape)) asking = false; modal = false;
    }
}

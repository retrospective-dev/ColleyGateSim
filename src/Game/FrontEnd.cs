using System.Numerics;
using Bostin;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace ColleyGate.Game;

/// Everything outside play: the loading screen, the title, the pause menu and their pages.
public sealed partial class App
{
    enum Screen { Press, Main, Pause, New, Together, Options, Picture, Sound, Handling, Game, Keys, Updates, Saves }
    /// One line of a menu: a setting to turn left and right, or something to do.
    sealed record Row(string Name, Action? Go = null, Func<string>? Value = null, Action<int>? Turn = null, string Hint = "");
    readonly Stack<(Screen page, int sel)> pages = new(); readonly bool straight; public bool Again; bool quit, showLoading; Screen Page => pages.Count > 0 ? pages.Peek().page : Screen.Main;
    float wipeT = 9, titleFov = 1, slide; Action? wipeDo; Action? HudOver; Vehicle? titleCar; (float hour, int weather, float cloud, float rain, float wet) realSky; bool skyKept; const float WipeTime = .62f;
    static readonly uint Night_ = M.Hex(0x15101a), Cream = M.Hex(0xfdf6e3), Sun = M.Hex(0xffc323);

    // ------------------------------------------------------------ loading
    /// Builds the town on another thread, so the window can draw and answer Windows meanwhile.
    Sim Loaded(Func<Sim> make)
    {
        if (offscreen) return make(); var job = Task.Run(make); var t = System.Diagnostics.Stopwatch.StartNew(); while (!job.IsCompleted) { win.NewInputFrame(); NativeWindow.ProcessWindowEvents(false); Splash(.85f * (1 - MathF.Exp(-(float)t.Elapsed.TotalSeconds / 2.2f))); Thread.Sleep(12); } return job.GetAwaiter().GetResult();
    }
    void Splash(float done)
    {
        if (offscreen) return; var fb = win.FramebufferSize; if (fb.X < 16 || fb.Y < 16) return; GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0); GL.Viewport(0, 0, fb.X, fb.Y); GL.ClearColor(.90f, .25f, .11f, 1); GL.Clear(ClearBufferMask.ColorBufferBit);
        ui.Begin(fb.X, fb.Y); LoadingPage(ui.Screen.X, ui.Screen.Y, done); ui.End(); win.Context.SwapBuffers();
    }
    void LoadingPage(float W, float H, float done)
    {
        ui.Rect(0, 0, W, H, Gold); for (float x = -H; x < W + H; x += 150) Slab(x, x + 62, 0, H, H * .35f, M.Hex(0xd93816)); Logo(W / 2, H * .40f, 1.15f);
        float w = MathF.Min(560, W - 80), l = W / 2 - w / 2, y = H * .80f; ui.Brush(l, y, w, 34, Cream); float f = w * .02f + (w * .96f - 16) * done; if (f > 14) ui.Brush(l + 7, y + 6, f, 19, Sun); Outline("Loading", W / 2, y - 48, 34, Cream);
    }
    /// A leaning strip from top to bottom.
    void Slab(float x0, float x1, float y0, float y1, float lean, uint c) { Vector2 a = new(x0 + lean, y0), b = new(x1 + lean, y0), d = new(x0, y1), e = new(x1, y1); ui.Tri(a, b, e, c); ui.Tri(a, e, d, c); }
    void Fat(string s, float x, float y, float size, uint col, float ink, float drop)
    {
        foreach (var (o, c) in new[] { (drop, Night_), (0f, Night_) }) for (int i = 0; i < 16; i++) { var d = new Vector2(MathF.Cos(i * M.Tau / 16), MathF.Sin(i * M.Tau / 16)) * ink; ui.BrushText(s, x + d.X + o * .7f, y + d.Y + o, size, c, .5f); }
        ui.BrushText(s, x, y, size, col, .5f);
    }
    /// The name of the game, `k` times its usual size, centred.
    void Logo(float cx, float cy, float k)
    {
        ui.Turn = Matrix3x2.CreateScale(k) * Matrix3x2.CreateRotation(-.055f) * Matrix3x2.CreateTranslation(cx, cy); Fat("COLLEY", -34, -168, 158, Cream, 8, 9); Fat("GATE", 34, -46, 206, Sun, 9, 11);
        float w = ui.Width("CRADLEY  B63", 21) + 40; ui.Rect(-w / 2 + 122 + 3, 150 + 4, w, 40, Night_, 5); ui.Rect(-w / 2 + 122, 150, w, 40, Night_, 5); ui.Rect(-w / 2 + 125, 153, w - 6, 34, M.Hex(0xffffff), 3); ui.Text("CRADLEY  B63", 122, 159, 21, Night_, .5f); ui.Turn = null;
    }

    // ------------------------------------------------------------ moving between screens
    /// Sweeps colour across the screen and does something while it is covered.
    void Wipe(Action? then, bool half = false) { wipeDo = then; wipeT = half ? WipeTime / 2 : 0; }
    bool Wiping => wipeT < WipeTime;
    void DrawWipe(float W, float H)
    {
        if (!Wiping) return; float t = wipeT / WipeTime, lean = H * .35f, span = W + lean + 260; void Band(float lag, uint c) { float u = M.Clamp((t - lag) / (1 - lag * 2), 0, 1), a = M.Smooth(0, .5f, u), b = M.Smooth(.5f, 1, u); if (a > b) Slab(-lean - 130 + span * b, -lean - 130 + span * a, 0, H, lean, c); }
        Band(0, Sun); Band(.05f, Gold); Band(.10f, Night_);
    }
    void ToTitle(bool press)
    {
        if (sim.Online != null) LeaveGame(); if (!skyKept) { realSky = (sim.Sky.Hour, sim.Weather, sim.Sky.Cloud, sim.Sky.Rain, sim.Sky.Wet); skyKept = true; } sim.Sky.Hour = 16.4f; sim.Sky.Cloud = .35f; sim.Sky.Rain = sim.Sky.Wet = 0; sim.Sky.Update(); paused = title = true; bigMap = feats = false; pages.Clear(); pages.Push((press ? Screen.Press : Screen.Main, 0)); sel = 0; Free = null; if (!press && set.Update && !offscreen && updates?.Now is Updater.Stage.Latest or Updater.Stage.Failed) updates!.Start();
        titleCar = new Vehicle(Models.Spec(sim.Mine?.S.Kind ?? CarKind.Nova), sim.Kerb, sim.KerbYaw, sim.PaintOf(sim.Mine?.S.Kind ?? CarKind.Nova)); if (sim.Owned.Contains(titleCar.S.Kind)) sim.Refit(titleCar); titleCar.Snap(sim.Map); titleCar.Steer = -.35f; sim.Traffic.Cars.Clear(); sim.People.All.Clear(); for (int i = 0; i < 400 && sim.Traffic.Cars.Count < 40; i++) sim.Traffic.Spawn(sim.Kerb, 18, 260); for (int i = 0; i < 400 && sim.People.All.Count < 70; i++) sim.People.Spawn(sim.Kerb, 6, 120, null);
    }
    void Begin()
    {
        paused = title = false; titleCar = null; pages.Clear(); if (skyKept) { (sim.Sky.Hour, sim.Weather, sim.Sky.Cloud, sim.Sky.Rain, sim.Sky.Wet) = realSky; sim.Sky.Update(); skyKept = false; sim.Traffic.Cars.Clear(); sim.People.All.Clear(); if (sim.Online == null) sim.Fill(); }
        if (sim.Playing && sim.Story == 0 && !set.Begun && sim.Modules.Saved.GetValueOrDefault("Scenes.Open") == 0) { if (offscreen) sim.Say($"{sim.Giver.Name} has a job for you. Follow the pink dot"); else { sim.Modules.Saved["Scenes.Open"] = 1; sim.Add_On<Looks>().Mirror(Looks.Kind.All, () => sim.Add_On<Arrival>().Begin()); } }
    }
    void TitleTick(float dt)
    {
        if (Wiping) { bool before = wipeT < WipeTime / 2; wipeT += dt; if (before && wipeT >= WipeTime / 2) { var f = wipeDo; wipeDo = null; f?.Invoke(); } } sim.Audio.Tune = title && (offscreen || win.IsFocused) ? set.Music : 0; if (!title) return; time += dt; var f2 = M.Fwd(sim.KerbYaw);
        sim.Idle(dt, sim.Kerb, [(sim.Kerb - f2 * 2, sim.Kerb + f2 * 7, 1.1f, this)]);
    }
    /// High over the rooftops until something is pressed, then down at the kerb with you and your car.
    void TitleCamera(float dt)
    {
        menuT += dt; if (Page == Screen.Press) { titleFov = 1; Free = (new(62, sim.Map.Terrain(62, 78) + 24, 78), -.95f + MathF.Sin(menuT * .05f) * .35f, -.16f); return; }
        titleFov = .82f; var f = M.Fwd(sim.KerbYaw); float l = titleCar?.S.Len ?? 4, sway = MathF.Sin(menuT * .23f) * .35f; var p = sim.Kerb + f * (l / 2 + 4.0f) - sim.KerbIn * (1.15f + sway); float y = sim.Map.Ground(p) + 1.12f + MathF.Sin(menuT * .17f) * .10f; var at = sim.Kerb + f * (l * .3f) - sim.KerbIn * 1.25f; var d = at - p; Free = (new(p.X, y, p.Y), M.Yaw(M.Norm(d)), MathF.Atan2(sim.Map.Ground(at) + 1.25f - y, d.Length()));
    }
    void TitleActors()
    {
        if (titleCar is not { } v || Page == Screen.Press) return; DrawCar(v, sim.Sky.Night > .25f, false); var f = v.F; var p = v.Pos + f * (v.S.Len * .5f - .1f) + sim.KerbIn * (v.S.Wid / 2 + .48f); var see = new Vector2(eye.X, eye.Z) - p;
        Figure(p, sim.Map.Ground(p), M.Yaw(M.Norm(see)) + .22f, time * 2, 0, 1, new(.88f, .69f, .57f), sim.Duty ? new(.80f, .92f, .12f) : sim.TopNow, sim.Duty ? new(.07f, .08f, .13f) : sim.LegsNow, new(.16f, .1f, .06f), false, sim.Duty ? 100 : 0);
    }
    public static Song TitleTune() => new(138, "Am Am Dm E Am F E Am Am G F E Am G F E", "0:3:A4 4:2:C5 6:4:E5 12:2:D5 14:2:C5|0:6:A4 8:2:G4 10:2:A4|0:3:D5 4:2:F5 6:4:A5 12:2:G5 14:2:F5|0:6:E5 8:2:D5 10:2:C5 12:4:B4|0:3:A4 4:2:C5 6:4:E5 12:2:D5 14:2:C5|0:3:F5 4:2:E5 6:2:D5 8:6:C5|0:2:B4 2:2:C5 4:2:D5 6:4:E5 12:2:G#4 14:2:B4|0:8:A4");

    // ------------------------------------------------------------ what is on each page
    static string YesNo(bool b) => b ? "On" : "Off";
    string Progress => $"£{sim.Cash:n0}   {sim.Title}   {Math.Min(sim.Story, Sim.Jobs.Length)} of {Sim.Jobs.Length} jobs";
    void Open(Screen s) { var (p, _) = pages.Pop(); pages.Push((p, sel)); pages.Push((s, 0)); sel = 0; }
    void Back() { if (Page == Screen.Pause) { Begin(); return; } if (pages.Count < 2) return; pages.Pop(); sel = pages.Peek().sel; }
    List<Row> Rows()
    {
        var r = new List<Row>(); void Do(string n, Action a, string hint = "") => r.Add(new(n, a, null, null, hint)); void Set(string n, Func<string> v, Action<int> t, string hint = "") => r.Add(new(n, null, v, t, hint)); bool new_ = updates?.Now == Updater.Stage.Ready;
        switch (Page)
        {
            case Screen.Main:
                if (set.Begun || sim.Cash > 0) { Do("Continue", () => Wipe(Begin), Progress); Do("Saved games", OpenSaves, $"Playing save {set.Slot} of {Settings.Slots}"); Do("New game", () => Open(Screen.New)); } else Do("Start", () => Wipe(Begin), "Your car's outside. Make a name for yourself");
                Do("Multiplayer", () => Open(Screen.Together), "Up to 16 of you around town"); Do("Options", () => Open(Screen.Options)); Do("Achievements", () => feats = true, $"{sim.Feats.Count} of {Sim.AllFeats.Length}"); Do("Controls", () => Open(Screen.Keys)); if (updates != null) Do(new_ ? "Update ready" : "Updates", () => Open(Screen.Updates), UpdateLine); Do("Quit", () => quit = true); break;
            case Screen.Pause:
                Do("Resume", Begin); if (sim.Opening) Do("Skip the opening", () => { Begin(); sim.Add_On<Arrival>().Skip(); }, "Go straight to the first job"); Do("Photo mode", StartPhoto, "Stop the town and take a picture"); Do("Options", () => Open(Screen.Options)); Do("Multiplayer", () => Open(Screen.Together)); Do("Achievements", () => feats = true); Do("Controls", () => Open(Screen.Keys)); if (new_) Do("Update ready", () => Open(Screen.Updates)); Do("Main menu", () => { Keep(); Wipe(() => ToTitle(false)); }); Do("Quit", () => quit = true); break;
            case Screen.Saves: foreach (var (n, a, h) in SaveRows()) Do(n, a, h); break;
            case Screen.New: Do("No, keep my game", Back); Do("Yes, start again", () => Again = quit = true); break;
            case Screen.Together:
                if (sim.Online != null) Do("Leave the game", () => { LeaveGame(); Back(); }); else { Do("Host a game", () => { HostGame(); if (sim.Online != null) Wipe(Begin); }, "Friends join at your address, port " + Online.Port); Do("Join a game", () => { typing = 1; typed = set.Address; }, "You'll need the host's address"); }
                Do("Your name: " + set.Name, () => { typing = 2; typed = set.Name; }); break;
            case Screen.Options: Do("Picture", () => Open(Screen.Picture)); Do("Sound", () => Open(Screen.Sound)); Do("Mouse and controller", () => Open(Screen.Handling)); Do("Game", () => Open(Screen.Game)); break;
            case Screen.Picture:
                Set("Full screen", () => YesNo(set.Full), _ => set.Full = !set.Full); Set("Shadows", () => YesNo(set.Shadows), _ => set.Shadows = !set.Shadows); Set("V-sync", () => YesNo(set.Sync), _ => set.Sync = !set.Sync, "Turn on if you see tearing"); Set("Hold 100 fps", () => YesNo(set.Auto), _ => set.Auto = !set.Auto, "Lowers the resolution when it has to"); break;
            case Screen.Sound: Set("Volume", () => $"{set.Volume * 100:0}%", d => set.Volume = M.Clamp(set.Volume + d * .1f, 0, 1)); Set("Voices", () => $"{set.Voices * 100:0}%", d => set.Voices = M.Clamp(set.Voices + d * .1f, 0, 1)); Set("Car radio", () => $"{set.Radio * 100:0}%", d => set.Radio = M.Clamp(set.Radio + d * .1f, 0, 1)); Set("Subtitles", () => YesNo(set.Subtitles), _ => set.Subtitles = !set.Subtitles); Set("Title music", () => $"{set.Music * 100:0}%", d => set.Music = M.Clamp(set.Music + d * .1f, 0, 1)); break;
            case Screen.Handling:
                Set("Mouse speed", () => $"{set.Mouse:0.0}", d => set.Mouse = M.Clamp(set.Mouse + d * .1f, .2f, 3)); Set("Stick speed", () => $"{set.PadLook:0.0}", d => set.PadLook = M.Clamp(set.PadLook + d * .1f, .3f, 2.5f)); Set("Stick up looks", () => set.Invert ? "Down" : "Up", _ => set.Invert = !set.Invert); Set("Rumble", () => YesNo(set.Rumble), _ => set.Rumble = !set.Rumble); break;
            case Screen.Game:
                Set("Fights", () => sim.Tough switch { 0 => "Gentle", 1 => "Normal", _ => "Hard" }, d => sim.Tough = Math.Clamp(sim.Tough + d, 0, 2)); Set("Traffic", () => set.Cars.ToString(), d => set.Cars = Math.Clamp(set.Cars + d * 10, 0, 120)); Set("Pedestrians", () => set.Walkers.ToString(), d => set.Walkers = Math.Clamp(set.Walkers + d * 20, 0, 240)); Set("Speed in", () => set.Kmh ? "km/h" : "mph", _ => set.Kmh = !set.Kmh);
                if (!title) { Set("Time of day", () => $"{(int)sim.Sky.Hour:00}:00", d => { sim.Sky.Hour = (MathF.Floor(sim.Sky.Hour) + d + 24) % 24; sim.Sky.Update(); }); Set("Weather", () => sim.Weather switch { 0 => "Clear", 1 => "Overcast", _ => "Rain" }, d => { sim.Weather = (sim.Weather + d + 3) % 3; sim.Sky.Cloud = sim.Weather == 0 ? .35f : 1; sim.Sky.Rain = sim.Sky.Wet = sim.Weather == 2 ? 1 : 0; sim.Sky.Update(); }); }
                break;
            case Screen.Updates when updates != null:
                if (new_) Do("Restart and update", () => { relaunch = quit = true; }); else if (updates.Now is not (Updater.Stage.Checking or Updater.Stage.Loading)) Do("Check now", () => updates.Start()); Set("Auto update", () => YesNo(set.Update), _ => { set.Update = !set.Update; if (set.Update) updates.Start(); }); break;
        }
        if (pages.Count > 1 && Page != Screen.New) Do("Back", Back); return r;
    }
    string UpdateLine => updates?.Now switch { Updater.Stage.Checking => "Looking for a new version", Updater.Stage.Latest => $"{Updates.Version} is the latest version", Updater.Stage.Loading => $"Fetching {updates.Found}, {updates.Progress * 100:0}% done", Updater.Stage.Ready => $"{updates.Found} is ready to go in", Updater.Stage.Failed => updates.Trouble, _ => "Not checked yet" };
    string Heading => Page switch { Screen.Pause => "Paused", Screen.New => "Start again?", Screen.Saves => "Saved games", Screen.Together => "Multiplayer", Screen.Handling => "Controls", Screen.Keys => "Controls", _ => Page.ToString() };
    /// Only the front of the title sits straight on the picture. Everything else gets a panel.
    bool Bare => title && Page == Screen.Main; float RowX => Bare ? 96 : 104; float RowW => Bare ? 400 : 500; float RowH(int n) => Bare ? 56 : MathF.Min(52, 520f / MathF.Max(n, 1));
    float RowY(float H, int n) => Bare ? H - 118 - n * RowH(n) : Page == Screen.New ? 340 : Page == Screen.Updates ? 336 : Page == Screen.Keys ? H - 150 : 236;

    /// Takes one frame of menu input. True means the game should close.
    bool Menu(KeyboardState k, float dt)
    {
        if (pages.Count == 0) { pages.Push((Screen.Pause, 0)); sel = 0; if (Hit(Keys.Escape)) return false; } if (Wiping) return false;
        if (feats) { if (Hit(Keys.Enter) || Hit(Keys.Space) || Hit(Keys.Backspace) || Hit(Keys.Escape) || win.MouseState.IsButtonPressed(MouseButton.Left)) { feats = false; sim.Audio.Click(); } return false; }
        if (typing > 0)
        {
            if (Hit(Keys.Backspace)) typed = typed.Length > 0 ? typed[..^1] : ""; if (k.IsKeyDown(Keys.LeftControl) && k.IsKeyPressed(Keys.V)) typed = (typed + win.ClipboardString.Trim())[..Math.Min(60, (typed + win.ClipboardString.Trim()).Length)]; if (Hit(Keys.Escape)) typing = 0;
            else if (Hit(Keys.Enter) && typed.Trim() != "") { if (typing == 1) { set.Address = typed.Trim(); JoinGame(set.Address); Wipe(Begin); } else set.Name = typed.Trim()[..Math.Min(16, typed.Trim().Length)]; typing = 0; set.Save(); } return false;
        }
        bool click = win.MouseState.IsButtonPressed(MouseButton.Left); if (Page == Screen.Press) { if (click || pad.Keys_.Count > 0 || Enumerable.Range((int)Keys.Space, (int)Keys.F10 - (int)Keys.Space + 1).Any(q => Enum.IsDefined((Keys)q) && k.IsKeyPressed((Keys)q))) { sim.Audio.Coin(); Wipe(() => ToTitle(false)); } return false; }
        if (Hit(Keys.Escape) || Hit(Keys.Backspace)) { if (pages.Count > 1 || !title) sim.Audio.Click(); Back(); return false; }
        var it = Rows(); int was = sel; sel = Math.Clamp(sel, 0, it.Count - 1); if (Hit(Keys.Down) || Hit(Keys.S)) sel = (sel + 1) % it.Count; if (Hit(Keys.Up) || Hit(Keys.W)) sel = (sel + it.Count - 1) % it.Count;
        var fb = win.ClientSize; float sc = MathF.Max(.6f, fb.Y / 900f), H = fb.Y / sc; var mp = new Vector2(win.MouseState.X, win.MouseState.Y) / sc; int hov = (int)MathF.Floor((mp.Y - RowY(H, it.Count)) / RowH(it.Count)); bool over = hov >= 0 && hov < it.Count && mp.X > RowX - 20 && mp.X < RowX + RowW; if (over && (click || win.MouseState.Delta.LengthSquared > 0)) sel = hov; if (sel != was) { sim.Audio.Click(); slide = 0; }
        int d = (Hit(Keys.Right) || Hit(Keys.D) ? 1 : 0) - (Hit(Keys.Left) || Hit(Keys.A) ? 1 : 0); bool go = Hit(Keys.Enter) || Hit(Keys.Space); var row = it[sel]; if (over && click) { if (row.Go != null) go = true; else d = mp.X < RowX + RowW - 105 ? -1 : 1; } if (go && row.Go == null) d = 1;
        if (go && row.Go != null) { sim.Audio.Click(); row.Go(); return quit; } if (d != 0 && row.Turn != null) { sim.Audio.Click(); row.Turn(d); Apply(); set.Tough = sim.Tough; set.Save(); } return false;
    }

    // ------------------------------------------------------------ drawing
    void DrawMenu(float W, float H)
    {
        if (pages.Count == 0) pages.Push((Screen.Pause, 0)); slide = MathF.Min(1, slide + 1 / MathF.Max(fps, 30) * 9); string ver = "v" + Updates.Version + News();
        if (Page == Screen.Press)
        {
            Logo(W / 2, H * .42f, 1.35f); float pulse = .5f + .5f * MathF.Sin(menuT * 3.4f); string say = Prompt.Or("Press any key", "Press any button"); float pw = ui.BrushWidth(say, 46) + 90; ui.Brush(W / 2 - pw / 2, H - 172, pw, 74, Night_); ui.BrushText(say, W / 2, H - 164, 46, pulse > .35f ? Cream : Sun, .5f); ui.Text(ver, W - 24, H - 34, 15, Cream, 1); return;
        }
        var it = Rows(); int n = it.Count; float x = RowX, y = RowY(H, n), rh = RowH(n); sel = Math.Clamp(sel, 0, n - 1);
        if (Bare) { Logo(330, 208, .92f); }
        else
        {
            ui.Rect(0, 0, W, H, M.Hex(0x15101a, title ? .28f : .45f)); bool wide = Page == Screen.Keys; float bottom = wide ? H - 60 : y + n * rh + 56; ui.Brush(56, 92, wide ? 940 : RowW + 100, bottom - 92, Panel); ui.BrushText(Heading, x - 4, 118, 78, Gold);
            if (Page == Screen.New) { ui.Text($"You'd lose {Progress}.", x, 236, 19, Ink); ui.Text("Cars and property too. Options and achievements stay.", x, 266, 17, Dim); ui.Text("To keep this game, use an empty slot in Saved games instead.", x, 292, 17, Dim); }
            if (Page == Screen.Updates) { ui.Text(UpdateLine, x, 236, 20, Ink); if (updates?.Now == Updater.Stage.Loading) { ui.Brush(x - 4, 270, RowW, 26, M.Hex(0xe6d5b0)); if (updates.Progress > .04f) ui.Brush(x, 274, (RowW - 10) * updates.Progress, 16, Gold); } else ui.Text(updates?.Now == Updater.Stage.Ready ? "It takes a few seconds, and your save is safe." : $"You have {Updates.Version}.", x, 268, 17, Dim); }
            if (wide) for (int c = 0; c < 2; c++) { var help = c == 0 ? Keys1 : Pad1; float cx = x + c * 440; ui.Text(c == 0 ? "Keyboard and mouse" : "Controller", cx, 218, 21, Ink); for (int i = 0; i < help.Length; i++) { float cy = 256 + i * MathF.Min(36, (H - 440) / 13); ui.Text(help[i].Item1, cx, cy, 17, Gold); ui.Text(help[i].Item2, cx + 128, cy, 17, Ink); } }
            if (Page == Screen.Pause && sim.Playing) Card(W - 420, 92);
        }
        for (int i = 0; i < n; i++)
        {
            float yy = y + i * rh; bool on = i == sel; float size = Bare ? 42 : MathF.Min(34, rh * .72f), push = on ? 10 * M.Smooth(0, 1, slide) : 0, w = Bare ? ui.BrushWidth(it[i].Name, size) + 62 : RowW; float ty = yy + (rh - size) / 2 - size * .12f; if (on) ui.Brush(x - 24, yy + 1, w + push, rh - 2, Gold);
            if (Bare && !on) { foreach (var o in new[] { new Vector2(-2, 0), new(2, 0), new(0, -2), new(0, 2), new(2, 4) }) ui.BrushText(it[i].Name, x + o.X, ty + o.Y, size, Night_); ui.BrushText(it[i].Name, x, ty, size, Cream); } else ui.BrushText(it[i].Name, x + push, ty, size, on ? Cream : Ink);
            if (it[i].Value is { } v) { float vx = x + RowW - 105; uint c = on ? Cream : Ink; ui.Text(v(), vx, yy + rh / 2 - 11, 20, c, .5f); if (on) { ui.Text("<", vx - 72, yy + rh / 2 - 11, 20, c, .5f); ui.Text(">", vx + 58, yy + rh / 2 - 11, 20, c, .5f); } }
        }
        if (it[sel].Hint != "") { float hw = ui.Width(it[sel].Hint, 18) + 44; if (Bare) { ui.Brush(x - 24, H - 100, hw, 38, Night_); ui.Text(it[sel].Hint, x, H - 93, 18, Cream); } else ui.Text(it[sel].Hint, x, y + n * rh + 12, 17, Dim); }
        ui.Text(ver, W - 24, H - 34, 15, Cream, 1); if (title) ui.Text("Map data © OpenStreetMap contributors, Overture Maps. Terrain: Mapzen / AWS Terrain Tiles.", x - 20, H - 34, 13, M.Hex(0xfdf6e3, .85f)); if (sim.ToastT > 0) Outline(sim.Toast, W / 2, 34, 28, Sun);
        if (typing > 0) { ui.Rect(0, 0, W, H, M.Hex(0x15101a, .4f)); ui.Brush(W / 2 - 290, H / 2 - 96, 580, 192, Panel); ui.Text(typing == 1 ? "Host's address (add :port if it isn't 27750)" : "Your name", W / 2 - 236, H / 2 - 66, 18, Dim); ui.Rect(W / 2 - 240, H / 2 - 30, 480, 44, M.Hex(0xe6d5b0), 6); float te = ui.Text(typed, W / 2 - 228, H / 2 - 20, 22, Ink); ui.Rect(te + 2, H / 2 - 21, 2, 26, Gold); ui.Text(Prompt.Or("Enter to confirm, Esc to cancel", "D-pad: up and down for letters, right to add. A to confirm, B to cancel"), W / 2 - 236, H / 2 + 34, 14, Dim); }
    }
    /// How things stand, beside the pause menu.
    void Card(float x, float y)
    {
        (string, string)[] l = [("Cash", $"£{sim.Cash:n0}"), ("Worth", $"£{sim.Worth:n0}"), ("Known as", sim.Title), ("Police", sim.Points > 0 || sim.Duty ? sim.RankName : "Not signed up"), ("Jobs", $"{Math.Min(sim.Story, Sim.Jobs.Length)} of {Sim.Jobs.Length}"), ("Races won", $"{sim.Won.Count} of {Sim.Races.Length}"), ("Cars", $"{sim.Owned.Count} of {Sim.Deals.Length}"), ("Golden gnomes", $"{sim.Found.Count} of {Sim.GnomeCount}"), ("The Grubbs", sim.Nev == 2 ? "Gone" : $"{sim.Places.Count(q => q.Crew)} places")];
        ui.Brush(x, y, 364, 60 + l.Length * 34, Panel); for (int i = 0; i < l.Length; i++) { ui.Text(l[i].Item1, x + 34, y + 28 + i * 34, 18, Dim); ui.Text(l[i].Item2, x + 326, y + 28 + i * 34, 18, Ink, 1); }
    }
}

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

// ---- things that happen, for modules and scripts to listen to with On<...>
public readonly record struct Crashed(Vehicle Car, float Force); public readonly record struct Drifted(float Points); public readonly record struct CarEntered(Vehicle Car); public readonly record struct CarLeft(Vehicle Car); public readonly record struct CarDestroyed(Vehicle Car); public readonly record struct PersonHit(People.Ped Person, bool ByCar);
/// Level is 0 when the police have been lost.
public readonly record struct WantedChanged(int Level); public readonly record struct Nicked(int Fine); public readonly record struct RaceDone(string Name, int Place, float Time); public readonly record struct JobDone(string Name, int Prize); public readonly record struct GnomeFound(int Total);

public sealed class GameHost(Sim sim) : ModuleHost { public readonly Sim Sim = sim; public App? App; public Func<string, bool, bool> Key = (_, _) => false; public readonly Dictionary<string, float> Saved = new(); }

public sealed partial class Sim
{
    public readonly GameHost Modules; Controls now; Func<Vector2, bool>? hid;
    /// The game's own systems, in the order they run. A new one is a line here, or a script with an Order in between.
    void BuiltIn()
    {
        void Sys(string name, int order, Action<float> run, Action? off = null) => Modules.Add(new Routine(name, order, run, off));
        Sys("Traffic and people", 100, Streets, () => { Traffic.Cars.Clear(); People.All.Clear(); }); Sys("Weapons", 200, dt => Fight(dt, now)); Sys("Police", 300, dt => Law(dt, hid), () => { Heat = 0; Wanted = false; Police.Clear(); }); Sys("Races", 400, Racing, EndRace); Sys("Jobs", 500, Missions); Sys("Property and trade", 520, Empire, () => { }); Sys("The Grubbs", 530, dt => { Lads(dt); Spite(dt); Whispers(dt); }, Heavies.Clear); Sys("Side work", 535, Extras, () => { Cabbing = false; Rider = null; }); Sys("Police work", 540, Beat, SignOff); Sys("Golden gnomes", 600, _ => SeekGnomes(), () => { }); Sys("Pickups and wrecks", 700, Upkeep); Sys("Street furniture", 750, Street, MendAll); Sys("Crates and bins", 800, Clutter, () => { }); Sys("People indoors", 900, Company, Indoors.Clear); Sys("Sound", 1000, _ => Sound(now)); AddOns();
    }
    public Vehicle AddCar(CarKind k, Vector2 at, float yaw, Vector3 colour) { var v = new Vehicle(Models.Spec(k), at, yaw, colour); v.Snap(Map); Park(v); return v; }
    /// Takes a car away, unless the player is sat in it.
    public void RemoveCar(Vehicle v) { if (v == Car) return; loose.Remove(v); Unpark(v); Traffic.Cars.RemoveAll(t => t.V == v); }
    public Path? RandomRoad() { for (int i = 0; i < 200; i++) { var e = Map.Edges[rnd.Next(Map.Edges.Length)]; if (e.Drivable && e.Len > 40) return new Path(e.Pts); } return null; }
}

/// The base for scripts in content/scripts. Override Start, Update, Draw, Hud, Use or Stop, and use what is below. Distances are metres; x is east and y is south.
public abstract partial class Script : Module
{
    GameHost G => (GameHost)Host; readonly List<Vehicle> cars = new(); readonly List<People.Ped> people = new(); static readonly Random dice = new();
    /// The whole game, for anything the shortcuts do not cover.
    protected Sim Sim => G.Sim;
    protected Vehicle? Car => Sim.Car; protected bool Driving => Sim.Car != null; protected bool Indoors => Sim.Inside;
    /// Where the player is, in a car or on foot.
    protected Vector2 Player => Sim.Focus; protected int Cash => Sim.Cash; protected int WantedLevel => Sim.Wanted ? Sim.Level : 0;
    /// Hour of the day, 0 to 24.
    protected float Hour { get => Sim.Sky.Hour; set => Sim.Sky.Hour = ((value % 24) + 24) % 24; }
    protected void Weather(string w) => Sim.SetWeather(w.ToLowerInvariant() switch { "clear" => 0, "overcast" => 1, "rain" => 2, _ => throw new ArgumentException("Weather is clear, overcast or rain") });
    /// A line of text at the bottom of the screen.
    protected void Say(string s) => Sim.Say(s);
    /// Gives money, with the amount floating up and a jingle.
    protected void Pay(int pounds, Vector2? at = null) { if (pounds > 0) Sim.Coins(at ?? Player, pounds); }
    /// Takes money if there is enough. False if not.
    protected bool Spend(int pounds) { if (pounds < 0 || Sim.Cash < pounds) return false; Sim.Cash -= pounds; return true; }
    /// Comic lettering in the world, such as "POW!".
    protected void Pop(string text, Vector2 at, float up = 2, float size = 1.2f) => Sim.Show(FxKind.Pow, Sim.On(at, up), default, size, text);
    /// Keys go by name: "G", "F6", "Space", "LeftControl". Pressed is true for one frame.
    protected bool Pressed(string key) => G.Key(key, true); protected bool Held(string key) => G.Key(key, false);
    protected float Random(float a, float b) => a + (float)dice.NextDouble() * (b - a);
    protected float Ground(Vector2 p) => Sim.Map.Ground(p); protected Vector3 On(Vector2 p, float up = 0) => Sim.On(p, up); protected string Street(Vector2 p) => Sim.Map.StreetAt(p, out _); protected bool Clear(Vector2 p, float radius = 1) => Sim.Map.Push(p, radius) == Vector2.Zero;
    /// Pushes a round thing out of any walls it is touching.
    protected Vector2 Unstick(Vector2 p, float radius) => p + Sim.Map.Push(p, radius);
    /// The pavement outside a shop, by the name on its sign.
    protected Vector2? Shop(string name) => Sim.Map.FindSign(name) is { } s ? s.at + s.dir * 1.5f : null;
    protected (Vector2 at, float yaw) RandomRoad() { var p = Sim.RandomRoad() ?? throw new InvalidOperationException("No road found"); var at = p.Pos(Random(.2f, .8f) * p.Len, out var d); return (at, M.Yaw(d)); }
    /// Cars and people added here go away when the script stops.
    protected Vehicle AddCar(CarKind kind, Vector2 at, float yaw = 0, Vector3? colour = null) { var v = Sim.AddCar(kind, at, yaw, colour ?? new(.9f, .3f, .1f)); cars.Add(v); return v; }
    protected void Remove(Vehicle v) { cars.Remove(v); Sim.RemoveCar(v); }
    protected People.Ped AddPerson(Vector2 at, Vector2 facing) { var p = Sim.People.Extra(at, M.Norm(facing)); Sim.People.All.Add(p); people.Add(p); return p; }
    protected void Remove(People.Ped p) { people.Remove(p); Sim.People.All.Remove(p); }
    /// Numbers kept between games.
    protected float Load(string name, float otherwise = 0) => G.Saved.TryGetValue(GetType().Name + "." + name, out float f) ? f : otherwise; protected void Save(string name, float value) => G.Saved[GetType().Name + "." + name] = value;
    // ---- only from Draw. Colours are red, green, blue from 0 to 1.
    protected void Box(Vector3 middle, Vector3 size, Vector3 colour, float yaw = 0) => G.App?.Put(0, Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(middle), colour);
    protected void Ball(Vector3 middle, float radius, Vector3 colour, Quaternion? turn = null) => G.App?.Put(1, Matrix4x4.CreateScale(radius) * Matrix4x4.CreateFromQuaternion(turn ?? Quaternion.Identity) * Matrix4x4.CreateTranslation(middle), colour);
    /// A flat hoop, standing up if upright.
    protected void Hoop(Vector3 middle, float radius, Vector3 colour, bool upright = false, float yaw = 0) => G.App?.Put(2, Matrix4x4.CreateScale(radius) * (upright ? Matrix4x4.CreateRotationX(M.Pi / 2) : Matrix4x4.Identity) * Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(middle), colour);
    protected void Post(Vector3 foot, float height, float radius, Vector3 colour) => G.App?.Put(3, Matrix4x4.CreateScale(radius, height, radius) * Matrix4x4.CreateTranslation(foot), colour);
    /// A model imported with the editor, by its name there.
    protected void Model(string name, Vector2 at, float up = 0, float yaw = 0, float scale = 1) => G.App?.Put(name, at, up, yaw, scale);
    protected void Label(Vector3 at, string text, float size = 24) => G.App?.Tag(at, text, size);
    // ---- only from Hud. The screen is 900 high, whatever its real size.
    protected void Text(string s, float x, float y, float size = 32, uint colour = 0xffffffff, float align = .5f) => G.App?.Letter(s, x, y, size, colour, align); protected float ScreenWidth => G.App?.ScreenWidth ?? 1600;
    protected override void Cleanup() { foreach (var v in cars.ToArray()) Remove(v); foreach (var p in people.ToArray()) Remove(p); }
}

public sealed partial class App
{
    Scripts? scripts; InstancedMesh[] scriptM = []; readonly List<Entity> placed = new(); readonly List<(Vector3 at, string s, float size)> tags = new(); bool panel; int panelAt; public float ScreenWidth => ui.Screen.X;
    void Scripting()
    {
        var h = sim.Modules; h.App = this; sim.Ghosts = set.Ghosts; foreach (var (k, v) in set.Numbers) h.Saved[k] = v; foreach (var n in set.Off) h.Off.Add(n);
        h.Key = (name, once) => !paused && Enum.TryParse<OpenTK.Windowing.GraphicsLibraryFramework.Keys>(name.Length == 1 && char.IsDigit(name[0]) ? "D" + name : name, true, out var k) && k > 0 && (once ? win.KeyboardState.IsKeyPressed(k) : win.KeyboardState.IsKeyDown(k));
        h.Failed += m => { Console.Error.WriteLine($"{m.Source}: {m.Name} stopped: {m.Error}"); sim.Say($"{m.Name} stopped: {m.Error}"); };
        scripts = new(System.IO.Path.Combine(sim.Project.Root, "scripts"), h, typeof(App).Assembly, "ColleyGate.Game"); bool first = true; scripts.Changed += (n, e) => { if (e != null) { Console.Error.WriteLine($"{n}: {e}"); sim.Say($"{n}: {e.Split('\n')[0]}"); panel = true; } else if (!first || time > 8) sim.Say(n.EndsWith("removed") ? n : n + " loaded"); first = false; };
        InstancedMesh Make(Action<MeshBuilder> f) { var b = new MeshBuilder(); f(b); return new(b); } uint w = ~0u;
        scriptM = [Make(b => b.Box(default, Vector2.UnitX, .5f, .5f, .5f, w, Mat.Paint, true)), Make(b => { b.Blob(default, new(1), 4, w, Mat.Paint); for (int i = 0; i < 3; i++) Detailed.Ring(b, default, i == 0 ? Vector3.UnitX : Vector3.UnitY, i == 2 ? Vector3.UnitX : Vector3.UnitZ, 1.0f, .02f, M.Hex(0x23262c), Mat.Solid, 40, 5); }), Make(b => Detailed.Ring(b, default, Vector3.UnitX, Vector3.UnitZ, 1, .06f, w, Mat.Paint, 48, 8)), Make(b => b.Cylinder(default, Vector3.UnitY, 1, 1, 18, w, Mat.Paint))];
    }
    void ScriptDraw() { placed.Clear(); tags.Clear(); sim.Modules.Draw(); }
    internal void Put(int k, Matrix4x4 m, Vector3 c) { if (k < scriptM.Length && scriptM[k].Items.Count < 4000) scriptM[k].Add(m, new(c, 0)); }
    internal void Put(string name, Vector2 at, float up, float yaw, float scale) { if (scene.Asset(name) == null) throw new ArgumentException($"There is no model called {name} in this world"); placed.Add(new() { Model = name, X = at.X, Z = at.Y, Lift = up, Yaw = yaw * 180 / M.Pi, Scale = scale }); }
    internal void Tag(Vector3 at, string s, float size) { if (tags.Count < 300) tags.Add((at, s, size)); } internal void Letter(string s, float x, float y, float size, uint c, float align) => Outline(s, x, y, size, c, align);
    void ScriptHud(float W, float H)
    {
        foreach (var (at, s, size) in tags) if (Vector3.DistanceSquared(at, eye) < 90 * 90 && Project(at, W, H) is { } p) Outline(s, p.X, p.Y, size, ~0u); sim.Modules.Hud(ui); if (!panel) return;
        var all = sim.Modules.All; var bad = scripts?.Errors.ToArray() ?? []; float w = 620, x = W - w - 20, y = 90, hh = 78 + all.Count * 24 + all.Count(m => m.Error != null) * 20 + bad.Sum(b => 26 + 20 * b.error.Split('\n').Length); ui.Rect(x, y, w, hh, Panel, 6); ui.BrushText("Modules", x + 18, y + 10, 28, Ink); ui.Text("Up and Down choose, Enter switches on or off, F4 closes", x + 150, y + 21, 14, Dim); y += 52; panelAt = Math.Clamp(panelAt, 0, all.Count - 1); string Fit(string s) { if (ui.Width(s, 14) <= w - 60) return s; while (s.Length > 4 && ui.Width(s + "...", 14) > w - 60) s = s[..^1]; return s + "..."; }
        for (int i = 0; i < all.Count; i++) { var m = all[i]; if (i == panelAt) ui.Rect(x + 8, y - 2, w - 16, 23, M.Hex(0x15101a, .14f), 4); uint red = M.Hex(0xb02a1c); ui.Rect(x + 18, y + 4, 11, 11, m.Error != null ? red : !m.Enabled ? M.Hex(0x9a94a0) : M.Hex(0x2f9e4a), 5); ui.Text(m.Name, x + 40, y, 16, m.Enabled ? Ink : Dim); ui.Text(m.Source, x + 300, y, 16, Dim); ui.Text(m.Enabled ? sim.Online != null && !m.Online ? "off online" : $"{m.Ms:0.00} ms" : m.Error != null ? "stopped" : "off", x + w - 20, y, 16, m.Error != null ? red : Dim, 1); y += 24; if (m.Error != null) { ui.Text(Fit(m.Error), x + 40, y - 2, 14, red); y += 20; } }
        foreach (var (f, e) in bad) { ui.Text(f + " did not compile", x + 18, y + 2, 16, M.Hex(0xb02a1c)); y += 26; foreach (var l in e.Split('\n')) { ui.Text(Fit(l), x + 40, y - 2, 14, Ink); y += 20; } }
    }
    void PanelKeys(int move, bool flip)
    {
        var h = sim.Modules; panelAt = Math.Clamp(panelAt + move, 0, h.All.Count - 1); if (!flip) return; var m = h.All[panelAt]; if (m.Enabled && !m.Optional) { sim.Say(m.Name + " has to stay on"); return; }
        h.Switch(m, !m.Enabled); if (m.Source != "built in") { if (m.Enabled) h.Off.Remove(m.Name); else if (m.Error == null) h.Off.Add(m.Name); } if (m.Error == null) sim.Say($"{m.Name} {(m.Enabled ? "on" : "off")}");
    }
}

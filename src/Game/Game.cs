using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Bostin;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace ColleyGate.Game;

public struct Controls { public Vector2 Move, Look; public bool Back, Run, Jump, Hand, Horn, Use, View, Swap, Reset, Lights, Cab, Fire, Aim, Boost, Radio; public int Slot, Cycle; }

public sealed class Settings
{
    public const int Slots = 3; public int Slot { get; set; } = 1; public float Volume { get; set; } = .7f; public float Mouse { get; set; } = 1; public float Voices { get; set; } = .8f; public float Radio { get; set; } = .5f; public bool Subtitles { get; set; } = true; public int Cars { get; set; } = 70; public int Walkers { get; set; } = 120; public int Cash { get; set; } public Dictionary<string, float> Best { get; set; } = new(); public int Story { get; set; } public Dictionary<string, float> Numbers { get; set; } = new(); public Dictionary<string, float[]> Ghosts { get; set; } = new(); public List<string> Off { get; set; } = new(); public List<int> Gnomes { get; set; } = new(); public List<string> Won { get; set; } = new(); public List<CarKind> Garage { get; set; } = new(); public List<CarKind> Broken { get; set; } = new(); public Dictionary<CarKind, int> Spray { get; set; } = new(); public Dictionary<CarKind, int[]> Parts { get; set; } = new(); public Dictionary<string, float[]> Property { get; set; } = new(); public string? Home { get; set; } public Dictionary<string, float>? Turf { get; set; } public Dictionary<string, string> Signs { get; set; } = new(); public List<Staff> Staff { get; set; } = new(); public Day? Today { get; set; } public Day? Yesterday { get; set; } public int DayNo { get; set; } public int Nev { get; set; } public int Evidence { get; set; } public float Anger { get; set; } public int Points { get; set; } public int Clothes { get; set; } public int Tough { get; set; } = 1; public int Chapters { get; set; } public List<int> Boards { get; set; } = new(); public List<string> Feats { get; set; } = new(); public Dictionary<string, float> Tallies { get; set; } = new(); public float PadLook { get; set; } = 1; public bool Rumble { get; set; } = true; public bool Invert { get; set; } public bool Shadows { get; set; } = true; public bool Sync { get; set; } public bool Auto { get; set; } = true; public bool Kmh { get; set; } public bool Full { get; set; } public float Music { get; set; } = .6f; public bool Update { get; set; } = true; public string Name { get; set; } = "Player"; public string Address { get; set; } = "127.0.0.1";
    /// What belongs to the player and not to one play-through. Everything else goes when a new game starts.
    public static readonly string[] Lasting = [nameof(Volume), nameof(Music), nameof(Voices), nameof(Radio), nameof(Subtitles), nameof(Mouse), nameof(PadLook), nameof(Rumble), nameof(Invert), nameof(Cars), nameof(Walkers), nameof(Shadows), nameof(Sync), nameof(Auto), nameof(Full), nameof(Kmh), nameof(Update), nameof(Name), nameof(Address), nameof(Tough), nameof(Off), nameof(Feats), nameof(Chapters), nameof(Slot)];
    public Settings Fresh() { var n = new Settings(); foreach (var p in Lasting) { var q = typeof(Settings).GetProperty(p)!; q.SetValue(n, q.GetValue(this)); } return n; }
    public bool Begun => Cash > 0 || Story > 0 || Points > 0 || DayNo > 0 || Garage.Count > 1 || Won.Count + Property.Count + Gnomes.Count + Boards.Count > 0;
    /// Keeps the last play-through next to the new one, in case starting again was a mistake.
    public static void SetAside() { try { System.IO.File.Copy(File, System.IO.Path.ChangeExtension(File, ".before-new-game.json"), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    /// Only for the checks: somewhere else to keep files.
    public static string? Elsewhere; static string Folder => Elsewhere ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ColleyGate"); static string File => System.IO.Path.Combine(Folder, "settings.json"); static string SlotFile(int n) => System.IO.Path.Combine(Folder, $"save-{n}.json");
    static Settings? Read(string f)
    {
        bool there = false; foreach (string q in new[] { f, f + ".bak" }) try { if (!System.IO.File.Exists(q)) continue; there = true; if (JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(q)) is { } s) return s; } catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or NotSupportedException) { }
        if (there) try { System.IO.File.Copy(f, f + ".damaged", true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return null;
    }
    /// Written beside the old file and then swapped in, so that a power cut can't leave half a save.
    bool Write(string f)
    {
        try { Directory.CreateDirectory(Folder); string t = f + ".new"; using (var o = new FileStream(t, FileMode.Create)) { JsonSerializer.Serialize(o, this); o.Flush(true); } if (System.IO.File.Exists(f)) System.IO.File.Replace(t, f, f + ".bak"); else System.IO.File.Move(t, f); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    /// What is in a save that isn't being played.
    public static Settings? Peek(int n) => Read(SlotFile(n));
    /// Puts this game away and gets another one out, or starts one if there is nothing there. Options and achievements come along.
    public bool SwitchTo(int n)
    {
        if (n == Slot || n < 1 || n > Slots || !Write(SlotFile(Slot))) return false; var to = Read(SlotFile(n)) ?? new(); foreach (var p in Lasting) { var q = typeof(Settings).GetProperty(p)!; q.SetValue(to, q.GetValue(this)); } to.Slot = n; return to.Write(File);
    }
    public static Settings Load() { var s = Read(File) ?? new(); s.Slot = Math.Clamp(s.Slot, 1, Slots); return s; }
    public void Save() => Write(File);
}

/// Simulation state: no graphics, so the self-test can run it headless.
public sealed partial class Sim
{
    public readonly Map Map; public readonly World World; public readonly Traffic Traffic; public readonly People People; public readonly Sky Sky = new(); public readonly Audio Audio = new();
    public readonly List<Vehicle> Parked = new(); readonly Dictionary<(int, int), List<Vehicle>> grid = new(); readonly List<Vehicle> loose = new();
    public Vehicle? Car; public Vector2 Pos, Vel; public float Yaw, LookYaw, LookPitch = -.08f, Y, Vy, Phase, Walk; public bool Grounded = true, Headlights, FirstPerson; public string Toast = ""; public float ToastT, Shake, SinceLook; public Vector2 Start; public int Weather; public float TimeScale = 60; float stepAcc;
    public Online? Online; public readonly Project Project; public IEnumerable<Vehicle> RemoteCars => Online == null ? [] : Online.Others.Values.Where(o => o.Car != null).Select(o => o.Car!);
    static (int, int) G(Vector2 p) => ((int)MathF.Floor(p.X / 30), (int)MathF.Floor(p.Y / 30));
    public Sim(Font font, string? content = null)
    {
        Project = Project.Open(content);
        Map = new(); World = new(Map, font); Traffic = new(Map, World); People = new(Map, World); var r = new Random(4);
        foreach (var c in Map.J.parked) { double k = r.NextDouble(); var v = new Vehicle(Models.Specs[k < .40 ? 0 : k < .52 ? 7 : k < .70 ? 1 : k < .87 ? 2 : k < .93 ? 9 : 3], Map.V(c), c[2] == 0 ? 0 : M.Yaw(new(MathF.Sin(c[2]), MathF.Cos(c[2]))) + (r.Next(3) == 0 ? M.Pi : 0), Traffic.Colours[r.Next(Traffic.Colours.Length)]); if (Map.Push(v.Circle(0), v.Rad - .1f).Length() + Map.Push(v.Circle(2), v.Rad - .1f).Length() > .3f) continue; v.Snap(Map); Park(v); }
        // start on the pavement outside the game shop, with a car waiting at the kerb
        var (shop, face) = Map.FindSign("Dusty Pixel") ?? (Vector2.Zero, Vector2.UnitY); Edge? be = null; float bd = 1e9f, bs = 0; Path? bp = null; foreach (var e in Map.Edges) if (e.Drivable) { var p = new Path(e.Pts); for (float s = 0; s < p.Len; s += 1) { float d = Vector2.Distance(p.Pos(s, out _), shop + face * 6); if (d < bd) { bd = d; be = e; bs = s; bp = p; } } }
        var mid = bp!.Pos(bs, out var dir); var toShop = -face; var rt = M.RightOf(dir); float sd = Vector2.Dot(toShop, rt) > 0 ? 1 : -1; Pos = shop + face * 1.3f; Start = Pos; LookYaw = Yaw = M.Yaw(toShop) + .5f; Y = Map.Ground(Pos);
        var hd = sd < 0 ? dir : -dir; var cp = mid + rt * sd * (be!.w / 2 - 1.0f) + hd * 7; Kerb = cp; KerbYaw = M.Yaw(hd); KerbIn = rt * sd; var car = new Vehicle(Models.Spec(CarKind.Nova), cp, M.Yaw(hd), DealFor(CarKind.Nova).Paint); car.Snap(Map); Park(car); Mine = car; for (int i = 0; i < Parked.Count; i++) Parked[i].Id = i; Sky.Hour = 14.5f; Sky.Update(); PlaceBooths(); ApplyScene();
        Roads = new(Map); Police = new(this); PlaceTown(); PlaceJunk(); FindRaces(); PlaceLocals(); PlaceHosts(); PlaceProperty(); ApplyScene(); PlaceGnomes(); PlaceExtras(); Fill(); Modules = new(this); BuiltIn();
    }
    /// Where the first car waits, and which way the pavement is.
    public Vector2 Kerb, KerbIn; public float KerbYaw;
    public void Fill() { for (int i = 0; i < 400 && Traffic.Cars.Count < 62; i++) Traffic.Spawn(Focus, 25, 380); for (int i = 0; i < 400 && People.All.Count < 110; i++) People.Spawn(Focus, 6, 155, null); }
    /// Collision for everything placed in the editor.
    public void ApplyScene()
    {
        var walls = new List<Seg>(); var round = new List<Vector3>(); var sizes = new Dictionary<string, (Vector3, Vector3)?>();
        foreach (var e in Project.Scene.Entities)
        {
            if (e.Kind != "model" || Project.Scene.Def(e.Model) is not { } d || d.Collision == Collide.None) continue; if (!sizes.TryGetValue(e.Model, out var s)) { try { var a = new ModelAsset(Gltf.Load(Project.PathOf(d)), d, false); s = (a.Min, a.Max); } catch (Exception) { s = null; } sizes[e.Model] = s; }
            if (s is not { } z || SceneView.Footprint(e, z.Item1, z.Item2, Map.Ground(new(e.X, e.Z))) is not { } f) continue; var c = f.corners; if (d.Collision == Collide.Round) round.Add(new(e.X, e.Z, (Vector2.Distance(c[0], c[1]) + Vector2.Distance(c[1], c[2])) / 4)); else for (int i = 0; i < 4; i++) walls.Add(new(c[i], c[(i + 1) % 4], f.top));
        }
        foreach (var b in Booths) round.Add(new(b.At.X, b.At.Y, .52f)); foreach (var b in Places) round.Add(new(b.At.X, b.At.Y, .12f)); Map.SetProps(walls, round);
    }
    /// Moves the player to one of the editor's spawn points, or beside the usual start.
    public Interior? In; public bool Inside;
    /// Out of any building, with its doors forgotten.
    /// The building that can be seen into, if any door of it is open or the player is inside.
    public Interior? Showing => In is { } q && (Inside || q.Doors.Any(l => l.Open > 0)) ? q : null;
    public void Leave() { In = null; Inside = false; Indoors.Clear(); }
    /// The door within reach, if any. It has no Leaf until its building has been opened up.
    public (DoorRef door, Interior.Leaf? leaf)? DoorAt() { if (Car != null) return null; if (In?.NearDoor(Pos, Y) is { } l && (Inside || Vector2.Dot(Pos - l.Ref.At, l.Ref.Out) > -.1f)) return (l.Ref, l); if (Inside) return null; return World.NearDoor(Pos, Y) is { } d ? (d, In?.Doors.Find(x => x.Ref.Door == d.Door)) : null; }
    public void UseDoor()
    {
        if (DoorAt() is not { } d) return; var l = d.leaf; if (l == null) { In = Interior.For(World, d.door); l = In.Doors.Find(x => x.Ref.Door == d.door.Door); } if (l == null || l.Locked) { Say("It's locked"); return; }
        l.Want = !l.Want; Audio.Thud(.12f); Online?.Door(l.Ref, l.Want);
    }
    public void OpenDoor(DoorRef d) { In = Interior.For(World, d); foreach (var l in In.Doors) if (l.Ref.Door == d.Door) { l.Want = true; l.Open = 1; } }
    void StepDoors(float dt)
    {
        if (In == null) return; bool any = Inside; foreach (var l in In.Doors)
        {
            float far = Vector2.Distance(Focus, l.Ref.At); if (!Inside && far > 25) l.Want = false; float to = l.Want ? 1 : 0; var q = Pos - l.Ref.At; bool inWay = Car == null && MathF.Abs(Vector2.Dot(q, l.Ref.Out)) < .5f && MathF.Abs(M.Cross(q, l.Ref.Out)) < l.Ref.Door.Width / 2 + .1f;
            if (to > l.Open || !inWay) l.Open = to > l.Open ? MathF.Min(to, l.Open + dt * 2.6f) : MathF.Max(to, l.Open - dt * 2.6f); any |= l.Open > 0 || far < 6;
        }
        if (!any) Leave();
    }
    public void Spawn(int n) { Leave(); var l = Project.Scene.Entities.Where(e => e.Kind == "spawn").ToList(); if (l.Count > 0) { var e = l[n % l.Count]; Pos = new(e.X, e.Z); LookYaw = Yaw = e.Yaw * M.Pi / 180; } else Pos = Start + M.Right(Yaw) * (n % 8) * .8f; Pos += Map.Push(Pos, .35f); Y = Map.Ground(Pos); Vel = default; }
    public void RemoveVehicle(int id) { var v = Parked.Find(x => x.Id == id); if (v != null) { Unpark(v); loose.Remove(v); } if (Car?.Id == id) Car = null; }
    public void PlaceVehicle(int id, CarKind k, Vector3 col, Vector2 p, float yaw) { if (Car?.Id == id) return; RemoveVehicle(id); var v = new Vehicle(Models.Specs[(int)k], p, yaw, col) { Id = id }; v.Snap(Map); Park(v); }
    public void Eject(int id) { if (Car?.Id != id) return; Pos = Car.Pos + Car.R * (Car.S.Wid / 2 + .6f); Car = null; Vel = default; Y = Map.Ground(Pos); Say("Someone else got in first"); }
    public void MoveTo(Vector2 p) { Leave(); if (Car != null) { Car.Pos = p; Car.Vel = default; Car.Snap(Map); } Pos = p; Vel = default; Y = Map.Ground(p); }
    void Park(Vehicle v) { Parked.Add(v); var k = G(v.Pos); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new(); l.Add(v); }
    public void Unpark(Vehicle v) { Parked.Remove(v); foreach (var l in grid.Values) if (l.Remove(v)) break; }
    public IEnumerable<Vehicle> ParkedNear(Vector2 p, float r = 30) { var (x, z) = G(p); int n = (int)MathF.Ceiling(r / 30); for (int i = -n; i <= n; i++) for (int k = -n; k <= n; k++) if (grid.TryGetValue((x + i, z + k), out var l)) foreach (var v in l) yield return v; }
    public Vector2 Focus => Car?.Pos ?? Pos; public void Say(string s) { Toast = s; ToastT = 3; }
    public Vehicle? Usable() { Vehicle? b = null; float bd = 3.4f; foreach (var v in ParkedNear(Pos).Concat(Playing ? Traffic.Cars.Where(t => t.Speed < 7).Select(t => t.V) : [])) { if (v.Wreck) continue; float d = MathF.Max(0, Vector2.Distance(v.Pos, Pos) - v.S.Len * .3f); if (d < bd) { bd = d; b = v; } } return b; }
    public void Enter(Vehicle v) { Leave(); if (Traffic.Cars.Find(t => t.V == v) is { } owned) { Traffic.Take(owned); v.Vel = default; People.Turfed(v.Pos + v.R * (v.S.Wid / 2 + .7f), v.Pos); Offend(.22f); Say("Oi, that's my car!"); } Unpark(v); loose.Remove(v); Car = v; Online?.Took(v); LookYaw = v.Yaw; LookPitch = -.1f; SinceLook = 9; Modules.Raise(new CarEntered(v)); }
    public bool Exit()
    {
        var v = Car!; if (v.Speed > 4) { Say("Slow down first"); return false; } foreach (float s in new[] { 1f, -1f }) { var p = v.Pos + v.R * s * (v.S.Wid / 2 + .55f); if (Map.Push(p, .35f) != Vector2.Zero) continue; v.Vel = default; v.W = 0; v.Throttle = 0; v.Braking = v.Boosting = false; v.Drift = v.Slip = 0; Park(v); Online?.Parked(v); Car = null; Pos = p; Vel = default; Y = Map.Ground(p); Vy = 0; Yaw = v.Yaw; LookYaw = v.Yaw; LookPitch = -.08f; Modules.Raise(new CarLeft(v)); return true; }
        Say("No room to open the door"); return false;
    }
    public void ResetCar()
    { if (Car == null) { if (Online != null) { Say("Not while playing online"); return; } Leave(); Pos = Start; Y = Map.Ground(Pos); return; } Path? b = null; float bd = 1e9f, bs = 0; if (Race is { Finished: < 0 } rc) { b = rc.P; bs = MathF.Max(0, rc.D - 2); b.Pos(bs, out var rd); Car.Yaw = M.Yaw(rd); } else foreach (var e in Map.Edges) { if (!e.Drivable) continue; var p = new Path(e.Pts); for (float s = 0; s < p.Len; s += 3) { float d = Vector2.Distance(p.Pos(s, out _), Car.Pos); if (d < bd) { bd = d; b = p; bs = s; } } } var q = b!.Pos(bs, out var dir); if (Vector2.Dot(dir, Car.F) < 0) dir = -dir; Car.Pos = q - M.RightOf(dir) * 1.5f; Car.Yaw = M.Yaw(dir); Car.Vel = default; Car.Drift = 0; Car.W = 0; Car.Snap(Map); }
    public void SetWeather(int w) { Weather = w; Say(w switch { 0 => "Clear", 1 => "Overcast", _ => "Rain" }); }

    public void Update(float dt, Controls c, bool cull = true)
    {
        dt = MathF.Min(dt, .1f); Standard(); if (Frozen) { float ly = c.Look.X, lp = c.Look.Y; c = new() { Look = new(ly, lp) }; } if (Race is { Count: > 0 } && Car != null) { c.Move.X = 0; c.Move.Y = MathF.Min(0, 0); c.Use = c.Swap = c.Reset = c.Boost = false; } ToastT -= dt; Shake *= MathF.Exp(-5 * dt); Sky.Hour = (Sky.Hour + dt * TimeScale / 3600) % 24; float k = M.Damp(.5f, dt); Sky.Cloud += ((Weather == 0 ? .35f : 1) - Sky.Cloud) * k; Sky.Rain += ((Weather == 2 ? 1 : 0) - Sky.Rain) * k; Sky.Wet += ((Weather == 2 ? 1 : 0) - Sky.Wet) * M.Damp(Weather == 2 ? .25f : .04f, dt); Sky.Update();
        now = c; if (Seated) c = new(); if (c.Use) { if (Modules.Use()) { } else if (Failed != null && !Frozen) Retry(); else if (JobHere() != null) Talk(); else if (AtPit) FightNight(); else if (HostHere() is { } host && (Car == null || Car.Speed < 6)) Challenge(host); else if (Car != null) Exit(); else if (BoothHere() is { } booth) Calling = booth; else if (PlaceHere() is { } plot) { Visiting = plot; Page = ""; Lettering = false; Vel = default; } else { var v = Inside ? null : Usable(); var d = DoorAt(); if (v != null && d is { } q && Vector2.Distance(q.door.At, Pos) < MathF.Max(0, Vector2.Distance(v.Pos, Pos) - v.S.Wid / 2)) v = null; if (v != null) Enter(v); else if (d != null) UseDoor(); } } if (c.View) FirstPerson = !FirstPerson; if (c.Reset) ResetCar(); if (c.Lights) Headlights = !Headlights; if (c.Cab) ToggleCab();
        if (c.Swap && Playing && !FreeSwap) Say("Find a phone box to change your car"); else if (c.Swap && Car != null) { if (Car.Speed > 3) Say("Stop to change vehicle"); else { var s = Models.Specs[((int)Car.S.Kind + 1) % Models.Specs.Length]; if (s.Kind == CarKind.Police && !FreeSwap) s = Models.Spec(CarKind.Mini); Car = new Vehicle(s, Car.Pos, Car.Yaw, s.Kind == CarKind.Bus ? new(.62f, .06f, .1f) : Car.Colour) { Id = Car.Id, Hp = Car.Hp, Boost = Car.Boost }; Car.Snap(Map); Car.Collide(Map); Say(s.Name); } }
        if (Sprawl > 0) { Sprawl -= dt; c = new() { Look = c.Look }; } Stance(dt, ref c); SinceLook = c.Look.LengthSquared() > 0 ? 0 : SinceLook + dt; LookYaw = M.Wrap(LookYaw + c.Look.X); LookPitch = M.Clamp(LookPitch + c.Look.Y, -1.25f, 1.2f);
        int n = Math.Max(1, (int)MathF.Ceiling(dt * 120)); float h = dt / n; // even substeps: no accumulator, so no judder
        for (int i = 0; i < n; i++) { if (Car != null) StepCar(h, c); else if (!Flying) StepFoot(h, c); StepDoors(h); if (i % 2 == 0 || i == n - 1 && n % 2 == 1) StepOthers(i % 2 == 0 && i < n - 1 ? h * 2 : h); for (int q = loose.Count - 1; q >= 0; q--) { var v = loose[q]; v.Slide(Map, h); if (v.Speed < .05f && MathF.Abs(v.W) < .05f) { loose.RemoveAt(q); Unpark(v); Park(v); } } }
        hid = cull ? p => Vector2.Dot(M.Norm(p - Focus), M.Fwd(LookYaw)) < .2f || Map.Blocked(Focus, p) : null; Modules.IsOnline = Online != null; Modules.Update(dt);
    }
    /// Keeps the street busy behind the title without the game itself moving on.
    public void Idle(float dt, Vector2 at, List<(Vector2 a, Vector2 b, float r, object o)> inWay)
    { int n = Math.Clamp((int)MathF.Ceiling(dt * 60), 1, 6); for (int i = 0; i < n; i++) { Traffic.Update(dt / n, at, inWay, p => Vector2.Distance(p, at) > 75); People.Update(dt / n, at, p => Vector2.Distance(p, at) > 45, []); } }
    void Streets(float dt)
    {
        ShutRoads(); HostsTick(dt); var obs = new List<(Vector2 a, Vector2 b, float r, object o)>(); if (Car != null) obs.Add(Traffic.Obs(Car)); else obs.Add((Pos, Pos, .5f, this)); foreach (var v in ParkedNear(Focus, 60)) if (Map.SurfaceAt(v.Pos) == Surf.Road) obs.Add(Traffic.Obs(v)); foreach (var p in People.All) if (Map.SurfaceAt(p.Pos) == Surf.Road) obs.Add((p.Pos, p.Pos, .5f, p)); foreach (var v in Hunters()) obs.Add(Traffic.Obs(v)); foreach (var o in Police.Officers) obs.Add((o.P.Pos, o.P.Pos, .5f, o));
        Traffic.Update(dt, Focus, obs, hid); People.Update(dt, Focus, hid, Traffic.Cars.Select(x => x.V).Concat(Car != null ? [Car] : []).Concat(Hunters()));
    }
    void StepCar(float dt, Controls c)
    {
        var v = Car!; float was = v.Drift; v.Drive(Map, dt, v.Hp <= 0 ? 0 : c.Move.Y, c.Move.X, c.Hand || Race is { Count: > 0 }, MathF.Max(Sky.Wet, Sky.Snow * 1.5f), c.Boost && Playing); float hit = v.ImpactOut; v.ImpactOut = 0; if (v.S.Bike) { Wheelie(v, dt, c); if (v != Car) return; } if (v.Landed > 2.5f) { Audio.Thud(v.Landed / 12); Shake = MathF.Max(Shake, MathF.Min(v.Landed * .02f, .2f)); } v.Landed = 0;
        if (v.Drift != 0) DriftShown = v.DriftPts; else if (was != 0) { if (v.DriftPts > 60 && hit < 3) { LastDrift = v.DriftPts; LastDriftT = 2.2f; Modules.Raise(new Drifted(v.DriftPts)); Slid += v.DriftPts; Best_("Best drift", v.DriftPts); if (Playing) Cash += (int)(v.DriftPts / 100); } DriftShown = 0; } RunOver(v, Playing);
        foreach (var t in Traffic.Cars) { float q = Vehicle.Collide(v, t.V); if (q > .5f) { t.Stun = MathF.Max(t.Stun, 1.2f + MathF.Min(q * .2f, 2)); hit = MathF.Max(hit, q); if (q > 4) { Damage(t.V, (q - 4) * 3); Offend(MathF.Min(.03f + q * .006f, .16f)); } } }
        foreach (var o in Hunters()) { float q = Vehicle.Collide(v, o); if (q > .5f) { hit = MathF.Max(hit, q); if (q > 4) { Damage(o, (q - 4) * (o == Quarry && Job?.Now.What != Do.Stop ? 6 : 2.2f)); if (Police.Cars.Any(z => z.V == o)) Offend(MathF.Min(q * .008f, .15f)); } } }
        foreach (var o in RemoteCars) hit = MathF.Max(hit, Vehicle.Collide(v, o));
        List<Vehicle>? wake = null; foreach (var p in ParkedNear(v.Pos)) { float q = Vehicle.Collide(v, p); if (q > 0) { hit = MathF.Max(hit, q); if (!loose.Contains(p)) (wake ??= new()).Add(p); } } if (wake != null) loose.AddRange(wake);
        if (hit > 6 && Playing) Damage(v, (hit - 6) * 1.2f); if (hit > 4) Modules.Raise(new Crashed(v, hit)); if (hit > 7.5f && v.S.Bike && Playing) { Thrown(v, hit); return; } if (hit > 7) Show(FxKind.Pow, new(v.Pos.X + v.F.X * 2, v.Y + 1.6f, v.Pos.Y + v.F.Y * 2), default, 1.3f, hit > 14 ? "CRUNCH!" : "WHAM!"); if (hit > 1.2f) { Audio.Thud(hit / 11); Shake = MathF.Max(Shake, MathF.Min(hit * .02f, .3f)); } Pos = v.Pos; Y = v.Y; if (SinceLook > .9f && v.Speed > 1.5f) { LookYaw = M.Wrap(LookYaw + M.Wrap(v.Yaw + (v.Forward < -1.5f ? M.Pi : M.Clamp(v.W * .10f, -.14f, .14f) - (v.Drift != 0 ? v.Drift * v.SlideAngle * .62f : 0)) - LookYaw) * M.Damp(v.Drift != 0 ? 5 : 7.5f, dt)); LookPitch += (-.1f - LookPitch) * M.Damp(2, dt); }
    }
    public float DriftShown, LastDrift, LastDriftT;
    /// Police and racers: the same physics as the player's car.
    void StepOthers(float dt)
    {
        if (Police.Cars.Count == 0 && Race == null && Quarry == null && Wheelmen.Count == 0) return; var near = Traffic.Cars.Select(t => t.V).Concat(Hunters()).Append(Car!).Where(v => v != null).ToList();
        void One(Vehicle v, (float t, float s) c, bool boost) { if (v.Wreck) return; if (v.Hp <= 0) c = (0, 0); v.Drive(Map, dt, c.t, c.s, false, Sky.Wet, boost); v.ImpactOut = v.Landed = 0; foreach (var t in Traffic.Cars) { float q = Vehicle.Collide(v, t.V); if (q > .5f) t.Stun = MathF.Max(t.Stun, 1.5f); } List<Vehicle>? wake = null; foreach (var p in ParkedNear(v.Pos)) if (Vehicle.Collide(v, p) > 0 && !loose.Contains(p)) (wake ??= new()).Add(p); if (wake != null) loose.AddRange(wake); }
        IEnumerable<Vehicle> Around(Vehicle v) { foreach (var o in near) if (o != v && Vector2.DistanceSquared(o.Pos, v.Pos) < 2500) yield return o; foreach (var o in ParkedNear(v.Pos + v.F * 12, 18)) if (Map.SurfaceAt(o.Pos) == Surf.Road) yield return o; }
        foreach (var c in Police.Cars) One(c.V, Police.Drive(c, dt, Around(c.V).Where(o => o != Car)), false); if (Race != null) foreach (var q in Race.Rivals) if (!q.Out) One(q.V, Drive(q, dt, Around(q.V)), q.Dr.Boost); if (Quarry is { } qv) One(qv, Flee(dt, Around(qv)), false); foreach (var w in Wheelmen.ToArray()) One(w.V, w.Think(dt, Around(w.V)), w.Boost);
        var all = Hunters().ToList(); for (int i = 0; i < all.Count; i++) for (int k = i + 1; k < all.Count; k++) { float q = Vehicle.Collide(all[i], all[k]); if (q > 3.5f && Wheelmen.Count > 1 && Knocks) { Damage(all[i], MathF.Min((q - 3.5f) * 1.7f, 14)); Damage(all[k], MathF.Min((q - 3.5f) * 1.7f, 14)); if (Vector2.Distance(all[i].Pos, Focus) < 40) Audio.Thud(q / 16); } }
    }
    /// People inside whatever is open. Homes and schools stay empty.
    public readonly List<People.Ped> Indoors = new(); Interior? staffed;
    void Company(float dt)
    {
        LastDriftT -= dt; if (In != staffed) { staffed = In; Indoors.Clear(); if (In != null && Playing && In.Kind is "shop" or "market" or "pub" or "takeaway" or "salon" or "games" or "office" or "church" && !In.Shell.Derelict) { var q = new Random(In.Shell.Id); foreach (var room in In!.Rooms.Where(z => z.Level == 0 && z.Use == In.Kind)) { int n = Math.Clamp((int)(room.Area / 14) + 1, 1, 9); for (int t = 0; t < 60 && n > 0; t++) { var p = room.Mid + new Vector2((float)q.NextDouble() - .5f, (float)q.NextDouble() - .5f) * MathF.Sqrt(room.Area) * 1.1f; if (!World.Within(room.In, p) || In.Floors.Count > 1 && Vector2.Distance(p, In.StairAt + In.StairU * In.Run / 2 + In.StairV * .45f) < In.Run / 2 + 1.5f || In.Push(p, In.Floors[0], .32f) != Vector2.Zero || In.Doors.Any(d => Vector2.Distance(d.Ref.At, p) < 1.6f) || Indoors.Any(o => Vector2.Distance(o.Pos, p) < .9f)) continue; var near = Indoors.OrderBy(o => Vector2.Distance(o.Pos, p)).FirstOrDefault(); float a = (float)q.NextDouble() * M.Tau; var d2 = near != null && Vector2.Distance(near.Pos, p) < 3 ? M.Norm(near.Pos - p) : new Vector2(MathF.Cos(a), MathF.Sin(a)); var e = People.Extra(p, d2); e.Talk = q.Next(3) > 0; Indoors.Add(e); n--; } } } }
        foreach (var p in Indoors) { p.Phase += dt * 2; if (Inside && Vector2.DistanceSquared(p.Pos, Pos) < 9) p.Dir = M.Norm(Vector2.Lerp(p.Dir, M.Norm(Pos - p.Pos), M.Damp(4, dt))); }
    }
    /// Ground under the player outdoors, counting the steps up to a door.
    float Footing() { float g = Map.Ground(Pos); return World.NearDoor(Pos, Y, 9) is { } d && World.StepHeight(d, Pos, g) is { } s && s < Y + .6f ? s : g; }
    void StepFoot(float dt, Controls c)
    {
        var f = M.Fwd(LookYaw); var r = M.Right(LookYaw); var want = f * c.Move.Y + r * c.Move.X; float l = want.Length(); if (l > 1) want /= l; want *= Aiming ? 2.4f : c.Run ? 6.2f : 2.1f; Vel += (want - Vel) * M.Damp(Grounded ? 11 : 2, dt); Pos += Vel * dt; float g; if (Inside) { Pos += In!.Push(Pos, Y); if (!In.Contains(Pos)) Inside = false; } else { g = Footing(); bool gap = In != null && In.Doors.Any(l => l.Open >= .6f && Vector2.Distance(l.Ref.At, Pos) < l.Ref.Door.Width / 2 + 1); float rad = gap ? Interior.Radius : .32f; Pos += Map.Push(Pos, rad, MathF.Max(0, Y - g), In != null ? In.Shell.Id : -2); if (In != null) { Pos += In.PushOutside(Pos, rad); if (gap && In.Contains(Pos)) Inside = true; } }
        if (Inside && MathF.Abs(Y - In!.Floors[0]) < 1) foreach (var p in Indoors) { var d = Pos - p.Pos; float q = d.Length(); if (q < .5f && q > .001f) Pos += d / q * (.5f - q); } if (!Inside) foreach (var v in ParkedNear(Pos).Concat(Traffic.Cars.Select(t => t.V)).Concat(RemoteCars).Concat(Hunters())) { if (Vector2.DistanceSquared(v.Pos, Pos) > 64) continue; for (int i = 0; i < v.Circles; i++) { var d = Pos - v.Circle(i); float q = d.Length(), rr = v.Rad + .3f; if (q < rr && q > .001f) Pos += d / q * (rr - q); } }
        g = Inside ? In!.FloorAt(Pos, Y) : Footing(); if (Grounded && c.Jump) { var ahead = Pos + M.Norm(want.LengthSquared() > .01f ? want : f) * .4f; bool fence = !Inside && Map.Push(ahead, .3f, .84f) != Vector2.Zero && Map.Push(ahead, .3f, 1.8f) == Vector2.Zero; Vy = fence ? 7.5f : 4.6f; Grounded = false; } if (Grounded) Y += (g - Y) * M.Damp(18, dt); else { Vy -= 12.5f * dt; Y += Vy * dt; if (Y <= g) { Y = g; Vy = 0; Grounded = true; Audio.Step(); } }
        float sp = Vel.Length(); if (Aiming) Yaw = M.Wrap(Yaw + M.Wrap(LookYaw - Yaw) * M.Damp(20, dt)); if (sp > .3f) { if (!Aiming) Yaw = M.Wrap(Yaw + M.Wrap(M.Yaw(Vel) - Yaw) * M.Damp(12, dt)); Phase += sp * dt * (sp > 3 ? 2.5f : 5f); if (Grounded) { stepAcc += sp * dt; if (stepAcc > (sp > 3 ? 1.25f : .75f)) { stepAcc = 0; Audio.Step(); } } } Walk += (MathF.Min(sp / 1.6f, 1.5f) - Walk) * M.Damp(10, dt);
    }
    void Sound(Controls c) { var a = Audio; a.EngineVol = Car != null ? .55f : 0; a.Rpm = Car?.Rpm ?? 700; a.Load = Car?.Throttle ?? 0; a.Skid = Car?.Slip ?? 0; a.Wind = .12f + (Car != null ? M.Clamp(Car.Speed / 40, 0, 1) * .8f : 0); a.Rain = Sky.Rain * (Inside ? .25f : Car != null && FirstPerson ? .5f : .8f); if (Inside) a.Wind *= .3f; a.Horn = c.Horn && Car != null ? 1 : 0; a.HornKind = Car?.Look?[3] ?? (Car?.S.Kind == CarKind.IceCream ? 4 : Car?.S.Bike == true ? 5 : 0); a.Turbo = Car is { Boosting: true } ? 1 : 0; a.Siren = Wanted && Police.Cars.Count > 0 ? M.Clamp(1.1f - Police.Cars.Min(q => Vector2.Distance(q.V.Pos, Focus)) / 170, 0, 1) * (Inside ? .4f : 1) : Duty && Job != null && Car?.S.Kind == CarKind.Police ? .45f : 0; a.Night = Sky.Night; }
}

public sealed partial class App
{
    readonly NativeWindow win; readonly Renderer rend; readonly Ui ui; readonly Font font; readonly Sim sim; readonly Settings set; readonly InstancedMesh[] cars, carsFar; readonly InstancedMesh wheel, bulb; float time, fps = 60, camDist, menuT; bool titleCam; bool paused = true, bigMap, debug, title = true; int sel; Vector3 eye; string street = ""; float streetT; float fov = 1.05f; readonly bool offscreen; readonly SceneView scene; DateTime sceneStamp; float sceneCheck; int typing; string typed = ""; public static readonly Vector3[] TeamColours = [new(.13f, .17f, .5f), new(.72f, .12f, .08f), new(.10f, .48f, .18f), new(.85f, .55f, .05f), new(.42f, .14f, .55f), new(.05f, .50f, .55f), new(.80f, .30f, .50f), new(.30f, .20f, .12f)];
    public App(int w, int h, bool offscreen, string? content = null, bool straight = false)
    {
        this.straight = straight;
        this.offscreen = offscreen; set = offscreen ? new() : Settings.Load();
        win = new NativeWindow(new NativeWindowSettings { Title = "Colley Gate", ClientSize = new(w, h), API = ContextAPI.OpenGL, APIVersion = new(4, 5), Profile = ContextProfile.Core, Flags = ContextFlags.ForwardCompatible, StartVisible = false, Vsync = VSyncMode.Off, DepthBits = 0 });
        win.Context.MakeCurrent(); if (!offscreen) { GL.ClearColor(.07f, .08f, .09f, 1); GL.Clear(ClearBufferMask.ColorBufferBit); win.Context.SwapBuffers(); win.IsVisible = true; }
        font = new Font(); Detailed.Type = font; rend = new Renderer { Font = font }; ui = new Ui(font); rend.SignTexture = ui.HandTexture; sim = Loaded(() => new Sim(font, content)); WatchStreet(); scene = new(sim.Project, sim.World.Height); sceneStamp = Stamp(); sim.Cash = set.Cash; sim.Story = Math.Max(0, set.Chapters < 2 ? Math.Min(10, set.Story) : set.Story); foreach (int q in set.Gnomes) sim.Found.Add(q); foreach (var q in set.Won) sim.Won.Add(q); foreach (var q in set.Garage) if (Sim.Deals.Any(d => d.Kind == q)) sim.Owned.Add(q); foreach (var q in set.Broken) sim.Broken.Add(q); foreach (var (q, i) in set.Spray) sim.Spray[q] = i; foreach (var (q, f) in set.Parts) if (f != null) sim.Fitted[q] = f; if (sim.Mine != null) sim.Mine.Colour = sim.PaintOf(sim.Mine.S.Kind); sim.Broken.Remove(CarKind.Nova); sim.Restore(set); foreach (var (bk, bt) in set.Best) sim.Best[bk] = bt; Splash(.9f); sim.World.Upload(); cars = Models.Specs.Select(s => new InstancedMesh(Detailed.Car(s))).ToArray(); carsFar = Models.Specs.Select(s => new InstancedMesh(Detailed.Car(s, true))).ToArray(); ComicMeshes(); wheel = new(Models.Wheel()); var b = new MeshBuilder(); b.Blob(default, new(.085f), 2, ~0u, Mat.Glow); bulb = new(b); MapTexture(); Apply();
    }
    DateTime Stamp() => File.Exists(sim.Project.WorldFile) ? File.GetLastWriteTimeUtc(sim.Project.WorldFile) : default;
    /// Picks up changes saved in the editor while the game is running.
    void WatchScene(float dt) { if ((sceneCheck -= dt) > 0) return; sceneCheck = .5f; var t = Stamp(); if (t == sceneStamp) return; sceneStamp = t; try { sim.Project.Load(); scene.Reset(); sim.ApplyScene(); sim.Say("World updated from the editor"); } catch (Exception e) when (e is IOException or JsonException or InvalidDataException) { sim.Say("Could not read the world file"); } }
    void HostGame(int port = Online.Port) { sim.Online?.Dispose(); sim.Online = null; try { var o = Online.Host(sim, set.Name, port); sim.Say($"Hosting on port {o.BoundPort}"); } catch (System.Net.Sockets.SocketException) { sim.Say("That port is already in use"); } Apply(); }
    void JoinGame(string a) { sim.Online?.Dispose(); sim.Online = null; Online.Join(sim, set.Name, a); sim.Say("Connecting to " + a); Apply(); }
    void LeaveGame() { sim.Online?.Dispose(); sim.Online = null; Apply(); }
    void Network() { if (sim.Online is not { } o) return; bool was = o.Connecting; o.Update(); if (was && !o.Connecting && o.Ended == null && sim.Car == null) sim.Spawn(o.Me); if (o.Ended is { } why) { LeaveGame(); sim.Say(why); } }
    void Apply() { sim.Traffic.Target = sim.Online != null ? 0 : set.Cars; sim.People.Target = sim.Online != null ? 0 : set.Walkers; sim.Audio.Master = set.Volume; sim.Audio.Mouths = set.Voices; sim.Captions = set.Subtitles; sim.Add_On<Wireless>().Volume = set.Radio; if (!offscreen) { win.VSync = set.Sync ? VSyncMode.On : VSyncMode.Off; var ws = set.Full ? WindowState.Fullscreen : WindowState.Normal; if (set.Full != (win.WindowState == WindowState.Fullscreen)) win.WindowState = ws; } }
    /// One minimap colour per Surf.
    public static readonly byte[][] MapColours = [[205, 207, 168], [74, 66, 62], [196, 184, 156], [188, 176, 150], [198, 188, 164], [170, 150, 116], [112, 152, 164], [146, 166, 124], [214, 206, 160], [150, 128, 112]];
    void MapTexture()
    { // surface raster at 1 m per pixel with building footprints drawn over it
        var m = sim.Map; int w = m.SW / 2, h = m.SH / 2; var px = new byte[w * h * 3]; byte[][] pal = MapColours; for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) { var c = pal[m.Surface[z * 2 * m.SW + x * 2]]; c.CopyTo(px, (z * w + x) * 3); }
        foreach (var b in m.J.buildings) { byte[] c = b.k switch { "shop" => [190, 62, 40], "civic" => [84, 92, 128], "shed" => [150, 142, 130], _ => [168, 138, 112] }; var P = b.p; float z0 = P.Min(p => p[1]) + m.HZ, z1 = P.Max(p => p[1]) + m.HZ; for (int z = Math.Max(0, (int)z0); z <= Math.Min(h - 1, (int)z1); z++) { float y = z + .5f - m.HZ; var xs = new List<float>(); for (int i = 0; i < P.Length; i++) { var a = P[i]; var q = P[(i + 1) % P.Length]; if (a[1] <= y != q[1] <= y) xs.Add(a[0] + (y - a[1]) / (q[1] - a[1]) * (q[0] - a[0])); } xs.Sort(); for (int i = 0; i + 1 < xs.Count; i += 2) for (int x = Math.Max(0, (int)(xs[i] + m.HX + .5f)); x < Math.Min(w, xs[i + 1] + m.HX); x++) c.CopyTo(px, (z * w + x) * 3); } }
        ui.MapTexture = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, ui.MapTexture); GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgb8, w, h, 0, PixelFormat.Rgb, PixelType.UnsignedByte, px); GL.GenerateMipmap(GenerateMipmapTarget.Texture2D); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)All.LinearMipmapLinear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)All.Linear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)All.ClampToEdge); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)All.ClampToEdge);
    }

    // ------------------------------------------------------------ main loop
    PadInput pad = new(new Pad(false)); 
    bool Hit(Keys x) => win.KeyboardState.IsKeyPressed(x) || pad.Keys_.Contains(x);
    PadInput.On Where => typing > 0 ? PadInput.On.Typing : paused ? PadInput.On.Menu : photoing ? PadInput.On.Photo : sim.Visiting != null ? PadInput.On.Page : sim.Talking != null ? PadInput.On.Talk : sim.Calling != null ? PadInput.On.Phone : bigMap ? PadInput.On.Map : bag ? PadInput.On.Bag : sim.Car != null ? PadInput.On.Car : PadInput.On.Foot;
    void PollPad(float dt)
    {
        bool gone = !pad.Pad.Poll(dt, win.IsFocused || pad.Pad.Source != null); if (gone && Prompt.Pad) { Prompt.Pad = false; if (!paused) { paused = true; sim.Say("Controller unplugged"); } }
        pad.Read(Where, dt, bigMap, sim.Failed != null, title && pages.Count < 2, sim.Seated); if (pad.Pad.Active) Prompt.Pad = true; else if (win.KeyboardState.IsAnyKeyDown || win.MouseState.IsAnyButtonDown || win.MouseState.Delta.LengthSquared > 16) Prompt.Pad = false;
        if (typing > 0 && pad.Pad.Nav != default) typed = PadInput.Spell(typed, pad.Pad.Nav, typing == 3 ? 22 : typing == 2 ? 16 : 60);
    }
    readonly float[] beat = new float[9]; int beats; float owed;
    /// Frame times wobble by a millisecond or two even when the picture changes at a steady rate, and moving things by the raw figure makes them shiver. This uses the typical recent frame instead, and pays back the difference slowly so the clock never drifts.
    float Even(float raw)
    {
        beat[beats++ % beat.Length] = raw; if (beats < beat.Length) return raw; Span<float> s = stackalloc float[9]; beat.CopyTo(s); s.Sort(); float typical = s[4]; if (raw > typical * 1.9f || raw < typical * .4f) { owed = 0; return raw; } /* a real hitch */
        owed += raw - typical; float pay = Math.Clamp(owed, -typical * .06f, typical * .06f); owed -= pay; return typical + pay;
    }
    public void Run(string[] args)
    {
        Scripting(); Args(args); steam = Steam.Start(); updates = Updates.Make(args); if (set.Update) updates?.Start(); bool told = false; win.TextInput += e => { if (typing > 0 && typed.Length < 60) typed += e.AsString; }; sim.Audio.Start(); var sw = Stopwatch.StartNew(); double last = 0; bool grabbed = false; pad = new(new Pad()); sim.Audio.Song = TitleTune(); if (straight) { Begin(); Wipe(null, true); } else ToTitle(true); Apply(); var drill = PadDrill.From(args); if (drill != null) { pad.Pad.Source = drill.Read; pad.Pad.Scan(); }
        while (!ShouldClose())
        {
            win.NewInputFrame(); NativeWindow.ProcessWindowEvents(false); double now = sw.Elapsed.TotalSeconds; float dt = Even((float)Math.Min(now - last, .1)); last = now; if (!win.IsFocused && !paused && drill == null) paused = true; if (drill?.Step(dt, sim, $"{Where}{(paused ? $" {Page} row {sel}" : "")}{(bigMap ? " map" : "")}{(typing > 0 ? " " + typed : "")}{(sim.Doing is { } dg ? $" [{dg}]" : "")}", pad.Pad) == true) break; PollPad(dt); Network(); WatchScene(dt); scripts!.Poll(dt); if (!told && updates?.Now == Updater.Stage.Ready) { told = true; sim.Say($"Version {updates.Found} is ready. It goes in when you quit"); sim.ToastT = 9; }
            var k = win.KeyboardState; bool P(Keys x) => Hit(x); if (P(Keys.F11)) { set.Full = !set.Full; Apply(); } if (P(Keys.F3)) debug = !debug; if (P(Keys.F4)) panel = !panel; if (panel && !paused) PanelKeys((k.IsKeyPressed(Keys.Down) ? 1 : 0) - (k.IsKeyPressed(Keys.Up) ? 1 : 0), k.IsKeyPressed(Keys.Enter)); if (P(Keys.F12)) Snap(); bool framing = photoing; if (P(Keys.P) && !photoing && !paused && !panel && typing == 0 && sim.Visiting == null && sim.Talking == null && sim.Calling == null && sim.Doing == null) StartPhoto();
            if (photoing) { } else if (P(Keys.Escape) && typing == 3) { typing = 0; sim.Lettering = false; } else if (P(Keys.Escape) && sim.Visiting != null && !paused) sim.Visiting = null; else if (P(Keys.Escape) && sim.Talking != null && !paused) sim.Talking = null; else if (P(Keys.Escape) && sim.Calling != null && !paused) HangUp(); else if (P(Keys.Escape) && typing == 0 && !paused) { if (bigMap) bigMap = false; else if (bag) bag = false; else { paused = true; Keep(); } } bool open = !paused && !photoing && typing == 0 && sim.Visiting == null && sim.Talking == null && sim.Calling == null && !sim.Filming && !sim.Posing && sim.Playing; if (P(Keys.M) && open) OpenMap(); if (P(Keys.I) && open) OpenBag(); if (!open && !paused) bigMap = bag = false; var c = new Controls();
            if (!paused) { feats = false; pages.Clear(); } if (paused) { if (Menu(k, dt)) break; }
            else if (photoing) { if (framing) PhotoKeys(k, grabbed, dt); else Hold(); }
            else if (sim.Visiting != null && typing == 3) { TypeSign(k); }
            else if (sim.Visiting != null) PlaceKeys((P(Keys.Down) || P(Keys.S) ? 1 : 0) - (P(Keys.Up) || P(Keys.W) ? 1 : 0), P(Keys.Enter) || P(Keys.Space), P(Keys.E) || P(Keys.Backspace));
            else if (sim.Talking != null) { if (P(Keys.E) || P(Keys.Enter) || P(Keys.Space)) { sim.Hear(); sim.Audio.Click(); } }
            else if (sim.Calling != null) Phone(P(Keys.Left) || P(Keys.A) ? -1 : P(Keys.Right) || P(Keys.D) ? 1 : 0, P(Keys.Up) || P(Keys.W) ? 1 : P(Keys.Down) || P(Keys.S) ? -1 : 0, P(Keys.Enter) || P(Keys.Space), P(Keys.Backspace) || P(Keys.E), P(Keys.Tab));
            else if (bigMap) MapKeys(k, dt); else if (bag) BagKeys();
            else
            {
                float A(Keys p, Keys p2, Keys n, Keys n2) => (k.IsKeyDown(p) || k.IsKeyDown(p2) && !panel ? 1 : 0) - (k.IsKeyDown(n) || k.IsKeyDown(n2) && !panel ? 1 : 0); c.Move = new(A(Keys.D, Keys.Right, Keys.A, Keys.Left), A(Keys.W, Keys.Up, Keys.S, Keys.Down)); if (grabbed) c.Look = new Vector2(win.MouseState.Delta.X, -win.MouseState.Delta.Y) * .0022f * set.Mouse;
                c.Run = k.IsKeyDown(Keys.LeftShift); c.Jump = P(Keys.Space); c.Hand = k.IsKeyDown(Keys.Space); c.Horn = k.IsKeyDown(Keys.H); c.Use = P(Keys.E); c.View = P(Keys.V); c.Swap = P(Keys.C); c.Reset = P(Keys.R); c.Boost = c.Run; if (grabbed) { c.Fire = win.MouseState.IsButtonDown(MouseButton.Left); c.Aim = win.MouseState.IsButtonDown(MouseButton.Right); float wh = win.MouseState.ScrollDelta.Y; c.Cycle = wh > 0 ? -1 : wh < 0 ? 1 : P(Keys.Q) ? 1 : 0; } for (int q = 0; q < 4; q++) if (P(Keys.D1 + q)) c.Slot = q + 1; if (P(Keys.Backspace) && !sim.Seated) { sim.QuitJob(); sim.Failed = null; } if (P(Keys.Backspace) && sim.Race != null) { sim.EndRace(); sim.Say("Race abandoned"); } c.Cab = P(Keys.J); c.Radio = P(Keys.B); c.Lights = P(Keys.L); if (P(Keys.T)) { sim.Sky.Hour = (sim.Sky.Hour + 1) % 24; sim.Say($"{(int)sim.Sky.Hour:00}:{(int)(sim.Sky.Hour % 1 * 60):00}"); } if (P(Keys.Y)) sim.SetWeather((sim.Weather + 1) % 3); pad.Play(ref c, dt, sim.Car != null, bigMap, set.PadLook, set.Invert, sim.OnTarget, sim.Seated);
            }
            bool want = !paused && !bigMap && !bag; if (want != grabbed) { win.CursorState = want ? CursorState.Grabbed : CursorState.Normal; grabbed = want; }
            TitleTick(dt); if (sim.Dirty) { sim.Dirty = false; Keep(); } steam?.Sync(sim.Feats, dt); if (!paused && !photoing && P(Keys.N)) { if (sim.Ringing == null && pad.Keys_.Contains(Keys.N)) { if (open && !bigMap) OpenBag(); } else sim.Answer(); } if (!paused && (photoing || sim.Calling != null || sim.Talking != null || sim.Visiting != null || (bigMap || bag) && sim.Online == null)) { if (!photoing) time += dt; sim.ToastT -= dt; sim.Audio.EngineVol = sim.Audio.Skid = sim.Audio.Horn = sim.Audio.Siren = sim.Audio.Turbo = 0; } else if (!paused) { sim.Update(dt, c); time += dt; } else { sim.ToastT -= dt; sim.Audio.EngineVol = sim.Audio.Skid = sim.Audio.Horn = sim.Audio.Siren = sim.Audio.Turbo = 0; }
            var (lo, hi) = Prompt.Pad && set.Rumble && Where is PadInput.On.Foot or PadInput.On.Car ? PadInput.Feel(sim) : default; pad.Pad.Rumble(lo, hi, dt);
            fps = M.Lerp(fps, 1 / MathF.Max(dt, .001f), .05f); var fb = win.FramebufferSize; if (fb.X < 16 || fb.Y < 16) { Thread.Sleep(30); continue; } Frame(dt, fb.X, fb.Y, 0); if (shot != null) { Save(shot, fb.X, fb.Y); sim.Say("Saved " + System.IO.Path.GetFileName(shot)); shot = null; } win.Context.SwapBuffers();
        }
        pad.Pad.Dispose(); LeaveGame(); sim.Modules.Stop(); Keep(); sim.Audio.Dispose(); steam?.Dispose(); if (Again) { if (goSlot > 0) set.SwitchTo(goSlot); else { Settings.SetAside(); set.Fresh().Save(); } updates?.Stop(); win.Dispose(); return; } if (updates != null) { win.IsVisible = false; if (set.Update || relaunch) updates.Install(); updates.Stop(); if (relaunch) updates.Launch(); }
    }
    Updater? updates; bool relaunch;
    string News() => updates == null || !set.Update && updates.Now != Updater.Stage.Ready ? "" : updates.Now switch { Updater.Stage.Checking => ", looking for updates", Updater.Stage.Latest => ", up to date", Updater.Stage.Loading => $", fetching {updates.Found}: {updates.Progress * 100:0}%", Updater.Stage.Ready => $", {updates.Found} is ready", Updater.Stage.Failed => ". " + updates.Trouble, _ => "" };
    void Keep() { set.Cash = sim.Cash; set.Ghosts = sim.Ghosts; set.Best = new(sim.Best); set.Won = [.. sim.Won]; set.Garage = [.. sim.Owned]; set.Broken = [.. sim.Broken]; set.Spray = new(sim.Spray); set.Parts = new(sim.Fitted); set.Story = sim.Story; set.Gnomes = [.. sim.Found]; sim.Store(set); set.Numbers = new(sim.Modules.Saved); set.Off = [.. sim.Modules.Off]; set.Save(); }
    unsafe bool ShouldClose() => GLFW.WindowShouldClose(win.WindowPtr); string? shot; static string Shots => System.IO.Path.Combine(new[] { Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.UserProfile }.Select(Environment.GetFolderPath).FirstOrDefault(q => q != "") ?? System.IO.Path.GetTempPath(), "ColleyGate");
    public static void Save(string f, byte[] b, int w, int h) => Png.Save(f, w, h, b);
    public static void Save(string f, int w, int h) { var b = new byte[w * h * 3]; GL.PixelStore(PixelStoreParameter.PackAlignment, 1); GL.ReadPixels(0, 0, w, h, PixelFormat.Rgb, PixelType.UnsignedByte, b); Png.Save(f, w, h, b); }

    float tip;
    void Camera(float dt)
    {
        var s = sim; float yaw = s.LookYaw, pitch = s.LookPitch, wantFov = 1.02f; Vector3 target; float dist; var m = s.Map; var car = s.Car;
        if (car != null) { target = new(car.Pos.X, car.Y + (car.S.Kind == CarKind.Bus ? 3.6f : MathF.Max(1.45f, car.S.Tall * .85f)), car.Pos.Y); dist = MathF.Max(car.S.Len, 2.5f) * .95f + 1.7f + MathF.Min(car.Speed * .03f, 1f); wantFov += M.Clamp(car.Speed / 38, 0, 1) * .30f + (car.Boosting ? .14f : 0); if (s.FirstPerson) { dist = 0; float ez = car.S.Kind == CarKind.Bus ? car.S.Len / 2 - .2f : car.S.Len * .06f, ey = car.S.Kind switch { CarKind.Bus => 2.1f, CarKind.Van => 1.75f, _ => 1.32f }; target = Vector3.Transform(new(car.S.Kind == CarKind.Bus ? 0 : .36f, ey, -ez), car.Matrix); if (car.S.Kind != CarKind.Bus) target += new Vector3(car.F.X, 0, car.F.Y) * car.S.Len * .16f; } }
        else if (s.Inside && s.In is { } inn)
        { // indoors: over the shoulder where there is room, through your own eyes where there is not
            target = new(s.Pos.X, s.Y + 1.58f, s.Pos.Y); dist = s.FirstPerson ? 0 : 2.15f; wantFov = 1.16f; if (!s.FirstPerson) { var r = M.Right(yaw); float side = inn.Room4Camera(target, new(r.X, 0, r.Y), .34f, s.Y) * M.Clamp((camDist - .5f) / .8f, 0, 1); target += new Vector3(r.X, 0, r.Y) * side; target.Y += .06f; }
        }
        else { target = new(s.Pos.X, s.Y + (s.FirstPerson ? 1.6f : 1.55f), s.Pos.Y); dist = s.FirstPerson ? 0 : s.Aiming ? 1.9f : 3.1f; if (s.Aiming) wantFov = .84f; if (!s.FirstPerson) { var r = M.Right(yaw) * (s.Aiming ? .56f : .38f); if (m.Push(s.Pos + r, .2f, 1.4f) == Vector2.Zero) target += new Vector3(r.X, 0, r.Y); } }
        if (s.Shake > .002f) { target.Y += MathF.Sin(time * 71) * s.Shake * .4f; yaw += MathF.Sin(time * 53) * s.Shake * .05f; } var d2 = M.Fwd(yaw); var dir = new Vector3(d2.X * MathF.Cos(pitch), MathF.Sin(pitch), d2.Y * MathF.Cos(pitch));
        float ok = dist; if (s.Inside && car == null && s.In is { } room) { ok = room.Room4Camera(target, -dir, dist, s.Y); if (ok < (camDist < .1f && dt > 0 ? 1.05f : .62f)) ok = 0; /* does not flick in and out while you turn on the spot */ } else for (float q = .4f; q <= dist; q += .3f) { var p = target - dir * q; var f = new Vector2(p.X, p.Z); if (m.Push(f, .22f, p.Y - m.Ground(f)) != Vector2.Zero && MathF.Abs(f.X) < m.HX - 7 && MathF.Abs(f.Y) < m.HZ - 7) { ok = MathF.Max(q - .5f, .3f); break; } } camDist = ok < camDist ? ok : M.Lerp(camDist, ok, dt <= 0 ? 1 : M.Damp(5, dt)); if (dist == 0) camDist = 0;
        eye = target - dir * camDist; float gy = m.Ground(new(eye.X, eye.Z)) + .3f; if (!s.Inside && eye.Y < gy) eye.Y = gy; fov = M.Lerp(fov, wantFov, dt <= 0 ? 1 : M.Damp(s.Aiming || s.Car == null ? 10 : 3, dt)); tip = M.Lerp(tip, car is { Drift: not 0 } && !s.FirstPerson ? car.Drift * M.Clamp(car.SlideAngle, 0, .8f) * .07f : 0, dt <= 0 ? 1 : M.Damp(4, dt)); var lean = M.Right(yaw) * tip; rend.SetCamera(eye, Matrix4x4.CreateLookAt(eye, eye + dir, new Vector3(lean.X, 1, lean.Y)), fov);
    }
    public (Vector3 eye, float yaw, float pitch)? Free;

    /// Worth drawing: close enough, and in view or near enough to cast a shadow into it.
    bool Near(Vector2 p, float far) { float d = Vector2.DistanceSquared(p, new(eye.X, eye.Z)); return d < 16 * 16 || d < far * far && view.Sphere(new(p.X, sim.Map.Ground(p) + 1, p.Y), 5); }
    Frustum view;
    void Actors()
    {
        foreach (var x in cars.Concat(carsFar).Concat([wheel, bulb]).Concat(ComicMovers()).Concat(scriptM).Concat(props.Values)) x.Items.Clear(); lamps.Clear(); Angle = null; foreach (var x in folk.Values) x.Items.Clear(); rend.Skeletons.Bones.Clear(); var s = sim; ScriptDraw(); PlaceBoards(); var fe = new Vector2(eye.X, eye.Z); bool lit = s.Sky.Night > .25f || s.Sky.Rain > .5f;
        void Car(Vehicle v, bool on, bool brake, bool driven = false) => DrawCar(v, on, brake, driven || v == s.Car);
        if (title) TitleActors(); foreach (var v in s.ParkedNear(fe, 330)) if (title && Vector2.Distance(v.Pos, s.Kerb) < 7) continue; else if (s.Calling == null || Vector2.Distance(v.Pos, s.Calling.Drop) > 7) Car(v, false, false); foreach (var q in s.Police.Cars) Car(q.V, true, q.V.Braking, q.Crewed); if (s.Job?.Target is { } jt && !s.Parked.Contains(jt)) DrawCar(jt, lit, jt.Braking, true, new(.42f, .14f, .50f)); if (s.Playing) foreach (var l in s.Locals) if (Near(l.At, 120)) { l.Body.Talk = s.Talking != null && s.Giver == l; Folk(l.Body, s.Map.Ground(l.At)); } if (s.Playing) foreach (var h in s.Hosts) if (Near(h.L.At, 150)) Folk(h.L.Body, s.Map.Ground(h.L.At)); if (s.Calling != null) DrawCar(preview!, true, false); if (s.Race != null) foreach (var q in s.Race.Rivals) if (!q.Out) Car(q.V, true, q.V.Braking, true); foreach (var t in s.Traffic.Cars) if (s.Calling == null || Vector2.Distance(t.V.Pos, s.Calling.Drop) > 13) Car(t.V, lit, t.V.Braking, true); if (s.Job?.Run is { } rr) Folk(rr.P, s.Map.Ground(rr.P.Pos)); if (s.Car != null && !title) Car(s.Car, lit || s.Headlights, s.Car.Braking);
        foreach (var p in s.People.All) if (Near(p.Pos, 170)) Folk(p, s.Map.Ground(p.Pos)); void Folk(People.Ped p, float gy) { bool fr = p.Fear > 0; Figure(p.Pos, gy, M.Yaw(p.Dir), p.Down > 0 ? p.Seed + time * (p.Lift > 0 ? 9 : 0) : p.Phase, p.Down > 0 ? 1 : p.Pause > 0 || p.Talk ? 0 : fr ? 1.5f : p.Speed / 1.5f, p.Scale, p.Skin, p.Top, p.Legs, p.Hair, fr || p.Speed > 2.5f, p.Style, new() { Talk = p.Talk, Tilt = p.Tilt, Lift = p.Lift, Seed = p.Seed, Up = fr && p.Down <= 0 }); }
        ExtraActors(); if (s.Playing) Lot(); ShopFronts(); ExtraMeshes(); if (Seen) foreach (var p in s.Indoors) Folk(p, s.In!.Floors[0]); foreach (var o in s.Police.Officers) { var p = o.P; Figure(p.Pos, s.Map.Ground(p.Pos), M.Yaw(p.Dir), p.Phase, p.Down > 0 ? 1 : o.Walk, p.Scale, p.Skin, p.Top, p.Legs, new(.06f, .07f, .12f), o.Vel.Length() > 3, 100, new() { Seed = p.Seed, Tilt = p.Tilt, Lift = p.Lift, Aim = o.Aim, Gun = s.Level > 1 && p.Down <= 0 ? 1 : 0, Pitch = 0 }); }
        if (s.Car == null && !s.Flying && !title && (s.Posing || !(s.FirstPerson && Free == null)) && Vector3.Distance(eye, new(s.Pos.X, s.Y + 1.6f, s.Pos.Y)) > 1.15f) Figure(s.Pos, s.Y, s.Yaw, s.Phase, s.Grounded ? s.Walk : .6f, 1, new(.88f, .69f, .57f), s.Playing ? s.Duty ? new(.80f, .92f, .12f) : s.TopNow : s.Look.TopCol >= 0 ? s.TopNow : TeamColours[(s.Online?.Me ?? 0) % TeamColours.Length], s.Playing ? s.Duty ? new(.07f, .08f, .13f) : s.LegsNow : new(.16f, .18f, .24f), new(.16f, .1f, .06f), s.Vel.Length() > 3.4f, s.Playing && s.Duty ? 100 : 0, new() { Aim = s.Aiming, Gun = s.Playing ? (int)s.Held : 0, Pitch = s.LookPitch, Kick = s.Recoil, Punch = s.Punch, Tilt = s.OutT > 0 || s.Sprawl > .3f ? M.Pi / 2 : 0, Up = s.BustedT > 0, Guard = s.Guarding, Jump = !s.Grounded && s.OutT <= 0 });
        if (s.Online != null) foreach (var o in s.Online.Others.Values) { if (!o.Seen) continue; if (o.Car != null) DrawCar(o.Car, o.Now.Lights, o.Now.Braking, true, TeamColours[o.Id % TeamColours.Length]); else Figure(o.Now.Pos, o.Now.Y, o.Now.Yaw, o.Now.Phase, o.Now.Walk, 1, new(.88f, .69f, .57f), o.Look.TopCol < 0 ? TeamColours[o.Id % TeamColours.Length] : Getup.Cloth[o.Look.TopCol], o.Look.LegCol < 0 ? new(.16f, .18f, .24f) : Getup.Cloth[o.Look.LegCol], new(.16f + .1f * (o.Id % 3), .1f, .06f), o.Now.Run, 0, new() { As = o.Look }); }
        foreach (var g in s.World.Signals) { if (g.post.Down || Vector2.DistanceSquared(new(g.pos.X, g.pos.Z), fe) > 220 * 220) continue; var l = s.Traffic.SignalFor(g.node, -g.dir); var f = new Vector3(g.dir.X, 0, g.dir.Y) * .02f; void B(float y, Vector3 c, bool on) => bulb.Add(Matrix4x4.CreateTranslation(g.pos + f + new Vector3(0, y, 0)), new(c * (on ? 1.6f : .02f), 0)); B(.3f, new(1, .05f, .03f), l is Traffic.Lamp.Red or Traffic.Lamp.RedAmber); B(0, new(1, .5f, .02f), l is Traffic.Lamp.Amber or Traffic.Lamp.RedAmber); B(-.3f, new(.05f, 1, .35f), l == Traffic.Lamp.Green); }
        // lights
        rend.Lights.Clear(); if (s.Sky.Night > .05f) foreach (var l in s.World.Lamps) if (s.Sky.Out < .5f && !l.post.Down && Vector3.DistanceSquared(l.at, eye) < 95 * 95) rend.Lights.Add(new() { Pos = l.at, Range = 19, Color = new Vector3(1, .74f, .42f) * 5.2f * s.Sky.Night, Dir = -Vector3.UnitY, Cone = .12f });
        void Beam(Vehicle v) { var f = v.F; rend.Lights.Add(new() { Pos = new(v.Pos.X + f.X * (v.S.Len / 2 + .1f), v.Y + .7f, v.Pos.Y + f.Y * (v.S.Len / 2 + .1f)), Range = 42, Color = new Vector3(1, .95f, .85f) * 15 * MathF.Max(s.Sky.Night, .12f), Dir = Vector3.Normalize(new(f.X, -.07f + MathF.Sin(v.Pitch), f.Y)), Cone = .84f }); }
        if (s.Sky.Night > .25f) foreach (var t in s.Traffic.Cars) if (Vector2.DistanceSquared(t.V.Pos, fe) < 70 * 70) Beam(t.V); if (s.Car != null && (lit || s.Headlights)) Beam(s.Car); foreach (var q in s.Police.Cars) Blues(q.V, s.Wanted); if (s.Car?.S.Kind == CarKind.Police) Blues(s.Car, s.Duty && s.Job != null); foreach (var v in s.ParkedNear(fe, 80)) if (v.S.Kind == CarKind.Police) Blues(v, false);
        rend.Lights.AddRange(lamps); Studio(); foreach (var x in folk.Values) x.Upload(); rend.Skeletons.Upload(); foreach (var x in Movers()) x.Upload(); foreach (var x in Brushwork().Concat(ActionGlow())) x.Upload(); scene.Prepare(eye, placed);
    }
    IEnumerable<InstancedMesh> Movers() => cars.Concat(carsFar).Concat([wheel, bulb]).Concat(ComicMovers()).Concat(ActionMovers()).Concat(StreetMovers()).Concat(boardM.Values).Concat(FrontMeshes()).Concat(ExtraMovers()).Concat(scriptM).Concat(props.Values);
    static Action<string>? Alloc;
    public void Frame(float dt, int w, int h, int target)
    {
        rend.Auto = set.Auto && !offscreen; rend.Begin(w, h); rend.Time = time; rend.Rush = !paused && sim.Car is { } rc && !sim.FirstPerson ? MathF.Max(M.Smooth(15, 30, rc.Speed), rc.Boosting ? 1 : 0) : 0; if (title && Free == null) TitleCamera(dt); else if (!title && titleCam) { Free = null; camDist = 0; } titleCam = title; if (sim.Talking != null && !paused) TalkCamera(); else if (sim.Calling is { } bk && !paused) PhoneCamera(bk, dt); else if (Free is { } fr) { eye = fr.eye; var d2 = M.Fwd(fr.yaw); rend.SetCamera(eye, Matrix4x4.CreateLookAt(eye, eye + new Vector3(d2.X * MathF.Cos(fr.pitch), MathF.Sin(fr.pitch), d2.Y * MathF.Cos(fr.pitch)), photoing ? Vector3.Normalize(Vector3.UnitY + new Vector3(-d2.Y, 0, d2.X) * MathF.Tan(photo.Tilt)) : Vector3.UnitY), title ? titleFov : photoing ? photo.Fov : 1.0f); } else if (Angle is { } sh && !paused) { eye = sh.eye; rend.SetCamera(eye, Matrix4x4.CreateLookAt(eye, sh.at, Vector3.UnitY), sh.fov); camDist = 0; } else Camera(dt); view = new Frustum(rend.ViewProj); Own.Start(); Alloc?.Invoke("camera"); Painted(dt); StreetFx(paused ? 0 : dt); Alloc?.Invoke("paint"); Actors(); Alloc?.Invoke("actors"); Own.Stop();
        rend.Shadows(sim.Sky, (i, f, s, si) => { if (!set.Shadows) return; sim.World.DrawShadow(i, f, eye, s, si); if (i < 2) { si.Use(); foreach (var x in Movers()) x.Draw(); if (rend.Skeletons.Bones.Count > 0) { rend.Skeletons.Bind(); rend.DepthSkin.Use(); foreach (var x in folk.Values) x.Draw(); si.Use(); } } scene.Draw(si); });
        Rooms(); rend.Dry = Within; rend.Scene(sim.Sky, (f, s, si) => { if (Within) DrawRooms(s, si); rend.Mark?.Invoke("depth"); bool hide = !Seen && sim.World.HideHidden; if (!Seen) { rend.Prepass(_ => sim.World.DrawDepth(f, eye, 160)); if (hide) rend.Prepass(q => sim.World.Ask(f, eye, q, rend.ViewProj)); } sim.World.Mark = rend.Mark; rend.Mark?.Invoke("buildings"); Cut(s); sim.World.DrawScene(f, eye, s, si, 420, hide); s.Use(); s.Set("uCutN", 0); s.Set("uPolyN", 0); if (!Within) DrawRooms(s, si); rend.Mark?.Invoke("plants"); si.Use(); sim.World.DrawPlants(eye, f, sim.Showing); rend.Mark?.Invoke("people+cars"); foreach (var x in Movers()) x.Draw(); if (rend.Skeletons.Bones.Count > 0) { rend.Skeletons.Bind(); rend.SceneSkin.Use(); foreach (var x in folk.Values) x.Draw(); si.Use(); } foreach (var x in Brushwork().Concat(ActionGlow())) x.Draw(); scene.Draw(si); }); rend.Post(target, sim.Sky, w, h); Alloc?.Invoke("draw"); ui.Begin(w, h); HudOver = null; Hud(dt); HudOver?.Invoke(); ui.End(); Alloc?.Invoke("hud"); rend.Finish();
    }

    // ------------------------------------------------------------ HUD
    static readonly uint Ink = M.Hex(0x2b1a1c), Dim = M.Hex(0x6d5648), Panel = M.Hex(0xfbf6e6, .97f), Gold = M.Hex(0xe5401c);
    static readonly (string, string)[] Pad1 = [("Left stick", "Walk, run / steer"), ("Right stick", "Look around"), ("RT   LT", "Hit, aim or block"), ("In a car", "RT go, LT brake"), ("A", "Jump, dodge / drift"), ("B", "Boost"), ("X", "Doors / get in a car"), ("Y", "Change view"), ("LB   RB", "Weapon / horn, drift"), ("D-pad up", "Your bag / answer the phone"), ("Left Right", "Headlights / taxi light"), ("D-pad down", "Hold to give up a job"), ("Back   RS", "Full map / back to the road")];
    static readonly (string, string)[] Keys1 = [("W A S D", "Walk / drive"), ("Mouse", "Look around"), ("E", "Doors / get in a car"), ("Space", "Jump, drift, dodge"), ("Shift", "Run / boost"), ("Click", "Hit. Right: aim, block"), ("1-4, Q", "Choose a weapon"), ("V", "Change view"), ("H   L", "Horn / headlights"), ("J   B", "Taxi light / radio station"), ("T   Y", "Time +1 h / weather"), ("M   I", "Map / your bag"), ("R", "Back to the road"), ("P   G", "Photo mode / whistle a mate"), ("F11  F12", "Full screen / screenshot")];
    void Hud(float dt)
    {
        float W = ui.Screen.X, H = ui.Screen.Y; if (showLoading) { LoadingPage(W, H, .6f); return; } if (Free != null && offscreen && !paused) return; if (photoing && !paused) { PhotoHud(W, H); return; } if (paused) { DrawMenu(W, H); if (feats) FeatPage(W, H); DrawWipe(W, H); if (title) Free = null; return; } HudOver = () => DrawWipe(W, H); if (sim.Talking != null) { TalkHud(W, H); return; } if (sim.Calling != null) { PhoneHud(W, H); return; } if (sim.Visiting != null) { PlaceHud(W, H); return; } if (bigMap) { BigMap(W, H); return; } if (bag) { BagPage(W, H); return; } if (sim.Filming || sim.Posing) { ScriptHud(W, H); return; } var s = sim; var p = s.Focus;
        Tags(W, H);
        if (s.Playing && s.Heat > .01f) ui.Enso(24 + 92, H - 24 - 92, 104, 1, M.Hex(0x15101a), true);
        streetT -= dt; if (streetT <= 0) { streetT = .25f; var n = s.Map.StreetAt(p, out float d); street = s.Inside ? s.In!.Name != "" ? s.In.Name : "Indoors" : d < 25 ? n : "Off road"; }
        // minimap, heading up
        const float R = 92; float cx = 24 + R, cy = H - 24 - R, zoom = s.Car != null ? 150 + s.Car.Speed * 3 : 105;  var f = M.Fwd(s.LookYaw) * zoom; var r = M.Right(s.LookYaw) * zoom; Vector2 U(Vector2 q) => new((q.X + s.Map.HX) / (2 * s.Map.HX), (q.Y + s.Map.HZ) / (2 * s.Map.HZ)); ui.Map(cx - R, cy - R, 2 * R, 2 * R, U(p + f - r), U(p + f + r), U(p - f + r), U(p - f - r), R);
        ui.Enso(cx, cy, R + 4, 1, Ink); Radar(cx, cy, R, zoom); Arrow(new(cx, cy), (s.Car?.Yaw ?? s.Yaw) - s.LookYaw, 9); float na = -s.LookYaw; ui.Text("N", cx + MathF.Sin(na) * (R - 11), cy - MathF.Cos(na) * (R - 11) - 8, 15, Ink, .5f);
        float tw = MathF.Max(ui.BrushWidth(street, 32), 120) + 44; ui.Brush(cx + R + 14, H - 24 - 66, tw, 68, Panel); ui.BrushText(street, cx + R + 34, H - 24 - 64, 32, Ink); ui.Text($"{(int)s.Sky.Hour:00}:{(int)(s.Sky.Hour % 1 * 60):00}", cx + R + 34, H - 24 - 24, 15, Dim);
        if (s.Car != null)
        {
            var c = s.Car; float v = MathF.Abs(c.Forward) * (set.Kmh ? 3.6f : 2.237f); float q = M.Clamp((c.Rpm - 600) / 5800, 0, 1), x = W - 24 - 176, y = H - 24 - 176; ui.Enso(x + 92, y + 93, 90, 1, M.Hex(0x0e0b13, .9f), true); ui.Enso(x + 88, y + 88, 90, 1, M.Hex(0x0e0b13), true); ui.Enso(x + 88, y + 88, 84, 1, Panel, true); ui.Enso(x + 88, y + 88, 80, MathF.Max(.03f, q), q > .85f ? Gold : M.Hex(0x12b5c9)); ui.BrushText(((int)(v + .5f)).ToString(), x + 88, y + 14, 78, Ink, .5f); ui.Text(set.Kmh ? "km/h" : "mph", x + 88, y + 114, 16, Dim, .5f); ui.Text(c.Reverse ? "R" : c.Speed < .3f && c.Throttle < .05f ? "N" : c.Gear.ToString(), x + 88, y + 132, 22, Gold, .5f);
        }
        if (ask != "") { Hint(W, s.Car != null ? H - 60 : H, Prompt.Or("E", "X"), ask); ask = ""; }
        else if (s.Car != null || s.JobHere() != null) { }
        else if (s.BoothHere() != null) Hint(W, H, Prompt.Or("E", "X"), "Phone for cars and upgrades"); else if (s.PlaceHere() is { } plot) Hint(W, H, Prompt.Or("E", "X"), s.Offer(plot));
        else if (s.DoorAt() is { } dr && !(!s.Inside && s.Usable() is { } uc && Vector2.Distance(dr.door.At, s.Pos) >= MathF.Max(0, Vector2.Distance(uc.Pos, s.Pos) - uc.S.Wid / 2))) Hint(W, H, Prompt.Or("E", "X"), dr.leaf?.Want == true ? "Close the door" : "Open the door");
        else if (!s.Inside && s.Usable() is { } u) Hint(W, H, Prompt.Or("E", "X"), (s.Traffic.Cars.Any(t => t.V == u) ? "Steal the " : "Drive the ") + u.S.Name.ToLowerInvariant()); ActionHud(W, H); ScriptHud(W, H);
        TipHud(W, H); Warnings(W, H); ExtraHud(W, H); Closing(W, H);
        if (s.ToastT > 0) { float a = M.Clamp(s.ToastT * 2, 0, 1), w = ui.BrushWidth(s.Toast, 27) + 60; ui.Brush(W / 2 - w / 2, 34, w, 52, M.Hex(0xf4e8cc, .95f * a)); ui.BrushText(s.Toast, W / 2, 38, 27, M.Hex(0x2b1a1c, a), .5f); }
        if (debug) { ui.Rect(16, 16, 380, 92, Panel, 6); ui.Text($"{fps:0} fps   graphics {rend.GpuMs:0.0} ms   {rend.Scale * 100:0}% scale   {rend.Msaas}x", 28, 24, 16, Ink); ui.Text($"x {p.X:0.0}  z {p.Y:0.0}  y {s.Y:0.0}  {s.Map.SurfaceAt(p)}", 28, 44, 16, Ink); ui.Text($"{s.Traffic.Cars.Count} cars  {s.People.All.Count} people  {s.Parked.Count} parked", 28, 64, 16, Ink); ui.Text("audio: " + s.Audio.Status, 28, 84, 14, Dim); }
    }
    void Tags(float W, float H)
    {
        if (sim.Online is not { } o) return; foreach (var q in o.Others.Values)
        {
            if (!q.Seen) continue; var c = Vector4.Transform(new Vector4(q.Now.Pos.X, q.Now.Y + (q.Now.InCar ? 2.1f : 2.15f), q.Now.Pos.Y, 1), rend.ViewProj); float d = Vector2.Distance(q.Now.Pos, sim.Focus); if (c.W < .3f || d > 120 || sim.Map.Blocked(new(eye.X, eye.Z), q.Now.Pos)) continue; float x = (c.X / c.W * .5f + .5f) * W, y = (.5f - c.Y / c.W * .5f) * H, s = M.Lerp(20, 13, d / 120), w = ui.Width(q.Name, s) + 14; var t = TeamColours[q.Id % TeamColours.Length];
            ui.Rect(x - w / 2, y - s * 1.5f, w, s * 1.4f, Panel, 6); ui.Text(q.Name, x, y - s * 1.43f, s, M.Rgba(t.X, t.Y, t.Z), .5f);
        }
        string st = o.IsHost ? $"Hosting on port {o.BoundPort}   {o.Others.Count + 1} here" : o.Connecting ? "Connecting..." : $"{o.Others.Count + 1} here   {o.Ping} ms"; float sw = ui.Width(st, 15) + 24; ui.Rect(W - sw - 20, 20, sw, 28, Panel, 7); ui.Text(st, W - sw - 8, 25, 15, Ink);
    }
    void Hint(float W, float H, string k, string t) { float w = ui.BrushWidth(t, 26) + 92; float x = W / 2 - w / 2, y = H - 104; ui.Brush(x, y, w, 52, Panel); ui.Enso(x + 36, y + 26, 17, 1, Gold, true); ui.Text(k, x + 36, y + 15, 19, M.Hex(0xfdf6e3), .5f); ui.BrushText(t, x + 64, y + 5, 26, Ink); }
    void Arrow(Vector2 c, float a, float s) { Vector2 D(float t, float l) => c + new Vector2(MathF.Sin(a + t), -MathF.Cos(a + t)) * l; ui.Tri(D(0, s * 1.6f), D(2.5f, s * 1.45f), D(-2.5f, s * 1.45f), M.Hex(0x14181a)); ui.Tri(D(0, s * 1.2f), D(2.5f, s * 1.05f), D(-2.5f, s * 1.05f), Gold); }
    // ------------------------------------------------------------ scripted screenshots (used for development)
    void Args(string[] a)
    {
        sim.World.HideHidden = !a.Contains("--no-hiding"); string? O(string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } if (O("--name") is { } nm) set.Name = nm; if (O("--at") is { } at) { var q = at.Split(','); sim.Pos = new(float.Parse(q[0]), float.Parse(q[1])); sim.Pos += sim.Map.Push(sim.Pos, .35f); sim.Y = sim.Map.Ground(sim.Pos); paused = title = false; }
        if (a.Contains("--host")) { HostGame(int.TryParse(O("--host"), out int p) ? p : Online.Port); paused = title = false; } if (O("--join") is { } j) { JoinGame(j); paused = title = false; }
    }
    public void Shot(string[] a, int w, int h)
    {
        if (a.Contains("--host") || a.Contains("--join"))
        { // real-time session for testing two copies against each other
            Args(a); int wi = Array.IndexOf(a, "--wait"); float end = wi >= 0 ? float.Parse(a[wi + 1]) : 5, last = 0; var clock = Stopwatch.StartNew(); if (a.Contains("--car") && sim.ParkedNear(sim.Pos, 90).OrderBy(v => Vector2.Distance(v.Pos, sim.Pos)).FirstOrDefault() is { } mine) sim.Enter(mine);
            while (clock.Elapsed.TotalSeconds < end) { float now = (float)clock.Elapsed.TotalSeconds, d = now - last; last = now; Network(); sim.Update(d, new() { Move = new(0, a.Contains("--walk") && now > end * .5f ? 1 : 0) }); time += d; Thread.Sleep(8); } Console.WriteLine($"online: {(sim.Online == null ? "ended " + sim.Toast : $"id {sim.Online.Me}, sees {string.Join(", ", sim.Online.Others.Values.Select(o => $"{o.Name} at {o.Now.Pos.X:0.0},{o.Now.Pos.Y:0.0}{(o.Now.InCar ? " driving" : "")}"))}, corrections {sim.Online.Corrections}")}"); var on = sim.Online; sim.ToastT = 0;
        }
        string? O(string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } float F(string n, float d) => O(n) is { } s ? float.Parse(s) : d; paused = a.Contains("--menu"); title = paused; bigMap = a.Contains("--map"); mapZ = F("--zoom", 2.2f); layer = (int)F("--layer", 0); bag = a.Contains("--bag"); Prompt.Pad = a.Contains("--pad"); feats = a.Contains("--feats"); debug = a.Contains("--debug"); sim.Sky.Hour = F("--hour", 14.5f); sim.Weather = (int)F("--weather", 0); sim.Sky.Cloud = sim.Weather > 0 ? 1 : .35f; sim.Sky.Rain = sim.Sky.Wet = sim.Weather == 2 ? 1 : 0; sim.Sky.Update();
        if (O("--at") is { } at) { var q = at.Split(','); var p = new Vector2(float.Parse(q[0]), float.Parse(q[1])); sim.Pos = p; sim.Y = sim.Map.Ground(p); sim.Traffic.Cars.Clear(); sim.People.All.Clear(); sim.Fill(); }
        if (a.Contains("--car") && sim.ParkedNear(sim.Pos, 90).OrderBy(v => Vector2.Distance(v.Pos, sim.Pos)).FirstOrDefault() is { } car) { sim.Enter(car); if (O("--at") != null) sim.ResetCar(); } if (O("--kind") is { } kd && sim.Car != null) while ((int)sim.Car.S.Kind != int.Parse(kd) && (sim.FreeSwap = true)) sim.Update(.01f, new() { Swap = true }, false);
        if (a.Contains("--scripts") || a.Contains("--show")) Scripting(); if (O("--show") is { } demo) foreach (var part in demo.Split(',')) sim.Features.First(q => q.GetType().Name == part.Split(':')[0]).Demo(part.Contains(':') ? part.Split(':')[1] : ""); stageGoalCar = (int)F("--pick", 0); stageHp = F("--hp", 100); if (O("--yaw") != null) { sim.LookYaw = F("--yaw", 0) * M.Pi / 180; if (sim.Car == null) sim.Yaw = sim.LookYaw; } sim.LookPitch = F("--pitch", -5) * M.Pi / 180; sim.FirstPerson = a.Contains("--fp"); var c = new Controls { Move = new(F("--steer", 0), F("--throttle", 0)), Run = a.Contains("--run") }; stage = O("--scene"); if (a.Contains("--scripts")) scripts!.LoadAll(); panel = a.Contains("--panel"); for (float t = 0, e = F("--sim", 1); t < e; t += 1 / 60f) { if (stage == null) c.Hand = a.Contains("--hand") && t > e * .72f; sim.Update(1 / 60f, c, false); time += 1 / 60f; Stage(t, e, ref c); Painted(1 / 60f); sim.SinceLook = sim.Car != null && O("--yaw") == null ? 9 : 0; } sim.ToastT = 0; if (a.Contains("--pause")) { paused = true; title = false; } if (title) { ToTitle(a.Contains("--press")); if (O("--hour") != null) { sim.Sky.Hour = F("--hour", 17); sim.Sky.Update(); } for (int i = 0; i < 240; i++) TitleTick(1 / 60f); } showLoading = a.Contains("--loading"); if (O("--page") is { } pgn) pages.Push((Enum.Parse<Screen>(pgn), 0)); if (O("--wipe") != null) { Wipe(null); wipeT = F("--wipe", .3f); }
        if (O("--enter") is { } en) { var q = en.Split(','); var d = sim.World.AllDoors.Where(z => z.Shell.Id == int.Parse(q[0])).OrderBy(z => z.Door.Kind).ElementAt(q.Length > 2 ? int.Parse(q[2]) : 0); sim.OpenDoor(d); float lf = q.Length > 1 ? float.Parse(q[1]) : 0; int lv = (int)MathF.Floor(lf); Console.WriteLine($"{sim.In!.Kind} '{sim.In.Name}' floors {sim.In.Floors.Count}, rooms {string.Join(" ", sim.In.Rooms.Select(z => z.Level + z.Use))}"); if (lv < 0) { sim.Pos = d.At + d.Out * -lf; sim.Y = sim.Map.Ground(sim.Pos); if (O("--yaw") == null) sim.LookYaw = M.Yaw(-d.Out); } else { sim.Inside = true; int ri = q.Length > 3 ? int.Parse(q[3]) : -1; var room = ri >= 0 ? sim.In.Rooms.Where(z => z.Level == lv).ElementAtOrDefault(ri) : null; sim.Pos = room != null ? sim.In.Corner(room) : d.At - d.Out * .5f; sim.Y = sim.In.Floors[lv]; if (O("--yaw") == null) sim.LookYaw = M.Yaw(room != null ? room.Mid - sim.Pos : -d.Out); } }
        if (O("--look") is { } lk) { rend.Look = int.Parse(lk); rend.Frame = true; }
        if (O("--free") is { } fr) { var q = fr.Split(',').Select(float.Parse).ToArray(); Free = (new(q[0], sim.Map.Terrain(q[0], q[1]) + q[2], q[1]), q[3] * M.Pi / 180, q[4] * M.Pi / 180); }
        int tex = GL.GenTexture(), fbo = GL.GenFramebuffer(); GL.BindTexture(TextureTarget.Texture2D, tex); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgb8, w, h, 0, PixelFormat.Rgb, PixelType.UnsignedByte, 0); GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo); GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, tex, 0);
        var sw = Stopwatch.StartNew(); Frame(0, w, h, fbo); if (Angle != null) Frame(0, w, h, fbo); GL.Finish(); GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo); Save(O("--shot")!, w, h); var err = GL.GetError(); foreach (var bad in sim.Modules.All) if (bad.Error != null) Console.WriteLine($"FAULT in {bad.Name}: {bad.Error}"); Console.WriteLine($"frame {sw.ElapsedMilliseconds} ms, chunks {sim.World.DrawnChunks}, {sim.World.DrawnTris / 1000}k static tris, {RoomsBuilt} floors of rooms, gl {err}, pos {sim.Focus}, street {street}");
    }
}

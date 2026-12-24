using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Phyrexian;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace ColleyGate.Game;

public struct Controls { public Vector2 Move, Look; public bool Run, Jump, Hand, Horn, Use, View, Swap, Reset, Lights; }

public sealed class Settings
{
    public float Volume { get; set; } = .7f; public float Mouse { get; set; } = 1; public int Traffic { get; set; } = 45; public int People { get; set; } = 60; public bool Shadows { get; set; } = true; public bool Sync { get; set; } public bool Auto { get; set; } = true; public bool Kmh { get; set; } public string Name { get; set; } = "Player"; public string Address { get; set; } = "127.0.0.1";
    static string File => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ColleyGate", "settings.json");
    public static Settings Load() { try { return JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File)) ?? new(); } catch { return new(); } }
    public void Save() { try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(File)!); System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this)); } catch { } }
}

/// Simulation state: no graphics, so the self-test can run it headless.
public sealed class Sim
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
        foreach (var c in Map.J.parked) { double k = r.NextDouble(); var v = new Vehicle(Models.Specs[k < .5 ? 0 : k < .72 ? 1 : k < .92 ? 2 : 3], Map.V(c), c[2] == 0 ? 0 : M.Yaw(new(MathF.Sin(c[2]), MathF.Cos(c[2]))) + (r.Next(3) == 0 ? M.Pi : 0), Traffic.Colours[r.Next(Traffic.Colours.Length)]); if (Map.Push(v.Circle(0), v.Rad - .1f).Length() + Map.Push(v.Circle(2), v.Rad - .1f).Length() > .3f) continue; v.Snap(Map); Park(v); }
        // start on the pavement outside Vintage Gamer, with a car waiting at the kerb
        var (shop, face) = Map.FindSign("Vintage Gamer") ?? (Vector2.Zero, Vector2.UnitY); Edge? be = null; float bd = 1e9f, bs = 0; Path? bp = null; foreach (var e in Map.Edges) if (e.Drivable) { var p = new Path(e.Pts); for (float s = 0; s < p.Len; s += 1) { float d = Vector2.Distance(p.Pos(s, out _), shop + face * 6); if (d < bd) { bd = d; be = e; bs = s; bp = p; } } }
        var mid = bp!.Pos(bs, out var dir); var toShop = -face; var rt = M.RightOf(dir); float sd = Vector2.Dot(toShop, rt) > 0 ? 1 : -1; Pos = shop + face * 1.3f; Start = Pos; LookYaw = Yaw = M.Yaw(toShop) + .5f; Y = Map.Ground(Pos);
        var hd = sd < 0 ? dir : -dir; var cp = mid + rt * sd * (be!.w / 2 - 1.0f) + hd * 7; var car = new Vehicle(Models.Specs[0], cp, M.Yaw(hd), new(.72f, .09f, .08f)); car.Snap(Map); Park(car); for (int i = 0; i < Parked.Count; i++) Parked[i].Id = i; Sky.Hour = 14.5f; Sky.Update(); ApplyScene();
        for (int i = 0; i < 300 && Traffic.Cars.Count < 40; i++) Traffic.Spawn(Pos, 25, 380); for (int i = 0; i < 300 && People.All.Count < 50; i++) People.Spawn(Pos, 6, 150, null);
    }
    /// Collision for everything placed in the editor.
    public void ApplyScene()
    {
        var walls = new List<Seg>(); var round = new List<Vector3>(); var sizes = new Dictionary<string, (Vector3, Vector3)?>();
        foreach (var e in Project.Scene.Entities)
        {
            if (e.Kind != "model" || Project.Scene.Def(e.Model) is not { } d || d.Collision == Collide.None) continue; if (!sizes.TryGetValue(e.Model, out var s)) { try { var a = new ModelAsset(Gltf.Load(Project.PathOf(d)), d, false); s = (a.Min, a.Max); } catch (Exception) { s = null; } sizes[e.Model] = s; }
            if (s is not { } z || SceneView.Footprint(e, z.Item1, z.Item2, Map.Ground(new(e.X, e.Z))) is not { } f) continue; var c = f.corners; if (d.Collision == Collide.Round) round.Add(new(e.X, e.Z, (Vector2.Distance(c[0], c[1]) + Vector2.Distance(c[1], c[2])) / 4)); else for (int i = 0; i < 4; i++) walls.Add(new(c[i], c[(i + 1) % 4], f.top));
        }
        Map.SetProps(walls, round);
    }
    /// Moves the player to one of the editor's spawn points, or beside the usual start.
    public Interior? In; public bool Inside;
    /// The building whose rooms can be seen. None can until one of its doors starts to open.
    public Interior? Showing => In is { } q && (Inside || q.Doors.Any(l => l.Open > 0)) ? q : null;
    /// Out of any building, with its doors forgotten.
    public void Leave() { In = null; Inside = false; }
    /// The door within reach, if any. It has no Leaf until its building has been opened up.
    public (DoorRef door, Interior.Leaf? leaf)? DoorAt() { if (Car != null) return null; if (In?.NearDoor(Pos, Y) is { } l && (Inside || Vector2.Dot(Pos - l.Ref.At, l.Ref.Out) > -.1f)) return (l.Ref, l); if (Inside) return null; return World.NearDoor(Pos, Y) is { } d ? (d, In?.Doors.Find(x => x.Ref.Door == d.Door)) : null; }
    public void UseDoor()
    {
        if (DoorAt() is not { } d) return; var l = d.leaf; if (l == null) { In = Interior.For(World, d.door); l = In.Doors.Find(x => x.Ref.Door == d.door.Door); } if (l == null || l.Locked) { Say("It's locked"); return; }
        l.Want = !l.Want; Audio.Thud(.12f);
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
    void Unpark(Vehicle v) { Parked.Remove(v); foreach (var l in grid.Values) if (l.Remove(v)) break; }
    public IEnumerable<Vehicle> ParkedNear(Vector2 p, float r = 30) { var (x, z) = G(p); int n = (int)MathF.Ceiling(r / 30); for (int i = -n; i <= n; i++) for (int k = -n; k <= n; k++) if (grid.TryGetValue((x + i, z + k), out var l)) foreach (var v in l) yield return v; }
    public Vector2 Focus => Car?.Pos ?? Pos; public void Say(string s) { Toast = s; ToastT = 3; }
    public Vehicle? Usable() { Vehicle? b = null; float bd = 3.4f; foreach (var v in ParkedNear(Pos)) { float d = MathF.Max(0, Vector2.Distance(v.Pos, Pos) - v.S.Len * .3f); if (d < bd) { bd = d; b = v; } } return b; }
    public void Enter(Vehicle v) { Leave(); Unpark(v); loose.Remove(v); Car = v; Online?.Took(v); LookYaw = v.Yaw; LookPitch = -.1f; SinceLook = 9; }
    public bool Exit()
    {
        var v = Car!; if (v.Speed > 4) { Say("Slow down first"); return false; } foreach (float s in new[] { 1f, -1f }) { var p = v.Pos + v.R * s * (v.S.Wid / 2 + .55f); if (Map.Push(p, .35f) != Vector2.Zero) continue; v.Vel = default; v.W = 0; v.Throttle = 0; v.Braking = false; Park(v); Online?.Parked(v); Car = null; Pos = p; Vel = default; Y = Map.Ground(p); Vy = 0; Yaw = v.Yaw; LookYaw = v.Yaw; LookPitch = -.08f; return true; }
        Say("No room to open the door"); return false;
    }
    public void ResetCar()
    { if (Car == null) { if (Online != null) { Say("Not while playing online"); return; } Leave(); Pos = Start; Y = Map.Ground(Pos); return; } Path? b = null; float bd = 1e9f, bs = 0; foreach (var e in Map.Edges) { if (!e.Drivable) continue; var p = new Path(e.Pts); for (float s = 0; s < p.Len; s += 3) { float d = Vector2.Distance(p.Pos(s, out _), Car.Pos); if (d < bd) { bd = d; b = p; bs = s; } } } var q = b!.Pos(bs, out var dir); if (Vector2.Dot(dir, Car.F) < 0) dir = -dir; Car.Pos = q - M.RightOf(dir) * 1.5f; Car.Yaw = M.Yaw(dir); Car.Vel = default; Car.W = 0; Car.Snap(Map); }
    public void SetWeather(int w) { Weather = w; Say(w switch { 0 => "Clear", 1 => "Overcast", _ => "Rain" }); }

    public void Update(float dt, Controls c, bool cull = true)
    {
        dt = MathF.Min(dt, .1f); ToastT -= dt; Shake *= MathF.Exp(-5 * dt); Sky.Hour = (Sky.Hour + dt * TimeScale / 3600) % 24; float k = M.Damp(.5f, dt); Sky.Cloud += ((Weather == 0 ? .35f : 1) - Sky.Cloud) * k; Sky.Rain += ((Weather == 2 ? 1 : 0) - Sky.Rain) * k; Sky.Wet += ((Weather == 2 ? 1 : 0) - Sky.Wet) * M.Damp(Weather == 2 ? .25f : .04f, dt); Sky.Update();
        if (c.Use) { if (Car != null) Exit(); else { var v = Inside ? null : Usable(); var d = DoorAt(); if (v != null && d is { } q && Vector2.Distance(q.door.At, Pos) < MathF.Max(0, Vector2.Distance(v.Pos, Pos) - v.S.Wid / 2)) v = null; if (v != null) Enter(v); else if (d != null) UseDoor(); } } if (c.View) FirstPerson = !FirstPerson; if (c.Reset) ResetCar(); if (c.Lights) Headlights = !Headlights;
        if (c.Swap && Car != null) { if (Car.Speed > 3) Say("Stop to change vehicle"); else { var s = Models.Specs[((int)Car.S.Kind + 1) % Models.Specs.Length]; Car = new Vehicle(s, Car.Pos, Car.Yaw, s.Kind == CarKind.Bus ? new(.62f, .06f, .1f) : Car.Colour) { Id = Car.Id }; Car.Snap(Map); Car.Collide(Map); Say(s.Name); } }
        SinceLook = c.Look.LengthSquared() > 0 ? 0 : SinceLook + dt; LookYaw = M.Wrap(LookYaw + c.Look.X); LookPitch = M.Clamp(LookPitch + c.Look.Y, -1.25f, 1.2f);
        int n = Math.Max(1, (int)MathF.Ceiling(dt * 120)); float h = dt / n; // even substeps: no accumulator, so no judder
        for (int i = 0; i < n; i++) { if (Car != null) StepCar(h, c); else StepFoot(h, c); StepDoors(h); for (int q = loose.Count - 1; q >= 0; q--) { var v = loose[q]; v.Slide(Map, h); if (v.Speed < .05f && MathF.Abs(v.W) < .05f) { loose.RemoveAt(q); Unpark(v); Park(v); } } }
        var obs = new List<(Vector2 a, Vector2 b, float r, object o)>(); if (Car != null) obs.Add(Traffic.Obs(Car)); else obs.Add((Pos, Pos, .5f, this)); foreach (var v in ParkedNear(Focus, 60)) if (Map.SurfaceAt(v.Pos) == Surf.Road) obs.Add(Traffic.Obs(v)); foreach (var p in People.All) if (Map.SurfaceAt(p.Pos) == Surf.Road) obs.Add((p.Pos, p.Pos, .5f, p));
        Func<Vector2, bool>? hid = cull ? p => Vector2.Dot(M.Norm(p - Focus), M.Fwd(LookYaw)) < .2f || Map.Blocked(Focus, p) : null; Traffic.Update(dt, Focus, obs, hid); People.Update(dt, Focus, hid, Traffic.Cars.Select(x => x.V).Concat(Car != null ? [Car] : []));
        Sound(c);
    }
    void StepCar(float dt, Controls c)
    {
        var v = Car!; v.Drive(Map, dt, c.Move.Y, c.Move.X, c.Hand, Sky.Wet); float hit = v.ImpactOut; v.ImpactOut = 0;
        foreach (var t in Traffic.Cars) { float q = Vehicle.Collide(v, t.V); if (q > .5f) { t.Stun = MathF.Max(t.Stun, 1.2f + MathF.Min(q * .2f, 2)); hit = MathF.Max(hit, q); } }
        foreach (var o in RemoteCars) hit = MathF.Max(hit, Vehicle.Collide(v, o));
        List<Vehicle>? wake = null; foreach (var p in ParkedNear(v.Pos)) { float q = Vehicle.Collide(v, p); if (q > 0) { hit = MathF.Max(hit, q); if (!loose.Contains(p)) (wake ??= new()).Add(p); } } if (wake != null) loose.AddRange(wake);
        if (hit > 1.2f) { Audio.Thud(hit / 11); Shake = MathF.Max(Shake, MathF.Min(hit * .02f, .3f)); } Pos = v.Pos; Y = v.Y; if (SinceLook > .9f && v.Speed > 1.5f) { LookYaw = M.Wrap(LookYaw + M.Wrap(v.Yaw + (v.Forward < -1.5f ? M.Pi : M.Clamp(v.W * .10f, -.14f, .14f)) - LookYaw) * M.Damp(7.5f, dt)); LookPitch += (-.1f - LookPitch) * M.Damp(2, dt); }
    }
    /// Ground under the player outdoors, counting the steps up to a door.
    float Footing() { float g = Map.Ground(Pos); return World.NearDoor(Pos, Y, 9) is { } d && World.StepHeight(d, Pos, g) is { } s && s < Y + .6f ? s : g; }
    void StepFoot(float dt, Controls c)
    {
        var f = M.Fwd(LookYaw); var r = M.Right(LookYaw); var want = f * c.Move.Y + r * c.Move.X; float l = want.Length(); if (l > 1) want /= l; want *= c.Run ? 5.6f : 1.9f; Vel += (want - Vel) * M.Damp(Grounded ? 11 : 2, dt); Pos += Vel * dt; float g; if (Inside) { Pos += In!.Push(Pos, Y); if (!In.Contains(Pos)) Inside = false; } else { g = Footing(); bool gap = In != null && In.Doors.Any(l => l.Open >= .6f && Vector2.Distance(l.Ref.At, Pos) < l.Ref.Door.Width / 2 + 1); float rad = gap ? Interior.Radius : .32f; Pos += Map.Push(Pos, rad, MathF.Max(0, Y - g), In != null ? In.Shell.Id : -2); if (In != null) { Pos += In.PushOutside(Pos, rad); if (gap && In.Contains(Pos)) Inside = true; } }
        if (!Inside) foreach (var v in ParkedNear(Pos).Concat(Traffic.Cars.Select(t => t.V)).Concat(RemoteCars)) { if (Vector2.DistanceSquared(v.Pos, Pos) > 64) continue; for (int i = 0; i < v.Circles; i++) { var d = Pos - v.Circle(i); float q = d.Length(), rr = v.Rad + .3f; if (q < rr && q > .001f) Pos += d / q * (rr - q); } }
        g = Inside ? In!.FloorAt(Pos, Y) : Footing(); if (Grounded && c.Jump) { var ahead = Pos + M.Norm(want.LengthSquared() > .01f ? want : f) * .4f; bool fence = !Inside && Map.Push(ahead, .3f, .84f) != Vector2.Zero && Map.Push(ahead, .3f, 1.8f) == Vector2.Zero; Vy = fence ? 7.5f : 4.6f; Grounded = false; } if (Grounded) Y += (g - Y) * M.Damp(18, dt); else { Vy -= 12.5f * dt; Y += Vy * dt; if (Y <= g) { Y = g; Vy = 0; Grounded = true; Audio.Step(); } }
        float sp = Vel.Length(); if (sp > .3f) { Yaw = M.Wrap(Yaw + M.Wrap(M.Yaw(Vel) - Yaw) * M.Damp(12, dt)); Phase += sp * dt * Motion.Rate(Motion.RunAt(sp)); if (Grounded) { stepAcc += sp * dt; if (stepAcc > (sp > 3 ? 1.25f : .75f)) { stepAcc = 0; Audio.Step(); } } } Walk += (MathF.Min(sp / 1.6f, 1.5f) - Walk) * M.Damp(10, dt);
    }
    void Sound(Controls c) { var a = Audio; a.EngineVol = Car != null ? .55f : 0; a.Rpm = Car?.Rpm ?? 700; a.Load = Car?.Throttle ?? 0; a.Skid = Car?.Slip ?? 0; a.Wind = .12f + (Car != null ? M.Clamp(Car.Speed / 40, 0, 1) * .8f : 0); a.Rain = Sky.Rain * (Inside ? .25f : Car != null && FirstPerson ? .5f : .8f); if (Inside) a.Wind *= .3f; a.Horn = c.Horn && Car != null ? 1 : 0; a.Night = Sky.Night; }
}

public sealed partial class App
{
    readonly NativeWindow win; readonly Renderer rend; readonly Ui ui; readonly Font font; readonly Sim sim; readonly Settings set; readonly InstancedMesh[] cars, carsFar; readonly InstancedMesh wheel, bulb; float time, fps = 60, camDist, menuT; bool titleCam; bool paused = true, bigMap, debug, title = true; int sel; Vector3 eye; string street = ""; float streetT; float fov = 1.05f; readonly bool offscreen; readonly SceneView scene; DateTime sceneStamp; float sceneCheck; int typing; string typed = ""; public static readonly Vector3[] TeamColours = [new(.085f, .115f, .22f), new(.72f, .12f, .08f), new(.10f, .48f, .18f), new(.85f, .55f, .05f), new(.42f, .14f, .55f), new(.05f, .50f, .55f), new(.80f, .30f, .50f), new(.30f, .20f, .12f)];
    public App(int w, int h, bool offscreen, string? content = null)
    {
        this.offscreen = offscreen; set = offscreen ? new() : Settings.Load();
        win = new NativeWindow(new NativeWindowSettings { Title = "Colley Gate", ClientSize = new(w, h), API = ContextAPI.OpenGL, APIVersion = new(4, 5), Profile = ContextProfile.Core, Flags = ContextFlags.ForwardCompatible, StartVisible = false, Vsync = VSyncMode.Off, DepthBits = 0 });
        win.Context.MakeCurrent(); if (!offscreen) { GL.ClearColor(.07f, .08f, .09f, 1); GL.Clear(ClearBufferMask.ColorBufferBit); win.Context.SwapBuffers(); win.IsVisible = true; }
        font = new Font(); rend = new Renderer { Font = font }; ui = new Ui(font); sim = new Sim(font, content); scene = new(sim.Project, sim.World.Height); sceneStamp = Stamp(); sim.World.Upload(); crowd = new(); cars = Models.Specs.Select(s => new InstancedMesh(Detailed.Car(s))).ToArray(); carsFar = Models.Specs.Select(s => new InstancedMesh(Models.Car(s))).ToArray(); wheel = new(Models.Wheel()); var b = new MeshBuilder(); b.Blob(default, new(.085f), 2, ~0u, Mat.Glow); bulb = new(b); MapTexture(); Apply();
    }
    DateTime Stamp() => File.Exists(sim.Project.WorldFile) ? File.GetLastWriteTimeUtc(sim.Project.WorldFile) : default;
    /// Picks up changes saved in the editor while the game is running.
    void WatchScene(float dt) { if ((sceneCheck -= dt) > 0) return; sceneCheck = .5f; var t = Stamp(); if (t == sceneStamp) return; sceneStamp = t; try { sim.Project.Load(); scene.Reset(); sim.ApplyScene(); sim.Say("World updated from the editor"); } catch (Exception e) when (e is IOException or JsonException or InvalidDataException) { sim.Say("Could not read the world file"); } }
    void HostGame(int port = Online.Port) { sim.Online?.Dispose(); sim.Online = null; try { var o = Online.Host(sim, set.Name, port); sim.Say($"Hosting on port {o.BoundPort}"); } catch (System.Net.Sockets.SocketException) { sim.Say("That port is already in use"); } Apply(); }
    void JoinGame(string a) { sim.Online?.Dispose(); sim.Online = null; Online.Join(sim, set.Name, a); sim.Say("Connecting to " + a); Apply(); }
    void LeaveGame() { sim.Online?.Dispose(); sim.Online = null; Apply(); }
    void Network() { if (sim.Online is not { } o) return; bool was = o.Connecting; o.Update(); if (was && !o.Connecting && o.Ended == null && sim.Car == null) sim.Spawn(o.Me); if (o.Ended is { } why) { LeaveGame(); sim.Say(why); } }
    void Apply() { sim.Traffic.Target = sim.Online != null ? 0 : set.Traffic; sim.People.Target = sim.Online != null ? 0 : set.People; sim.Audio.Master = set.Volume; if (!offscreen) win.VSync = set.Sync ? VSyncMode.On : VSyncMode.Off; }
    /// One minimap colour per Surf.
    public static readonly byte[][] MapColours = [[205, 207, 168], [74, 66, 62], [196, 184, 156], [188, 176, 150], [198, 188, 164], [170, 150, 116], [112, 152, 164], [146, 166, 124], [214, 206, 160], [150, 128, 112]];
    void MapTexture()
    { // surface raster at 1 m per pixel with building footprints drawn over it
        var m = sim.Map; int w = m.SW / 2, h = m.SH / 2; var px = new byte[w * h * 3]; byte[][] pal = MapColours; for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) { var c = pal[m.Surface[z * 2 * m.SW + x * 2]]; c.CopyTo(px, (z * w + x) * 3); }
        foreach (var b in m.J.buildings) { byte[] c = b.k switch { "shop" => [190, 62, 40], "civic" => [84, 92, 128], "shed" => [150, 142, 130], _ => [168, 138, 112] }; var P = b.p; float z0 = P.Min(p => p[1]) + m.HZ, z1 = P.Max(p => p[1]) + m.HZ; for (int z = Math.Max(0, (int)z0); z <= Math.Min(h - 1, (int)z1); z++) { float y = z + .5f - m.HZ; var xs = new List<float>(); for (int i = 0; i < P.Length; i++) { var a = P[i]; var q = P[(i + 1) % P.Length]; if (a[1] <= y != q[1] <= y) xs.Add(a[0] + (y - a[1]) / (q[1] - a[1]) * (q[0] - a[0])); } xs.Sort(); for (int i = 0; i + 1 < xs.Count; i += 2) for (int x = Math.Max(0, (int)(xs[i] + m.HX + .5f)); x < Math.Min(w, xs[i + 1] + m.HX); x++) c.CopyTo(px, (z * w + x) * 3); } }
        ui.MapTexture = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, ui.MapTexture); GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgb8, w, h, 0, PixelFormat.Rgb, PixelType.UnsignedByte, px); GL.GenerateMipmap(GenerateMipmapTarget.Texture2D); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)All.LinearMipmapLinear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)All.Linear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)All.ClampToEdge); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)All.ClampToEdge);
    }

    // ------------------------------------------------------------ main loop
    public void Run(string[] args)
    {
        Args(args); win.TextInput += e => { if (typing > 0 && typed.Length < 60) typed += e.AsString; }; sim.Audio.Start(); var sw = Stopwatch.StartNew(); double last = 0; bool grabbed = false;
        while (!ShouldClose())
        {
            win.NewInputFrame(); NativeWindow.ProcessWindowEvents(false); double now = sw.Elapsed.TotalSeconds; float dt = (float)Math.Min(now - last, .1); last = now; if (!win.IsFocused && !paused) paused = true; Network(); WatchScene(dt);
            var k = win.KeyboardState; bool P(Keys x) => k.IsKeyPressed(x); if (P(Keys.F11)) win.WindowState = win.WindowState == WindowState.Fullscreen ? WindowState.Normal : WindowState.Fullscreen; if (P(Keys.F3)) debug = !debug; if (P(Keys.F12)) { Directory.CreateDirectory(Shots); shot = System.IO.Path.Combine(Shots, $"ColleyGate-{DateTime.Now:yyyyMMdd-HHmmss}.png"); }
            if (P(Keys.Escape) && typing == 0) { if (bigMap) bigMap = false; else { paused = !paused; title = false; if (!paused) set.Save(); } } if (P(Keys.M) && !paused) bigMap = !bigMap; var c = new Controls();
            if (paused) { if (Menu(k)) break; }
            else
            {
                float A(Keys p, Keys p2, Keys n, Keys n2) => (k.IsKeyDown(p) || k.IsKeyDown(p2) ? 1 : 0) - (k.IsKeyDown(n) || k.IsKeyDown(n2) ? 1 : 0); c.Move = new(A(Keys.D, Keys.Right, Keys.A, Keys.Left), A(Keys.W, Keys.Up, Keys.S, Keys.Down)); if (grabbed) c.Look = new Vector2(win.MouseState.Delta.X, -win.MouseState.Delta.Y) * .0022f * set.Mouse;
                c.Run = k.IsKeyDown(Keys.LeftShift); c.Jump = P(Keys.Space); c.Hand = k.IsKeyDown(Keys.Space); c.Horn = k.IsKeyDown(Keys.H); c.Use = P(Keys.E); c.View = P(Keys.V); c.Swap = P(Keys.C); c.Reset = P(Keys.R); c.Lights = P(Keys.L); if (P(Keys.T)) { sim.Sky.Hour = (sim.Sky.Hour + 1) % 24; sim.Say($"{(int)sim.Sky.Hour:00}:{(int)(sim.Sky.Hour % 1 * 60):00}"); } if (P(Keys.Y)) sim.SetWeather((sim.Weather + 1) % 3);
            }
            bool want = !paused; if (want != grabbed) { win.CursorState = want ? CursorState.Grabbed : CursorState.Normal; grabbed = want; }
            if (!paused) { sim.Update(dt, c); time += dt; } else { sim.ToastT -= dt; sim.Audio.EngineVol = 0; sim.Audio.Skid = 0; sim.Audio.Horn = 0; }
            fps = M.Lerp(fps, 1 / MathF.Max(dt, .001f), .05f); var fb = win.FramebufferSize; if (fb.X < 16 || fb.Y < 16) { Thread.Sleep(30); continue; } Frame(dt, fb.X, fb.Y, 0); if (shot != null) { Save(shot, fb.X, fb.Y); sim.Say("Saved " + System.IO.Path.GetFileName(shot)); shot = null; } win.Context.SwapBuffers();
        }
        LeaveGame(); set.Save(); sim.Audio.Dispose();
    }
    unsafe bool ShouldClose() => GLFW.WindowShouldClose(win.WindowPtr); string? shot; static string Shots => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ColleyGate");
    public static void Save(string f, byte[] b, int w, int h) => Png.Save(f, w, h, b);
    public static void Save(string f, int w, int h) { var b = new byte[w * h * 3]; GL.PixelStore(PixelStoreParameter.PackAlignment, 1); GL.ReadPixels(0, 0, w, h, PixelFormat.Rgb, PixelType.UnsignedByte, b); Png.Save(f, w, h, b); }

    void Camera(float dt)
    {
        var s = sim; float yaw = s.LookYaw, pitch = s.LookPitch, wantFov = 1.02f; Vector3 target; float dist; var m = s.Map; var car = s.Car;
        if (car != null) { target = new(car.Pos.X, car.Y + (car.S.Kind == CarKind.Bus ? 3.6f : 1.35f), car.Pos.Y); dist = car.S.Len * .95f + 1.7f + MathF.Min(car.Speed * .03f, 1f); wantFov += M.Clamp(car.Speed / 38, 0, 1) * .30f; if (s.FirstPerson) { dist = 0; float ez = car.S.Kind == CarKind.Bus ? car.S.Len / 2 - .2f : car.S.Len * .06f, ey = car.S.Kind switch { CarKind.Bus => 2.1f, CarKind.Van => 1.75f, _ => 1.32f }; target = Vector3.Transform(new(car.S.Kind == CarKind.Bus ? 0 : .36f, ey, -ez), car.Matrix); if (car.S.Kind != CarKind.Bus) target += new Vector3(car.F.X, 0, car.F.Y) * car.S.Len * .16f; } }
        else { target = new(s.Pos.X, s.Y + (s.FirstPerson || s.Inside ? 1.6f : 1.55f), s.Pos.Y); dist = s.FirstPerson || s.Inside ? 0 : 3.1f; if (!s.FirstPerson && !s.Inside) { var r = M.Right(yaw) * .38f; if (m.Push(s.Pos + r, .2f, 1.4f) == Vector2.Zero) target += new Vector3(r.X, 0, r.Y); } }
        if (s.Shake > .002f) { target.Y += MathF.Sin(time * 71) * s.Shake * .4f; yaw += MathF.Sin(time * 53) * s.Shake * .05f; } var d2 = M.Fwd(yaw); var dir = new Vector3(d2.X * MathF.Cos(pitch), MathF.Sin(pitch), d2.Y * MathF.Cos(pitch));
        float ok = dist; for (float q = .4f; q <= dist; q += .3f) { var p = target - dir * q; var f = new Vector2(p.X, p.Z); if (m.Push(f, .22f, p.Y - m.Ground(f)) != Vector2.Zero && MathF.Abs(f.X) < m.HX - 7 && MathF.Abs(f.Y) < m.HZ - 7) { ok = MathF.Max(q - .5f, .3f); break; } } camDist = ok < camDist ? ok : M.Lerp(camDist, ok, dt <= 0 ? 1 : M.Damp(5, dt)); if (dist == 0) camDist = 0;
        eye = target - dir * camDist; float gy = m.Ground(new(eye.X, eye.Z)) + .3f; if (!s.Inside && eye.Y < gy) eye.Y = gy; fov = M.Lerp(fov, wantFov, dt <= 0 ? 1 : M.Damp(3, dt)); rend.SetCamera(eye, Matrix4x4.CreateLookAt(eye, eye + dir, Vector3.UnitY), fov);
    }
    public (Vector3 eye, float yaw, float pitch)? Free;

    void Actors()
    {
        foreach (var x in Movers()) x.Items.Clear(); var s = sim; var fe = new Vector2(eye.X, eye.Z); bool lit = s.Sky.Night > .25f || s.Sky.Rain > .5f;
        void Car(Vehicle v, bool on, bool brake)
        {
            var m = v.Matrix; (Vector2.DistanceSquared(v.Pos, fe) < 65 * 65 ? cars : carsFar)[(int)v.S.Kind].Add(m, new(v.Colour, (on ? 1 : 0) + (brake ? 2 : 0))); if (Vector2.DistanceSquared(v.Pos, fe) > 150 * 150) return; float hb = v.S.Base / 2, x = v.S.Wid / 2 - .12f, ww = v.S.Kind == CarKind.Bus ? .3f : .21f; for (int i = 0; i < 4; i++) { bool f = i < 2, r = i % 2 == 1; wheel.Add(Matrix4x4.CreateRotationX(-v.Spin) * Matrix4x4.CreateScale(ww, v.S.WheelR, v.S.WheelR) * Matrix4x4.CreateRotationY(f ? -v.Steer : 0) * Matrix4x4.CreateTranslation(r ? x : -x, v.S.WheelR, f ? -hb : hb) * m, new(1, 1, 1, 0)); }
        }
        foreach (var v in s.ParkedNear(fe, 330)) Car(v, false, false); foreach (var t in s.Traffic.Cars) Car(t.V, lit, t.V.Braking); if (s.Car != null) Car(s.Car, lit || s.Headlights, s.Car.Braking);
        crowd.Begin(); var view = new Frustum(rend.ViewProj); var you = s.Car == null ? new Vector3(s.Pos.X, s.Y + 1.6f, s.Pos.Y) : eye;
        void Person(object who, Vector2 p, float y, float yaw, float phase, float walk, float speed, float air, float rise, float wide, float tall, in FigureData look, int outfit, int hair, float seed, Vector2? watch)
        {
            float d = Vector3.Distance(eye, new(p.X, y + 1, p.Y)); if (d > 170) return; var a = crowd.For(who); bool first = !a.Ready; a.Ready = true; float dt = frameDt; float K(float rate) => first || dt <= 0 ? 1 : M.Damp(rate, dt); float run = Motion.RunAt(speed);
            float turn = first || dt <= 0 ? 0 : M.Wrap(yaw - a.Yaw) / dt; a.Yaw = yaw; a.Turn += (M.Clamp(turn * speed * .10f, -1, 1) - a.Turn) * K(6); a.Lean += (M.Clamp((speed - a.Speed) / MathF.Max(dt, .004f) * .10f, -.7f, .7f) * (dt > 0 ? 1 : 0) - a.Lean) * K(5); a.Speed = speed; a.Walk += (walk - a.Walk) * K(8); a.Run += (run - a.Run) * K(7); a.Air += (air - a.Air) * K(14); a.Rise += (rise - a.Rise) * K(12);
            // eyes wander, and settle on whoever comes near
            float T = time + seed * 31, n0 = MathF.Floor(T / 1.7f), h0 = Hash(n0 + seed * 91), h1 = Hash(n0 * 1.7f + seed * 53), ly = 0, lp = 0, gx = (h0 - .5f) * 1.2f * (h1 > .45f ? 1 : 0), gy = (h1 - .6f) * .5f, smile = .25f + .5f * Hash(seed * 7);
            if (watch is { } to) { var v = to - p; float far = v.Length(), side = M.Wrap(M.Yaw(v) - yaw); if (far < 6 && far > .3f && MathF.Abs(side) < 1.5f) { ly = M.Clamp(side, -1.05f, 1.05f); lp = M.Clamp((you.Y - y - 1.56f * tall) / far, -.3f, .3f); gx = M.Clamp((side - ly) * 2 + (h0 - .5f) * .15f, -1, 1); gy = 0; smile += .4f; } }
            a.LookYaw += (ly - a.LookYaw) * K(5); a.LookPitch += (lp - a.LookPitch) * K(5); a.GazeX += (gx - a.GazeX) * K(28); a.GazeY += (gy - a.GazeY) * K(28); a.Smile += (smile - a.Smile) * K(3); a.Open += ((air > .5f ? .6f : a.Run * .28f * (1 + .5f * MathF.Sin(T * 5))) - a.Open) * K(9);
            float every = 3.1f + 2 * Hash(seed * 13), into = T % every, blink = MathF.Max(Lid(into), Hash(MathF.Floor(T / every) + seed) > .8f ? Lid(into - .28f) : 0); static float Lid(float t) => t is < 0 or > .19f ? 0 : t < .06f ? t / .06f : t < .09f ? 1 : 1 - (t - .09f) / .10f;
            var q = look; q.Face = new(blink, a.Open, M.Clamp(a.Smile, 0, 1), air > .5f ? .8f : .10f + .25f * MathF.Sin(T * .37f) - .25f * a.Run); q.Gaze = new(a.GazeX, a.GazeY, Hash(seed * 29), .35f * Hash(seed * 43));
            var st = new Stance { Phase = phase, Walk = a.Walk, Run = a.Run, Air = a.Air, Rise = a.Rise, Lean = a.Lean, Turn = a.Turn, Time = time, Seed = seed, LookYaw = a.LookYaw, LookPitch = a.LookPitch }; var root = Matrix4x4.CreateScale(tall * wide, tall, tall * wide) * Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(p.X, y, p.Y); bool vis = view.Sphere(new(p.X, y + .9f, p.Y), 1.3f);
            Func<float, float, float>? floor = air < .5f && !s.Inside && d < 14 ? (fx, fz) => { var o = Vector3.Transform(new Vector3(fx, 0, fz), root); return M.Clamp((s.Map.Ground(new(o.X, o.Z)) - y) / tall, -.18f, .18f); } : null; crowd.Add(st, root, look: q, outfit, hair, d, vis, floor);
        }
        if (lineup != null)
        { // a row of figures through one cycle of a movement, for checking the animation
            var r = M.Right(s.Yaw); for (int i = 0; i < 8; i++) { var at = s.Pos + r * (i - 3.5f) * (lineup == "face" ? .42f : 1.05f); float ph = i * M.Tau / 8, y = s.Map.Ground(at); bool run = lineup == "run", face = lineup is "face" or "idle"; float yaw = s.Yaw + (face ? 0 : M.Pi * .5f); var ped = new People.Ped { Scale = .95f + i * .013f, Speed = 1 + i * .07f, Skin = new(i == 5 ? .55f : i == 7 ? .74f : .95f), Style = i }; var kit = Outfit(ped); Person(ped, at, y, yaw, ph, face ? 0 : 1, run ? 5.6f : face ? 0 : 1.5f, lineup == "jump" ? 1 : 0, i < 4 ? 1 : 0, 1, 1, i == 0 ? Hero(0) : kit.look, i % 3, i % 5, kit.seed, null); }
        }
        else foreach (var p in s.People.All) { var k = p.Kit ??= Outfit(p); Person(p, p.Pos, s.Map.Ground(p.Pos), M.Yaw(p.Dir), p.Phase, p.Pause > 0 ? 0 : 1, p.Pause > 0 ? 0 : p.Speed, 0, 0, k.wide, p.Scale, k.look, k.outfit, k.hair, k.seed, s.Pos); }
        if (lineup == null && s.Car == null && !((s.FirstPerson || s.Inside) && Free == null)) Person(s, s.Pos, s.Y, s.Yaw, s.Phase, MathF.Min(1, s.Walk * 1.15f), s.Vel.Length(), s.Grounded ? 0 : 1, s.Vy > 0 ? 1 : 0, 1, 1.02f, Hero(s.Online?.Me ?? 0), 0, 0, .37f, null);
        if (s.Online != null) foreach (var o in s.Online.Others.Values) { if (!o.Seen) continue; if (o.Car != null) Car(o.Car, o.Now.Lights, o.Now.Braking); else Person(o, o.Now.Pos, o.Now.Y, o.Now.Yaw, o.Now.Phase, MathF.Min(1, o.Now.Walk * 1.15f), o.Now.Run ? 5.6f : 1.9f * MathF.Min(1, o.Now.Walk), 0, 0, 1, 1.02f, Hero(o.Id), 0, new[] { 0, 3, 4, 1 }[o.Id % 4], .11f * o.Id, s.Pos); }
        foreach (var g in s.World.Signals) { if (Vector2.DistanceSquared(new(g.pos.X, g.pos.Z), fe) > 220 * 220) continue; var l = s.Traffic.SignalFor(g.node, -g.dir); var f = new Vector3(g.dir.X, 0, g.dir.Y) * .02f; void B(float y, Vector3 c, bool on) => bulb.Add(Matrix4x4.CreateTranslation(g.pos + f + new Vector3(0, y, 0)), new(c * (on ? 1.6f : .02f), 0)); B(.3f, new(1, .05f, .03f), l is Traffic.Lamp.Red or Traffic.Lamp.RedAmber); B(0, new(1, .5f, .02f), l is Traffic.Lamp.Amber or Traffic.Lamp.RedAmber); B(-.3f, new(.05f, 1, .35f), l == Traffic.Lamp.Green); }
        // lights
        rend.Lights.Clear(); if (s.Sky.Night > .05f) foreach (var l in s.World.Lamps) if (Vector3.DistanceSquared(l, eye) < 95 * 95) rend.Lights.Add(new() { Pos = l, Range = 19, Color = new Vector3(1, .74f, .42f) * 5.2f * s.Sky.Night, Dir = -Vector3.UnitY, Cone = .12f });
        void Beam(Vehicle v) { var f = v.F; rend.Lights.Add(new() { Pos = new(v.Pos.X + f.X * (v.S.Len / 2 + .1f), v.Y + .7f, v.Pos.Y + f.Y * (v.S.Len / 2 + .1f)), Range = 42, Color = new Vector3(1, .95f, .85f) * 15 * MathF.Max(s.Sky.Night, .12f), Dir = Vector3.Normalize(new(f.X, -.07f + MathF.Sin(v.Pitch), f.Y)), Cone = .84f }); }
        if (s.Sky.Night > .25f) foreach (var t in s.Traffic.Cars) if (Vector2.DistanceSquared(t.V.Pos, fe) < 70 * 70) Beam(t.V); if (s.Car != null && (lit || s.Headlights)) Beam(s.Car);
        foreach (var x in Movers()) x.Upload(); foreach (var x in Brushwork()) x.Upload(); crowd.Upload(); scene.Prepare(eye);
    }
    readonly Crowd crowd; float frameDt; string? lineup; static float Hash(float x) { x = MathF.Sin(x * 127.1f + 311.7f) * 43758.547f; return x - MathF.Floor(x); }
    static Vector3 Lin(int hex) { float C(int v) => MathF.Pow((v & 255) / 255f, 2.2f); return new(C(hex >> 16), C(hex >> 8), C(hex)); } static Vector4 V(Vector3 c) => new(c, 0);
    static readonly Vector3[] SkinTones = [Lin(0xf6d3bd), Lin(0xefc4a6), Lin(0xd9a27e), Lin(0xa8806a), Lin(0x7c5b4c)], Tops = [Lin(0x33405e), Lin(0x7d8f7a), Lin(0xa8957c), Lin(0x8c3a3a), Lin(0xc4bdae), Lin(0x4a4d55), Lin(0xc98a4b), Lin(0x5c7ea3), Lin(0x74607f), Lin(0x2b2c31)], Trousers = [Lin(0x3d506e), Lin(0x2c3445), Lin(0x5f5a52), Lin(0x8d8168), Lin(0x33333a)], HairTones = [Lin(0x2a211f), Lin(0x453028), Lin(0x6d4a34), Lin(0xa47c4e), Lin(0x8b4a2c), Lin(0x8d8a88)], Shoes = [Lin(0xc9c6bf), Lin(0x2d2a2c), Lin(0x7a4c34)];
    /// Clothes for a passer-by, chosen once and kept.
    static Kit Outfit(People.Ped p) { float s = Hash(p.Scale * 977 + p.Speed * 313); T Of<T>(T[] a, float k) => a[(int)(Hash(s * 71 + k) * a.Length) % a.Length]; int tone = p.Skin.X > .8f ? p.Skin.X > .9f ? 0 : 1 : p.Skin.X > .7f ? 2 : p.Skin.X > .5f ? 3 : 4; return new() { seed = s, outfit = p.Style % 3, hair = (int)(Hash(s * 17 + 3) * 5) % 5, wide = .94f + .12f * Hash(s * 5), look = new() { Skin = V(SkinTones[tone]), Top = V(Of(Tops, 1)), Legs = V(Of(Trousers, 2)), Hair = V(tone > 2 ? HairTones[0] : Of(HairTones, 3)), Shirt = V(Of(Tops, 4)), Shoes = V(Of(Shoes, 5)) } }; }
    static FigureData Hero(int team) => new() { Skin = V(SkinTones[0]), Top = V(TeamColours[team % TeamColours.Length] * 1.15f), Legs = V(Lin(0x39445c)), Hair = V(Lin(0x3a2a26)), Shirt = V(Lin(0xcfcdc7)), Shoes = V(Shoes[0]) };
    IEnumerable<InstancedMesh> Movers() => cars.Concat(carsFar).Concat([wheel, bulb]);
    public void Frame(float dt, int w, int h, int target)
    {
        frameDt = dt; rend.Auto = set.Auto && !offscreen; rend.Begin(w, h); rend.Time = time; if (title && Free == null) { float a = -.95f + MathF.Sin(menuT += dt * .05f) * .35f; Free = (new(62, sim.Map.Terrain(62, 78) + 24, 78), a, -.2f); } else if (!title && titleCam) { Free = null; camDist = 0; } titleCam = title; if (Free is { } fr) { eye = fr.eye; var d2 = M.Fwd(fr.yaw); rend.SetCamera(eye, Matrix4x4.CreateLookAt(eye, eye + new Vector3(d2.X * MathF.Cos(fr.pitch), MathF.Sin(fr.pitch), d2.Y * MathF.Cos(fr.pitch)), Vector3.UnitY), 1.0f); } else Camera(dt); Own.Start(); Painted(dt); Actors(); Own.Stop();
        rend.Shadows(sim.Sky, (i, f, s, si) => { if (!set.Shadows) return; sim.World.DrawShadow(i, f, eye, s, si); if (i < 2) { si.Use(); foreach (var x in Movers()) x.Draw(); rend.SkinnedDepth.Use(); crowd.Draw(true); } scene.Draw(si); });
        Rooms(); rend.Dry = Within; rend.Scene(sim.Sky, (f, s, si) => { if (Within) DrawRooms(s, si); rend.Mark?.Invoke("depth"); if (!Seen) rend.Prepass(_ => sim.World.DrawDepth(f, eye, 160)); sim.World.Mark = rend.Mark; rend.Mark?.Invoke("buildings"); Cut(s); sim.World.DrawScene(f, eye, s, si, 420); s.Use(); s.Set("uCutN", 0); s.Set("uPolyN", 0); if (!Within) DrawRooms(s, si); rend.Mark?.Invoke("people+cars"); si.Use(); foreach (var x in Movers()) x.Draw(); foreach (var x in Brushwork()) x.Draw(); scene.Draw(si); rend.Skinned.Use(); crowd.Draw(false); si.Use(); sim.World.DrawGrass(eye, f, Seen ? sim.In : null); }); rend.Post(target, sim.Sky, w, h); ui.Begin(w, h); Hud(dt); ui.End(); rend.Finish();
    }

    // ------------------------------------------------------------ HUD
    static readonly uint Ink = M.Hex(0x2b1a1c), Dim = M.Hex(0x6d5648), Panel = M.Hex(0xfafcff, .90f), Gold = M.Hex(0x2a78b8);
    static readonly (string, string)[] Keys1 = [("W A S D", "Walk / drive"), ("Mouse", "Look around"), ("E", "Doors / get in a car"), ("Space", "Jump, climb / handbrake"), ("Shift", "Run"), ("C", "Change vehicle (stopped)"), ("V", "First / third person"), ("H   L", "Horn / headlights"), ("T   Y", "Time +1 h / weather"), ("M", "Full map"), ("R", "Back to the road"), ("F11  F12", "Full screen / screenshot")];
    void Hud(float dt)
    {
        float W = ui.Screen.X, H = ui.Screen.Y; if (Free != null && offscreen && !paused) return; if (paused) { DrawMenu(W, H); if (title) Free = null; return; } if (bigMap) { BigMap(W, H); return; } var s = sim; var p = s.Focus;
        Tags(W, H);
        streetT -= dt; if (streetT <= 0) { streetT = .25f; var n = s.Map.StreetAt(p, out float d); street = s.Inside ? s.In!.Name != "" ? s.In.Name : "Indoors" : d < 25 ? n : "Off road"; }
        // minimap, heading up
        const float R = 92; float cx = 24 + R, cy = H - 24 - R, zoom = s.Car != null ? 150 + s.Car.Speed * 3 : 105;  var f = M.Fwd(s.LookYaw) * zoom; var r = M.Right(s.LookYaw) * zoom; Vector2 U(Vector2 q) => new((q.X + s.Map.HX) / (2 * s.Map.HX), (q.Y + s.Map.HZ) / (2 * s.Map.HZ)); ui.Map(cx - R, cy - R, 2 * R, 2 * R, U(p + f - r), U(p + f + r), U(p - f + r), U(p - f - r), R);
        ui.Enso(cx, cy, R + 4, 1, Ink); Arrow(new(cx, cy), (s.Car?.Yaw ?? s.Yaw) - s.LookYaw, 9); float na = -s.LookYaw; ui.Text("N", cx + MathF.Sin(na) * (R - 11), cy - MathF.Cos(na) * (R - 11) - 8, 15, Ink, .5f);
        float tw = MathF.Max(ui.BrushWidth(street, 23), 110) + 44; ui.Brush(cx + R + 14, H - 24 - 66, tw, 68, Panel); ui.BrushText(street, cx + R + 34, H - 24 - 55, 23, Ink); ui.Text($"{(int)s.Sky.Hour:00}:{(int)(s.Sky.Hour % 1 * 60):00}", cx + R + 34, H - 24 - 24, 15, Dim);
        if (s.Car != null)
        {
            var c = s.Car; float v = MathF.Abs(c.Forward) * (set.Kmh ? 3.6f : 2.237f); float q = M.Clamp((c.Rpm - 600) / 5800, 0, 1), x = W - 24 - 176, y = H - 24 - 176; ui.Enso(x + 88, y + 88, 84, 1, Panel, true); ui.Enso(x + 88, y + 88, 80, MathF.Max(.03f, q), q > .85f ? Gold : M.Hex(0x12b5c9)); ui.BrushText(((int)(v + .5f)).ToString(), x + 88, y + 40, 58, Ink, .5f); ui.Text(set.Kmh ? "km/h" : "mph", x + 88, y + 114, 16, Dim, .5f); ui.Text(c.Reverse ? "R" : c.Speed < .3f && c.Throttle < .05f ? "N" : c.Gear.ToString(), x + 88, y + 132, 22, Gold, .5f);
        }
        else if (s.DoorAt() is { } dr && !(!s.Inside && s.Usable() is { } uc && Vector2.Distance(dr.door.At, s.Pos) >= MathF.Max(0, Vector2.Distance(uc.Pos, s.Pos) - uc.S.Wid / 2))) Hint(W, H, "E", dr.leaf?.Want == true ? "Close the door" : "Open the door");
        else if (!s.Inside && s.Usable() is { } u) Hint(W, H, "E", "Drive the " + u.S.Name.ToLowerInvariant());
        if (s.ToastT > 0) { float a = M.Clamp(s.ToastT * 2, 0, 1), w = ui.BrushWidth(s.Toast, 21) + 60; ui.Brush(W / 2 - w / 2, 34, w, 52, M.Hex(0xfafcff, .92f * a)); ui.BrushText(s.Toast, W / 2, 46, 21, M.Hex(0x2b1a1c, a), .5f); }
        if (debug) { ui.Rect(16, 16, 360, 92, Panel, 6); ui.Text($"{fps:0} fps   graphics {rend.GpuMs:0.0} ms   {rend.Scale * 100:0}% scale   {rend.Msaas}x", 28, 24, 16, Ink); ui.Text($"x {p.X:0.0}  z {p.Y:0.0}  y {s.Y:0.0}  {s.Map.SurfaceAt(p)}", 28, 44, 16, Ink); ui.Text($"{s.Traffic.Cars.Count} cars  {s.People.All.Count} people  {s.Parked.Count} parked", 28, 64, 16, Ink); ui.Text("audio: " + s.Audio.Status, 28, 84, 14, Dim); }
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
    void Hint(float W, float H, string k, string t) { float w = ui.BrushWidth(t, 20) + 92; float x = W / 2 - w / 2, y = H - 104; ui.Brush(x, y, w, 52, Panel); ui.Enso(x + 36, y + 26, 17, 1, Gold, true); ui.Text(k, x + 36, y + 15, 19, M.Hex(0xfdf6e3), .5f); ui.BrushText(t, x + 64, y + 14, 20, Ink); }
    void Arrow(Vector2 c, float a, float s) { Vector2 D(float t, float l) => c + new Vector2(MathF.Sin(a + t), -MathF.Cos(a + t)) * l; ui.Tri(D(0, s * 1.6f), D(2.5f, s * 1.45f), D(-2.5f, s * 1.45f), M.Hex(0x14181a)); ui.Tri(D(0, s * 1.2f), D(2.5f, s * 1.05f), D(-2.5f, s * 1.05f), Gold); }
    void BigMap(float W, float H)
    {
        var m = sim.Map; ui.Rect(0, 0, W, H, M.Hex(0xf1e6cb, .97f)); float k = MathF.Min((W - 60) / (2 * m.HX), (H - 60) / (2 * m.HZ)), w = 2 * m.HX * k, h = 2 * m.HZ * k, x = (W - w) / 2, y = (H - h) / 2; ui.Map(x, y, w, h, new(0, 0), new(1, 0), new(1, 1), new(0, 1), 0); Vector2 P(Vector2 q) => new(x + (q.X + m.HX) * k, y + (q.Y + m.HZ) * k); var used = new List<(float, float, float, float)>(); var seen = new HashSet<string>();
        foreach (var e in m.Edges.Where(e => e.n != "" && e.Rank <= 4 || e.Len > 170 && e.n != "").OrderBy(e => e.Rank).ThenByDescending(e => e.Len)) { if (seen.Contains(e.n)) continue; var q = P(new Path(e.Pts).Pos(e.Len / 2, out _)); float s = e.Rank <= 3 ? 14 : 11, tw = ui.Width(e.n, s) + 8; var b = (q.X - tw / 2, q.Y - s * .7f, q.X + tw / 2, q.Y + s * .7f); if (b.Item1 < x || b.Item3 > x + w || b.Item2 < y || b.Item4 > y + h || used.Any(o => b.Item1 < o.Item3 && b.Item3 > o.Item1 && b.Item2 < o.Item4 && b.Item4 > o.Item2)) continue; used.Add(b); seen.Add(e.n); ui.Rect(b.Item1, b.Item2, tw, s * 1.4f, M.Hex(0xf4e8cc, .85f), 3); ui.Text(e.n, q.X, b.Item2 + s * .06f, s, Ink, .5f); }
        Arrow(P(sim.Focus), sim.Car?.Yaw ?? sim.Yaw, 10);
    }
    (string, string)[] Items() => [(title ? "Start" : "Resume", ""), (sim.Online == null ? "Host a game" : "Leave the game", ""), ("Join a game...", ""), ("Your name: " + set.Name, ""), ("Time of day", $"{(int)sim.Sky.Hour:00}:00"), ("Weather", sim.Weather switch { 0 => "Clear", 1 => "Overcast", _ => "Rain" }), ("Traffic", set.Traffic.ToString()), ("Pedestrians", set.People.ToString()), ("Shadows", set.Shadows ? "On" : "Off"), ("V-sync", set.Sync ? "On" : "Off"), ("Hold 100 fps", set.Auto ? "On" : "Off"), ("Speed in", set.Kmh ? "km/h" : "mph"), ("Mouse speed", $"{set.Mouse:0.0}"), ("Volume", $"{set.Volume * 100:0}%"), ("Quit", "")];
    float MenuY(float H) => H / 2 - 170; float MenuX(float W) => W / 2 - 400;
    bool Menu(KeyboardState k)
    {
        if (typing > 0)
        {
            if (k.IsKeyPressed(Keys.Backspace)) typed = typed.Length > 0 ? typed[..^1] : ""; if (k.IsKeyDown(Keys.LeftControl) && k.IsKeyPressed(Keys.V)) typed = (typed + win.ClipboardString.Trim())[..Math.Min(60, (typed + win.ClipboardString.Trim()).Length)]; if (k.IsKeyPressed(Keys.Escape)) typing = 0;
            else if (k.IsKeyPressed(Keys.Enter) && typed.Trim() != "") { if (typing == 1) { set.Address = typed.Trim(); JoinGame(set.Address); paused = title = false; } else set.Name = typed.Trim()[..Math.Min(16, typed.Trim().Length)]; typing = 0; set.Save(); } return false;
        }
        var it = Items(); if (k.IsKeyPressed(Keys.Down) || k.IsKeyPressed(Keys.S)) sel = (sel + 1) % it.Length; if (k.IsKeyPressed(Keys.Up) || k.IsKeyPressed(Keys.W)) sel = (sel + it.Length - 1) % it.Length; var fb = win.ClientSize; float sc = MathF.Max(.6f, fb.Y / 900f); var mp = new Vector2(win.MouseState.X, win.MouseState.Y) / sc; float W = fb.X / sc, H = fb.Y / sc; int hov = (int)MathF.Floor((mp.Y - MenuY(H)) / 34); bool over = hov >= 0 && hov < it.Length && mp.X > MenuX(W) && mp.X < MenuX(W) + 360; if (over && win.MouseState.Delta.LengthSquared > 0) sel = hov;
        int d = (k.IsKeyPressed(Keys.Right) || k.IsKeyPressed(Keys.D) ? 1 : 0) - (k.IsKeyPressed(Keys.Left) || k.IsKeyPressed(Keys.A) ? 1 : 0); bool go = k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Space); if (over && win.MouseState.IsButtonPressed(MouseButton.Left)) { if (it[hov].Item2 == "") go = true; else d = mp.X < MenuX(W) + 225 ? -1 : 1; } if (go && it[sel].Item2 != "") d = 1;
        if (go && sel == 0) { paused = title = false; set.Save(); } if (go && sel == it.Length - 1) return true; if (go && sel == 1) { if (sim.Online != null) LeaveGame(); else { HostGame(); paused = title = false; } return false; } if (go && sel is 2 or 3 && go) { typing = sel - 1; typed = sel == 2 ? set.Address : set.Name; return false; } if (d == 0) return false;
        switch (sel - 3) { case 1: sim.Sky.Hour = (MathF.Floor(sim.Sky.Hour) + d + 24) % 24; sim.Sky.Update(); break; case 2: sim.Weather = (sim.Weather + d + 3) % 3; sim.Sky.Cloud = sim.Weather == 0 ? .35f : 1; sim.Sky.Rain = sim.Sky.Wet = sim.Weather == 2 ? 1 : 0; sim.Sky.Update(); break; case 3: set.Traffic = Math.Clamp(set.Traffic + d * 15, 0, 90); break; case 4: set.People = Math.Clamp(set.People + d * 20, 0, 140); break; case 5: set.Shadows = !set.Shadows; break; case 6: set.Sync = !set.Sync; break; case 7: set.Auto = !set.Auto; break; case 8: set.Kmh = !set.Kmh; break; case 9: set.Mouse = M.Clamp(set.Mouse + d * .1f, .2f, 3); break; case 10: set.Volume = M.Clamp(set.Volume + d * .1f, 0, 1); break; } Apply(); return false;
    }
    void DrawMenu(float W, float H)
    {
        float x = MenuX(W), y = MenuY(H); ui.Rect(0, 0, W, H, M.Hex(0xe8f1fa, .18f)); ui.Brush(x - 60, y - 160, 920, 704, M.Hex(0xfafcff, .93f)); ui.BrushText("Colley Gate", x - 4, y - 124, 78, Ink); ui.Text("Cradley, Halesowen", x + 3, y - 34, 18, Dim); var it = Items();
        for (int i = 0; i < it.Length; i++) { float yy = y + i * 34; if (i == sel) ui.Brush(x - 22, yy - 3, 396, 38, Gold); uint c = i == sel ? M.Hex(0xfdf6e3) : Ink; ui.Text(it[i].Item1, x, yy + 5, 19, c); if (it[i].Item2 != "") { ui.Text(it[i].Item2, x + 285, yy + 5, 19, c, .5f); if (i == sel) { ui.Text("<", x + 225, yy + 5, 19, c, .5f); ui.Text(">", x + 345, yy + 5, 19, c, .5f); } } }
        float kx = W / 2 + 60; ui.Brush(kx - 34, y - 18, 396, 12 * 30 + 36, M.Hex(0xdfe8f1, .75f)); for (int i = 0; i < Keys1.Length; i++) { ui.Text(Keys1[i].Item1, kx, y + 4 + i * 30, 16, Gold); ui.Text(Keys1[i].Item2, kx + 104, y + 4 + i * 30, 16, Ink); } ui.Text("Map data © OpenStreetMap contributors, Overture Maps. Terrain: Mapzen / AWS Terrain Tiles.", W / 2, y + 517, 13, Dim, .5f); if (sim.ToastT > 0) ui.Text(sim.Toast, kx, y + 400, 17, Gold);
        if (typing > 0) { ui.Rect(W / 2 - 264, H / 2 - 74, 528, 148, Ink, 14); ui.Rect(W / 2 - 260, H / 2 - 70, 520, 140, M.Hex(0xfbf3df), 11); ui.Text(typing == 1 ? "Host's address (add :port if it isn't 27750)" : "Your name", W / 2 - 236, H / 2 - 54, 17, Dim); ui.Rect(W / 2 - 240, H / 2 - 22, 480, 42, M.Hex(0xe6d5b0), 6); float te = ui.Text(typed, W / 2 - 228, H / 2 - 13, 22, Ink); ui.Rect(te + 2, H / 2 - 14, 2, 26, Gold); ui.Text("Enter to confirm, Esc to cancel", W / 2 - 236, H / 2 + 34, 14, Dim); }
    }

    // ------------------------------------------------------------ scripted screenshots (used for development)
    void Args(string[] a)
    {
        string? O(string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } if (O("--name") is { } nm) set.Name = nm; if (O("--at") is { } at) { var q = at.Split(','); sim.Pos = new(float.Parse(q[0]), float.Parse(q[1])); sim.Pos += sim.Map.Push(sim.Pos, .35f); sim.Y = sim.Map.Ground(sim.Pos); paused = title = false; }
        if (a.Contains("--host")) { HostGame(int.TryParse(O("--host"), out int p) ? p : Online.Port); paused = title = false; } if (O("--join") is { } j) { JoinGame(j); paused = title = false; }
    }
    public void Shot(string[] a, int w, int h)
    {
        if (a.Contains("--host") || a.Contains("--join"))
        { // real-time session for testing two copies against each other
            Args(a); int wi = Array.IndexOf(a, "--wait"); float end = wi >= 0 ? float.Parse(a[wi + 1]) : 5, last = 0; var clock = Stopwatch.StartNew(); if (a.Contains("--car") && sim.ParkedNear(sim.Pos, 90).OrderBy(v => Vector2.Distance(v.Pos, sim.Pos)).FirstOrDefault() is { } mine) sim.Enter(mine);
            while (clock.Elapsed.TotalSeconds < end) { float now = (float)clock.Elapsed.TotalSeconds, d = now - last; last = now; Network(); sim.Update(d, new() { Move = new(0, a.Contains("--walk") && now > end * .5f ? 1 : 0) }); time += d; Thread.Sleep(8); } Console.WriteLine($"online: {(sim.Online == null ? "ended " + sim.Toast : $"id {sim.Online.Me}, sees {string.Join(", ", sim.Online.Others.Values.Select(o => $"{o.Name} at {o.Now.Pos.X:0.0},{o.Now.Pos.Y:0.0}{(o.Now.InCar ? " driving" : "")}"))}, corrections {sim.Online.Corrections}")}"); var on = sim.Online; sim.ToastT = 0;
        }
        string? O(string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } float F(string n, float d) => O(n) is { } s ? float.Parse(s) : d; paused = a.Contains("--menu"); title = paused; bigMap = a.Contains("--map"); debug = a.Contains("--debug"); sim.Sky.Hour = F("--hour", 14.5f); sim.Weather = (int)F("--weather", 0); sim.Sky.Cloud = sim.Weather > 0 ? 1 : .35f; sim.Sky.Rain = sim.Sky.Wet = sim.Weather == 2 ? 1 : 0; sim.Sky.Update();
        if (O("--at") is { } at) { var q = at.Split(','); var p = new Vector2(float.Parse(q[0]), float.Parse(q[1])); sim.Pos = p; sim.Y = sim.Map.Ground(p); sim.Traffic.Cars.Clear(); sim.People.All.Clear(); for (int i = 0; i < 300 && sim.Traffic.Cars.Count < 45; i++) sim.Traffic.Spawn(p, 14, 380); for (int i = 0; i < 300 && sim.People.All.Count < 50; i++) sim.People.Spawn(p, 5, 150, null); }
        if (a.Contains("--car") && sim.ParkedNear(sim.Pos, 90).OrderBy(v => Vector2.Distance(v.Pos, sim.Pos)).FirstOrDefault() is { } car) { sim.Enter(car); if (O("--at") != null) sim.ResetCar(); } if (O("--kind") is { } kd && sim.Car != null) while ((int)sim.Car.S.Kind != int.Parse(kd)) sim.Update(.01f, new() { Swap = true }, false);
        if (O("--yaw") != null) { sim.LookYaw = F("--yaw", 0) * M.Pi / 180; if (sim.Car == null) sim.Yaw = sim.LookYaw; } sim.LookPitch = F("--pitch", -5) * M.Pi / 180; sim.FirstPerson = a.Contains("--fp"); var c = new Controls { Move = new(F("--steer", 0), F("--throttle", 0)), Run = a.Contains("--run") }; for (float t = 0, e = F("--sim", 1); t < e; t += 1 / 60f) { c.Hand = a.Contains("--hand") && t > e * .72f; sim.Update(1 / 60f, c, false); time += 1 / 60f; Painted(1 / 60f); sim.SinceLook = sim.Car != null && O("--yaw") == null ? 9 : 0; } sim.ToastT = 0;
        if (O("--enter") is { } en) { var q = en.Split(','); var d = sim.World.AllDoors.Where(z => z.Shell.Id == int.Parse(q[0])).OrderBy(z => z.Door.Kind).ElementAt(q.Length > 2 ? int.Parse(q[2]) : 0); sim.OpenDoor(d); float lf = q.Length > 1 ? float.Parse(q[1]) : 0; int lv = (int)MathF.Floor(lf); Console.WriteLine($"{sim.In!.Kind} '{sim.In.Name}' floors {sim.In.Floors.Count}, rooms {string.Join(" ", sim.In.Rooms.Select(z => z.Level + z.Use))}"); if (lv < 0) { sim.Pos = d.At + d.Out * -lf; sim.Y = sim.Map.Ground(sim.Pos); if (O("--yaw") == null) sim.LookYaw = M.Yaw(-d.Out); } else { sim.Inside = true; int ri = q.Length > 3 ? int.Parse(q[3]) : -1; var sd = new Vector2(sim.Sky.SunDir.X, sim.Sky.SunDir.Z); var room = ri == -2 ? sim.In.Rooms.Where(z => z.Level == lv).OrderByDescending(z => sim.In.Shell.Holes.Where(h => h.Kind == Hole.Window && Vector2.Dot(sim.In.Shell.Out(h.Edge), sd) > .2f && Vector2.Distance(sim.In.Shell.At(h.Edge, h.Mid), z.Mid) < 4).Sum(h => h.Width)).First() : ri >= 0 ? sim.In.Rooms.Where(z => z.Level == lv).ElementAtOrDefault(ri) : null; sim.Pos = room != null ? sim.In.Corner(room) : d.At - d.Out * .5f; sim.Y = sim.In.Floors[lv]; if (O("--yaw") == null) sim.LookYaw = M.Yaw(room != null ? room.Mid - sim.Pos : -d.Out); } }
        if (O("--lineup") is { } lu) { lineup = lu; sim.FirstPerson = true; }
        if (O("--free") is { } fr) { var q = fr.Split(',').Select(float.Parse).ToArray(); Free = (new(q[0], sim.Map.Terrain(q[0], q[1]) + q[2], q[1]), q[3] * M.Pi / 180, q[4] * M.Pi / 180); }
        int tex = GL.GenTexture(), fbo = GL.GenFramebuffer(); GL.BindTexture(TextureTarget.Texture2D, tex); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgb8, w, h, 0, PixelFormat.Rgb, PixelType.UnsignedByte, 0); GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo); GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, tex, 0);
        var sw = Stopwatch.StartNew(); Frame(0, w, h, fbo); GL.Finish(); GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo); Save(O("--shot")!, w, h); var err = GL.GetError(); Console.WriteLine($"frame {sw.ElapsedMilliseconds} ms, chunks {sim.World.DrawnChunks}, {sim.World.DrawnTris / 1000}k static tris, gl {err}, pos {sim.Focus}, street {street}");
    }
}

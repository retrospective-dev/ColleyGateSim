using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// What turns up when a chase gets serious: roadblocks, spikes, and a helicopter.
public sealed class Pursuit : Feature
{
    public override string Name => "Roadblocks and helicopter"; public sealed class Block { public Vector2 At, Dir; public float Half, Age; public bool Spikes, Used; public readonly List<Vehicle> Cars = new(); public readonly List<Extra_> Crew = new(); }
    public readonly List<Block> Blocks = new(); public Vector3 Heli; public bool Flying; public float Fuel = 75, Lock; Vector3 hv; Vector2 beam; bool posed; float next = 6, spin, flat, sway; public float Flat => flat; bool said;
    public override void Start() => On<WantedChanged>(w => { if (w.Level == 0) { Recall(); next = 6; } });
    public override void Update(float dt)
    {
        spin += dt * 24; if (flat > 0 && Car is { } fv) { flat -= dt; sway += dt * 7; if (fv.Speed > 6) { fv.Vel *= MathF.Exp(-dt * .33f); fv.W += MathF.Sin(sway) * dt * 1.6f; if (Random(0, 1) < dt * 14) Sim.Show(FxKind.Spark, new Vector3(fv.Pos.X - fv.F.X, fv.Y + .1f, fv.Pos.Y - fv.F.Y), new Vector3(-fv.F.X, .5f, -fv.F.Y) * 2); } if (flat <= 0) Say("Tyres holding again"); } else if (Car == null) flat = 0;
        if (!Sim.Wanted || !Sim.Playing) { Recall(); Fly(dt, false); for (int i = Blocks.Count - 1; i >= 0; i--) if (!Close(Blocks[i].At, 70) || (Blocks[i].Age += dt) > 60) Drop(i); return; }
        if (Sim.Level >= 2 && Car is { } me && me.Speed > 8 && (next -= dt) <= 0) next = Blocks.Count < 2 && Lay(me) ? 19 - Sim.Level * 3 : 2.5f;
        for (int i = Blocks.Count - 1; i >= 0; i--)
        {
            var b = Blocks[i]; b.Age += dt; if (b.Age > 4 && !Close(b.At, 190) || b.Age > 70) { Drop(i); continue; } foreach (var f in b.Crew) { if (People.Tumble(f.P, Sim.Map, dt)) continue; f.P.Dir = M.Norm(Player - f.P.Pos); f.Aim = Sim.Level >= 3 && Close(f.P.Pos, 40); if (Car is { } q && Vector2.Distance(q.Pos, f.P.Pos) < q.Rad + .5f && q.Speed > 3) People.Knock(f.P, new(q.Vel.X * .5f, 4, q.Vel.Y * .5f), 5); }
            if (b.Spikes && !b.Used && Car is { Air: false } v) { var o = v.Pos - b.At; float along = Vector2.Dot(o, b.Dir), across = Vector2.Dot(o, M.RightOf(b.Dir)); if (MathF.Abs(along) < v.S.Len / 2 && MathF.Abs(across) < b.Half && v.Speed > 3) { b.Used = true; flat = 9; v.Drift = 0; Sim.Damage(v, 6); Sim.Audio.Ping(); Pop("POP!", v.Pos); Say("Stinger! Your tyres have gone"); } }
        }
        Fly(dt, Sim.Level >= 3 && Fuel > 0);
    }
    /// Puts a block on the road a few seconds ahead of the way you are going.
    public bool Lay(Vehicle me)
    {
        var to = me.Pos + me.F * 260; var end = Sim.Road_(to).at; if (Sim.Roads.Go(me.Pos, end, me.F) is not { } way || way.Len < 110) return false; float s = M.Clamp(me.Speed * 5.5f, 85, way.Len - 12); var at = way.Pos(s, out var d); if (Sim.NearSchool(at, 110) || Close(at, 70)) return false; if (Vector2.Dot(M.Norm(at - me.Pos), me.F) < .3f) return false; float half = 1.5f; while (half < 6 && Sim.Map.SurfaceAt(at + M.RightOf(d) * (half + .5f)) == Surf.Road && Sim.Map.SurfaceAt(at - M.RightOf(d) * (half + .5f)) == Surf.Road) half += .5f; if (half < 2) return false;
        foreach (var t in Sim.Traffic.Cars.ToArray()) if (Vector2.Distance(t.V.Pos, at) < 12) Sim.Traffic.Take(t); var b = new Block { At = at, Dir = d, Half = half, Spikes = Blocks.Count(z => z.Spikes) == 0 && Random(0, 1) < .5f }; var r = M.RightOf(d);
        foreach (int k in b.Spikes ? new[] { 1 } : new[] { -1, 1 }) { var p = at + r * k * (b.Spikes ? half + 1.2f : MathF.Max(2.3f, half * .75f)) + d * (b.Spikes ? 3 : 0); if (!Clear(p) || Sim.ParkedNear(p, 6).Any(v => Vector2.Distance(v.Pos, p) < 4)) continue; b.Cars.Add(AddCar(CarKind.Police, p, M.Yaw(b.Spikes ? d : r * k) + (b.Spikes ? 0 : .35f * k), new(.95f, .96f, .98f))); }
        foreach (int k in new[] { -1, 1 }) { var p = at + r * k * (half + 1.6f) + d * 2.5f; if (!Clear(p)) continue; var ped = Sim.People.Extra(p, -d); ped.Officer = true; ped.Top = new(.80f, .92f, .12f); ped.Legs = new(.07f, .08f, .13f); ped.Style = 100; var e = new Extra_(ped) { Gun = 1 }; b.Crew.Add(e); Sim.Folk_.Add(e); } if (b.Cars.Count == 0 && !b.Spikes) { foreach (var e in b.Crew) Sim.Folk_.Remove(e); return false; } Blocks.Add(b); Say(b.Spikes ? "Stinger ahead!" : "Roadblock ahead!"); return true;
    }
    void Drop(int i) { var b = Blocks[i]; foreach (var v in b.Cars) if (v != Car) Remove(v); foreach (var e in b.Crew) Sim.Folk_.Remove(e); Blocks.RemoveAt(i); }
    void Recall() { Fuel = 75; Lock = 0; said = false; }
    /// It keeps you in the light while it can see you. Get indoors, under the trees, or wait for it to run low.
    void Fly(float dt, bool want)
    {
        if (!Flying) { if (!want) { Sim.Audio.Rotor = 0; return; } Flying = true; Heli = On(Player + M.Fwd(Sim.LookYaw + 2.4f) * 190, 60); hv = default; beam = Player; if (!said) Say("Helicopter! Get out of the light"); said = true; }
        float a = spin * .012f; var orbit = Player + (Car?.Vel ?? default) * 1.2f + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 24; var goal = want ? On(orbit, 34) : Heli + new Vector3(60, 14, 40); var pull = goal - Heli; float max = want ? 38 : 26; var wish = pull.Length() > 1 ? Vector3.Normalize(pull) * MathF.Min(max, pull.Length() * .8f) : default; hv += (wish - hv) * M.Damp(1.1f, dt); Heli += hv * dt; if (!want && Vector2.Distance(new(Heli.X, Heli.Z), Player) > 230) { Flying = false; Sim.Audio.Rotor = 0; return; }
        if (want) Fuel -= dt; if (want && Fuel <= 0) Say("The helicopter's gone for fuel"); beam += (Player - beam) * M.Damp(Hidden ? .1f : 1.5f, dt); bool lit = want && !Hidden && Vector2.Distance(beam, Player) < 6.5f && Vector2.Distance(new(Heli.X, Heli.Z), Player) < 80; Lock = lit ? Lock + dt : 0; if (lit) { Sim.Police.Unseen = 0; Sim.Police.Spotted = true; Sim.Heat = MathF.Min(1, Sim.Heat + dt * .25f); } Sim.Audio.Rotor = M.Clamp(1.15f - Vector3.Distance(Heli, On(Player)) / 210, 0, 1);
    }
    /// Indoors, or among the trees.
    public bool Hidden => Sim.Inside || Sim.Map.SurfaceAt(Player) == Surf.Wood;
    static MeshBuilder Body() { var m = new MeshBuilder(); uint blue = M.Hex(0x1c3f9c), yel = M.Hex(0xf2d21c), dk = M.Hex(0x1a1c22); m.Blob(new(0, 0, -.4f), new(1.15f, 1.2f, 2.3f), 3, blue, Mat.Paint); m.Blob(new(0, .12f, -1.55f), new(.98f, .92f, 1.35f), 3, ~0u, Mat.CarGlass); m.Box(new(0, .05f, .5f), Vector2.UnitX, 1.17f, .16f, 1.3f, yel, Mat.Paint, true); m.Cylinder(new(0, .35f, 1.3f), new(0, .75f, 6.4f), .42f, .16f, 12, blue, Mat.Paint); m.Box(new(0, 1.35f, 6.3f), Vector2.UnitX, .06f, .8f, .42f, yel, Mat.Paint, true); m.Cylinder(new(0, 1, -.3f), new(0, 1.75f, -.3f), .22f, .12f, 10, dk, Mat.Solid); foreach (int k in new[] { -1, 1 }) { m.Cylinder(new(k * 1.05f, -1.55f, -2.1f), new(k * 1.05f, -1.55f, 1.5f), .07f, .07f, 8, dk, Mat.Solid); foreach (float z in new[] { -1.2f, .7f }) m.Cylinder(new(k * .7f, -.8f, z), new(k * 1.05f, -1.55f, z), .05f, .05f, 6, dk, Mat.Solid); Detailed.Type?.World(m, "POLICE", new(k * 1.14f, .5f, .25f), new(0, 0, -k), .42f, ~0u); } m.Blob(new(0, -1.15f, -1.4f), new(.28f, .24f, .28f), 2, ~0u, Mat.Glow); return m; }
    static MeshBuilder Blades() { var m = new MeshBuilder(); for (int i = 0; i < 4; i++) m.Box(default, M.Fwd(i * M.Pi / 4), 5.2f, .03f, .16f, M.Hex(0x2a2c33), Mat.Solid, true); return m; }
    static MeshBuilder Strip() { var m = new MeshBuilder(); m.Box(new(0, .03f, 0), Vector2.UnitX, 1, .03f, .28f, M.Hex(0x222228), Mat.Solid, true); for (int i = 0; i < 24; i++) m.Cylinder(new(-.98f + i * .085f, .05f, i % 2 * .2f - .1f), new(-.98f + i * .085f, .17f, i % 2 * .2f - .1f), .012f, .002f, 5, M.Hex(0xc9ced6), Mat.Solid); return m; }
    static MeshBuilder Cone() { var m = new MeshBuilder(); m.Box(new(0, .02f, 0), Vector2.UnitX, .2f, .02f, .2f, M.Hex(0x1f1f24), Mat.Solid, true); m.Cylinder(new(0, .04f, 0), new(0, .34f, 0), .14f, .08f, 14, M.Hex(0xff5a1c), Mat.Solid); m.Cylinder(new(0, .34f, 0), new(0, .46f, 0), .08f, .06f, 14, ~0u, Mat.Solid); m.Cylinder(new(0, .46f, 0), new(0, .62f, 0), .06f, .025f, 14, M.Hex(0xff5a1c), Mat.Solid); return m; }
    public override void Draw()
    {
        if (posed && Car is { } pc) Film(Heli - new Vector3(pc.F.X * 13 - pc.R.X * 5, 1, pc.F.Y * 13 - pc.R.Y * 5), Heli - new Vector3(0, 3, 0), 1.0f); float t = Clock; foreach (var b in Blocks) { var r = M.RightOf(b.Dir); if (b.Spikes) Shape("spikes", Strip, Matrix4x4.CreateScale(b.Half, 1, 1) * Matrix4x4.CreateRotationY(-M.Yaw(b.Dir)) * Matrix4x4.CreateTranslation(On(b.At))); for (int i = -2; i <= 2; i++) Shape("cone", Cone, b.At - b.Dir * 7 + r * i * b.Half * .45f); foreach (var v in b.Cars) { var p = new Vector3(v.Pos.X, v.Y + 1.7f, v.Pos.Y); bool on = t * 3 % 1 < .5f; Shine(p, on ? new(.2f, .4f, 4) : new(3, .1f, .1f), 13); } }
        if (!Flying) return; float yaw = M.Yaw(M.Norm(new Vector2(hv.X, hv.Z) + M.Fwd(0) * .01f)), nose = -M.Clamp(new Vector2(hv.X, hv.Z).Length() * .007f, 0, .25f); var at = Matrix4x4.CreateRotationX(nose) * Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(Heli); Shape("heli", Body, at); Shape("blades", Blades, Matrix4x4.CreateRotationY(spin) * Matrix4x4.CreateTranslation(0, 1.75f, -.3f) * at); Shape("blades", Blades, Matrix4x4.CreateScale(.16f) * Matrix4x4.CreateRotationY(spin * 1.7f) * Matrix4x4.CreateRotationZ(M.Pi / 2) * Matrix4x4.CreateTranslation(.2f, 1.1f, 6.3f) * at);
        var spot = On(beam, .1f); Shine(spot + new Vector3(0, 7, 0), new Vector3(1, .97f, .85f) * (4 + 14 * Sim.Sky.Night), 24, -Vector3.UnitY, .66f); Shape("beam", () => { var m = new MeshBuilder(); Detailed.Ring(m, default, Vector3.UnitX, Vector3.UnitZ, 1, .009f, M.Hex(0xfff2a8), Mat.Glow, 60, 5); return m; }, Matrix4x4.CreateScale(5.5f, 1, 5.5f) * Matrix4x4.CreateTranslation(spot));
    }
    public override void Hud(Ui ui) { if (Flying && Sim.Wanted && Sim.Level >= 3 && Fuel > 0) Text(Hidden ? "The helicopter's lost you. Stay put" : Lock > 0 ? "In the light! Get indoors or into the trees" : "Helicopter overhead", ScreenWidth / 2, 70, 28, Lock > 0 ? M.Hex(0xffd21f) : 0xffffffff); if (flat > 0) Text("Flat tyres", ScreenWidth - 130, 640, 26, M.Hex(0xff6a4a)); }
    protected override void Cleanup() { for (int i = Blocks.Count - 1; i >= 0; i--) Drop(i); Flying = false; Sim.Audio.Rotor = 0; base.Cleanup(); }
    public override void Demo(string how)
    {
        Sim.Wanted = true; Sim.Heat = 1; Sim.Level = 3; var (at, d) = Sim.Road_(Sim.Start); var v = new Vehicle(Models.Spec(CarKind.Hatch), at - M.RightOf(d) * 1.4f, M.Yaw(d), new(.9f, .2f, .15f)); Sim.Enter(v); v.Vel = d * 14; for (int i = 0; i < 40 && Blocks.Count == 0; i++) if (Lay(v) && how == "spikes" && !Blocks[0].Spikes) Drop(0); if (how != "heli" && Blocks.Count > 0) { var b = Blocks[0]; v.Pos = b.At - b.Dir * 15; v.Yaw = Sim.LookYaw = M.Yaw(b.Dir); v.Vel = default; v.Snap(Sim.Map); } posed = how == "heli"; Fly(.01f, true); Heli = On(v.Pos + v.F * 32 + v.R * 12, 24); beam = v.Pos + v.F * 9;
    }
}

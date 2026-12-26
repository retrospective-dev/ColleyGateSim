using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Helicopters to hire, buy and fly: over the roofs, through rings in the sky, and dropping parcels on people.
public sealed class Choppers : Feature
{
    public override string Name => "Helicopters";
    public sealed record Craft(string Name, string Good, int Price, float Speed, float Climb, float Turn, float Size, Vector3 Paint);
    public static readonly Craft[] All = [new("Bumblebee", "Nippy, and very yellow", 2500, 26, 8, 2.6f, 1, new(.99f, .72f, .08f)), new("Town Cryer", "Quicker, and smoother with it", 9000, 38, 10, 2.1f, 1.18f, new(.86f, .16f, .14f)), new("Big Bertha", "Lifts anything. Parcels pay double", 20000, 33, 12, 1.5f, 1.5f, new(.14f, .48f, .56f))];
    static readonly (string name, Vector2 near)[] Spots = [("Windmill Hill", new(40, -8)), ("Colley Lane", new(-184, -192)), ("Corngreaves", new(456, -688)), ("Timbertree", new(824, -536)), ("Carpenter Glade", new(392, 160))];
    public static readonly string[] Courses = ["Rooftop Run", "Church and Back", "The Big Loop", "Needle and Thread", "Sky Marathon"]; public const int Hire = 40;
    public readonly List<(string name, Vector2 at)> Pads = new(); public bool Flying; public int Kind, Pad = -1, Course = -1, Gate, Medal = -1; public Vector3 At, V; public float Yaw, Hull, Clock_, Shown; float tiltX, tiltZ, spin, hud, wash; Vector3 good; public readonly List<Vector3> Rings = new(); int near = -1;
    public Vector2? Drop; Vector2 dropV; float dropT, fall; Vector3 parcel; bool falling; public int Parcels, Streak; bool hired; float grace;
    public bool Owns(int k) => Load("Own" + k) > 0; public float Best(int c) => Load("Course" + c); public int MedalOf(int c) => Best(c) is var b and > 0 ? Judge(c, b) : 0; public int Dropped => (int)Load("Drops");
    public Craft Now_ => All[Kind];
    public override void Start()
    {
        foreach (var (n, p) in Spots) { Vector2? best = null; float bd = 1e9f; for (float x = -60; x <= 60; x += 3) for (float z = -60; z <= 60; z += 3) { var q = p + new Vector2(x, z); float d = q.Length() is var _ ? Vector2.DistanceSquared(q, p) : 0; if (d < bd && Sim.Map.SurfaceAt(q) != Surf.Road && Sim.World.ShellAt(q) == null && Sim.Map.Push(q, 6.5f) == Vector2.Zero && Sim.Map.Gradient(q).Length() < .12f && !Sim.NearSchool(q, 90)) { bd = d; best = q; } } if (best is { } b) Pads.Add((n, b)); }
    }
    protected override void Cleanup() { if (Flying) Down(); base.Cleanup(); }
    /// How high the ground or a roof is under a spot.
    float Under(Vector2 p) { foreach (var q in Pads) if (Vector2.DistanceSquared(q.at, p) < 30) return Deck(q.at); return Sim.World.ShellAt(p) is { } s ? s.Eave + 2.6f : MathF.Max(Sim.Map.Ground(p), Sim.Map.Terrain(p.X, p.Y)); }
    /// The pads are built up level, clear of the highest bit of ground they stand on.
    float Deck(Vector2 p) { if (!decks.TryGetValue(p, out float y)) { y = -1e9f; for (int i = 0; i < 72; i++) { var q = p + M.Fwd(i * M.Tau / 24) * (2.4f + i / 24 * 2.4f); y = MathF.Max(y, MathF.Max(Sim.Map.Ground(q), Sim.Map.Terrain(q.X, q.Y))); } decks[p] = y += .16f; } return y; } readonly Dictionary<Vector2, float> decks = new(); Vector2 P2 => new(At.X, At.Z);
    public bool Landed => Flying && At.Y - Under(P2) < .12f && V.Length() < 1.2f;
    public override bool Use()
    {
        if (List != null) return true; if (Flying) { if (Drop != null && !falling && Course < 0 && At.Y - Under(P2) > 5) { Release(); return true; } if (Landed && Sim.World.ShellAt(P2) == null) Down(); else Say(Landed ? "Not on a roof. Find some ground" : "Land first"); return true; }
        if (near < 0 || !Air || Car != null) return false; int pad = near; Show(new($"{Pads[pad].name} helipad", () =>
        {
            var l = new List<Pick>(); for (int i = 0; i < All.Length; i++) { int k = i; var c = All[i]; l.Add(new($"Fly the {c.Name}", Owns(k) ? "yours" : k == 0 || Owns(k) ? $"£{Hire}" : "not yours", Owns(k) || k == 0 && Sim.Cash >= Hire, () => { if (!Owns(k)) Sim.Cash -= Hire; hired = !Owns(k); Shut(); Up(k, pad); }, null, c.Good)); if (!Owns(k)) l.Add(new($"Buy the {c.Name}", $"£{c.Price:n0}", Sim.Cash >= c.Price, () => Buy(k), null, c.Good)); }
            return l;
        }) { Sub = "Mind the blades" }); return true;
    }
    public void Buy(int k) { if (Owns(k) || Sim.Cash < All[k].Price) return; Sim.Cash -= All[k].Price; Save("Own" + k, 1); Sim.Audio.Coin(); Sim.Dirty = true; Say($"The {All[k].Name} is yours"); }
    public void Up(int k, int pad)
    {
        Kind = k; Pad = pad; Flying = true; Sim.Flying = true; Hull = 100; V = default; Yaw = Sim.LookYaw; At = On(Pads[pad].at); At.Y = Under(Pads[pad].at); good = At; Sim.Doing = Name; Sim.Seated = true; Drop = null; falling = false; Course = -1; Medal = -1; hud = 12; grace = .4f; Next();
    }
    /// Out you get.
    public void Down() { Flying = false; Sim.Flying = false; Sim.Seated = false; if (Sim.Doing == Name) Sim.Doing = null; Sim.Audio.Rotor = 0; Course = -1; Drop = null; falling = false; var p = P2 + M.Right(Yaw) * 2.6f; p += Sim.Map.Push(p, .4f); Sim.MoveTo(p); Sim.LookYaw = Sim.Yaw = Yaw; Sim.Vel = default; }
    /// Work that isn't on a clock with a car in it can be done from the air.
    bool Air => Free || Sim.Playing && Sim.Doing == null && !Sim.Wanted && !Sim.Frozen && Sim.Race == null && Sim.Job is { Side: true, Cab: false };
    void Next() { Drop = null; if (Sim.Job != null) return; for (int i = 0; i < 40 && Drop == null; i++) { var q = P2 + M.Fwd(Random(0, M.Tau)) * Random(170, 620); if (MathF.Abs(q.X) < Sim.Map.HX - 60 && MathF.Abs(q.Y) < Sim.Map.HZ - 60 && Sim.World.ShellAt(q) == null && Sim.Map.Push(q, 5) == Vector2.Zero && !Sim.NearSchool(q, 110)) Drop = q; } dropT = 0; }
    void Release() { falling = true; parcel = At - new Vector3(0, 1.2f, 0); dropV = new(V.X, V.Z); fall = MathF.Min(0, V.Y); }
    void Landed_()
    {
        falling = false; float miss = Vector2.Distance(new(parcel.X, parcel.Z), Drop!.Value); Sim.Audio.Thud(.3f); if (miss > 14) { Streak = 0; Say($"Missed by {miss:0} metres. That's on somebody's roof"); return; } Streak++; Parcels++; Save("Drops", Dropped + 1); Sim.Tally("Parcels", 1); int pay = (int)((miss < 3 ? 70 : miss < 7 ? 45 : 25) * (1 + MathF.Min(Streak - 1, 10) * .12f) * (Kind == 2 ? 2 : 1)); Prize(pay, miss < 3 ? "Bullseye" : miss < 7 ? "Right in the garden" : "Close enough"); Next();
    }
    /// Lays the rings of a course out over the town.
    public void Begin(int c)
    {
        Course = c; Gate = 0; Clock_ = 0; Medal = -1; Rings.Clear(); var r = new Random(c * 97 + 11); var home = Pads[c % Pads.Count].at; int n = 9 + c * 3; float a = (float)r.NextDouble() * M.Tau; var p = home; float up = 16;
        for (int i = 0; i < n; i++) { for (int t = 0; t < 30; t++) { float na = a + ((float)r.NextDouble() - .5f) * (c == 3 ? 2.2f : 1.4f); var q = p + M.Fwd(na) * (c == 3 ? 55 : 95 + 12 * c); if (MathF.Abs(q.X) > Sim.Map.HX - 90 || MathF.Abs(q.Y) > Sim.Map.HZ - 90) { a += 1.1f; continue; } p = q; a = na; break; } up = M.Clamp(up + ((float)r.NextDouble() - .5f) * 16, 13, 38); Rings.Add(new(p.X, Under(p) + up, p.Y)); }
        Say($"{Courses[c]}: through the rings");
    }
    public float Gold(int c) { float len = 0; for (int i = 1; i < Rings.Count; i++) len += Vector3.Distance(Rings[i], Rings[i - 1]); return 0; }
    static readonly float[] golds = [46, 66, 88, 74, 128]; public static int Judge(int c, float t) => t <= golds[c] ? 3 : t <= golds[c] * 1.3f ? 2 : t <= golds[c] * 1.8f ? 1 : 0;
    void Finish()
    {
        int was = MedalOf(Course); float b = Best(Course); Medal = Judge(Course, Clock_); if (b <= 0 || Clock_ < b) Save("Course" + Course, Clock_); int pay = 0; for (int m = was + 1; m <= Medal; m++) pay += 120 * m + 40 * Course; if (pay == 0) pay = 30; Prize(pay, Medal switch { 3 => "Gold", 2 => "Silver", 1 => "Bronze", _ => "Round in one piece" }); if (Medal == 3 && was < 3) Sim.Tally("Sky golds", 1); Course = -1; Shown = 5;
    }
    public override void Update(float dt)
    {
        spin += dt * (Flying ? 34 : 0); near = -1; if (Shown > 0) Shown -= dt; if (Browse(dt)) return; if (!Sim.Playing) { if (Flying) Down(); return; }
        if (!Flying)
        {
            for (int i = 0; i < Pads.Count; i++) { if (!Close(Pads[i].at, 7)) continue; if (Car == null) { var d = Player - Pads[i].at; if (d.Length() < 1.7f) Sim.Pos = Pads[i].at + M.Norm(d + new Vector2(.01f, 0)) * 1.7f; if (Air) { near = i; Offer("Look at the helicopters"); } } else if (Free) Offer("Get out to fly"); } return;
        }
        if (Now.Use && grace <= 0) { Use(); if (!Flying) return; } Fly(dt);
    }
    void Fly(float dt)
    {
        var c = Now; var k = Now_; grace -= dt; hud -= dt; Sim.Doing = Name; Sim.Seated = true; bool pad = Prompt.Pad; float lift = (c.Hand || c.Fire ? 1 : 0) - (c.Run && !pad || c.Aim ? 1 : 0), side = c.Move.X, fwd = c.Move.Y; if (grace > 0) lift = 0;
        Yaw = M.Wrap(Yaw + c.Look.X + side * k.Turn * .55f * dt); Sim.LookPitch = M.Clamp(Sim.LookPitch + c.Look.Y, -1.1f, .5f); Sim.LookYaw = Sim.Yaw = Yaw; float floor = Under(P2), high = At.Y - floor; bool ground = high < .1f && lift <= 0; if (c.Cycle != 0 && Course < 0 && high > 2) Begin(((Course < 0 ? MedalSlot : Course) + (c.Cycle > 0 ? 0 : Courses.Length - 1)) % Courses.Length); if (c.Back) { Course = -1; }
        var f = M.Fwd(Yaw); var r = M.Right(Yaw); var want = ground ? Vector2.Zero : f * fwd * k.Speed * (fwd < 0 ? .5f : 1) + r * side * k.Speed * .34f; var h = new Vector2(V.X, V.Z); h += (want - h) * M.Damp(ground ? 8 : 1.25f, dt); float ceiling = Sim.Map.Terrain(At.X, At.Z) + 170; float vy = lift * k.Climb * (lift < 0 && high < 6 ? .5f : 1); if (At.Y > ceiling && vy > 0) vy = 0; V.Y += (vy - V.Y) * M.Damp(2.6f, dt); V.X = h.X; V.Z = h.Y; if (At.Y >= Under(P2) - .05f) good = At; At += V * dt;
        var at = P2; var push = Over(at) ? Vector2.Zero : Sim.Map.Push(at, 1.5f * k.Size, MathF.Max(0, At.Y - Sim.Map.Ground(at))); if (push != Vector2.Zero) { at += push; At.X = at.X; At.Z = at.Y; var n = M.Norm(push); float into = -Vector2.Dot(h, n); if (into > 0) { h += n * into * 1.35f; V.X = h.X; V.Z = h.Y; Hurt(into); } }
        float fl = Under(P2); if (At.Y < fl) { if (fl - At.Y > 2.2f) { /* a wall, not a roof: back to the last clear air */ Hurt(new Vector2(V.X, V.Z).Length()); At = new(good.X, MathF.Max(At.Y, good.Y), good.Z); V.X *= -.4f; V.Z *= -.4f; } else { if (V.Y < -4.5f) Hurt(-V.Y * 1.6f); At.Y = fl; V.Y = MathF.Max(0, V.Y); } }
        float lim = 40; if (MathF.Abs(At.X) > Sim.Map.HX - lim || MathF.Abs(At.Z) > Sim.Map.HZ - lim) { At.X = M.Clamp(At.X, lim - Sim.Map.HX, Sim.Map.HX - lim); At.Z = M.Clamp(At.Z, lim - Sim.Map.HZ, Sim.Map.HZ - lim); V.X *= .5f; V.Z *= .5f; }
        tiltX += (-Vector2.Dot(h, f) / k.Speed * .34f - tiltX) * M.Damp(4, dt); tiltZ += (-(Vector2.Dot(h, r) / k.Speed * .8f + c.Look.X * 3) * .5f - tiltZ) * M.Damp(4, dt); Sim.Pos = P2; Sim.Y = At.Y; Sim.Vel = default; Sim.Grounded = true; Sim.Audio.Rotor = .55f; Sim.Tally("Flown", h.Length() * dt); wash = high < 9 ? 1 - high / 9 : 0;
        if (Hull <= 0) { Say("That's the end of that. The owner is not happy"); int fee = Math.Min(Math.Max(0, Sim.Cash), hired ? 80 : 150); if (fee > 0) Sim.Cash -= fee; At = On(Pads[Pad].at); Down(); return; }
        if (falling) { fall -= 14 * dt; dropV *= MathF.Exp(-.5f * dt); parcel += new Vector3(dropV.X, MathF.Max(fall, -11), dropV.Y) * dt; if (parcel.Y <= Under(new(parcel.X, parcel.Z))) Landed_(); }
        if (Course >= 0) { if (Gate > 0) Clock_ += dt; if (Vector3.Distance(At + new Vector3(0, 1.2f, 0), Rings[Gate]) < 6.2f) { Sim.Audio.Beep(780 + Gate * 30); if (++Gate >= Rings.Count) Finish(); } }
        else if (Landed && Sim.World.ShellAt(P2) == null) Offer("Get out"); else if (Drop is { } d && !falling && Vector2.Distance(P2 + h * MathF.Sqrt(MathF.Max(0, high) / 9), d) < 14 && high > 5) Offer("Drop the parcel");
    }
    int MedalSlot => Enumerable.Range(0, Courses.Length).FirstOrDefault(i => MedalOf(i) < 3);
    /// Everything round about is lower than this. Buildings' walls go up for ever as far as walking is concerned, so their heights are looked up here.
    bool Over(Vector2 p) { bool any = false; for (int i = 0; i < 24; i++) if (Sim.World.ShellAt(p + M.Fwd(i * M.Tau / 12) * (i < 12 ? .8f : 1.9f) * Now_.Size) is { } s) { any = true; if (At.Y < s.Eave + 1.4f) return false; } return any || At.Y - Sim.Map.Ground(p) > 9; }
    void Hurt(float v) { if (v < 3) return; Hull -= (v - 2) * 2.6f; Sim.Shake = MathF.Max(Sim.Shake, MathF.Min(.5f, v * .02f)); Sim.Audio.Thud(MathF.Min(.6f, v * .03f)); }
    // ------------------------------------------------------------ how they look
    static MeshBuilder Body(int k)
    {
        var m = new MeshBuilder(); uint w = ~0u, gold = M.Hex(0xe0a030), dk = M.Hex(0x33303c), cream = M.Hex(0xf6ead0), wood = M.Hex(0x9a5a30); static Vector3 X(float x, float y, float z) => new(x, y, z);
        m.Blob(X(0, 1.62f, -.15f), X(1.12f, 1.05f, 1.62f), 4, w, Mat.Paint); m.Blob(X(0, 1.70f, -.98f), X(.98f, .88f, .98f), 4, w, Mat.CarGlass); Detailed.Ring(m, X(0, 1.68f, -.86f), Vector3.UnitX, Vector3.UnitY, .99f, .085f, gold, Mat.Solid, 32, 8); m.Blob(X(0, 1.02f, -.2f), X(.98f, .5f, 1.5f), 3, cream, Mat.Solid);
        m.Cylinder(X(0, 1.86f, 1.0f), X(0, 2.05f, 4.6f), .46f, .17f, 16, w, Mat.Paint); m.Cylinder(X(0, 1.90f, 1.9f), X(0, 1.93f, 2.25f), .42f, .39f, 16, gold, Mat.Solid); m.Cylinder(X(0, 2.0f, 3.9f), X(0, 2.02f, 4.15f), .24f, .22f, 14, cream, Mat.Solid); m.Blob(X(0, 2.45f, 4.75f), X(.10f, .82f, .44f), 3, w, Mat.Paint); m.Blob(X(0, 2.06f, 4.2f), X(.92f, .07f, .30f), 3, cream, Mat.Solid); m.Cylinder(X(.06f, 2.5f, 4.8f), X(.24f, 2.5f, 4.8f), .10f, .10f, 12, dk, Mat.Solid);
        m.Blob(X(0, 2.66f, .25f), X(.58f, .34f, .95f), 3, w, Mat.Paint); m.Cylinder(X(0, 2.8f, .1f), X(0, 3.28f, .1f), .16f, .11f, 14, dk, Mat.Solid); m.Blob(X(0, 3.34f, .1f), X(.26f, .13f, .26f), 2, gold, Mat.Solid); foreach (int s in new[] { -1, 1 })
        {
            m.Cylinder(X(s * .42f, 2.62f, .95f), X(s * .50f, 2.70f, 1.42f), .15f, .19f, 12, dk, Mat.Solid); m.Blob(X(s * .74f, 1.42f, -1.52f), X(.17f, .17f, .10f), 2, cream, Mat.Glow); Vector3[] skid = [X(s * 1.12f, .36f, -1.75f), X(s * 1.12f, .12f, -1.45f), X(s * 1.12f, .09f, .1f), X(s * 1.12f, .09f, 1.35f)]; for (int i = 1; i < skid.Length; i++) { m.Cylinder(skid[i - 1], skid[i], .095f, .095f, 10, wood, Mat.Solid); m.Blob(skid[i], X(.10f, .10f, .10f), 2, gold, Mat.Solid); } foreach (float z in new[] { -.85f, .65f }) m.Cylinder(X(s * .60f, .85f, z), X(s * 1.12f, .12f, z), .085f, .07f, 10, dk, Mat.Solid);
            if (k == 2) { m.Cylinder(X(s * .9f, 1.25f, -.5f), X(s * 1.0f, 1.25f, 1.1f), .30f, .30f, 14, gold, Mat.Solid); m.Blob(X(s * .9f, 1.25f, -.5f), X(.30f, .30f, .26f), 2, w, Mat.Paint); m.Blob(X(s * 1.0f, 1.25f, 1.1f), X(.30f, .30f, .26f), 2, w, Mat.Paint); }
            if (k == 1) { m.Blob(X(s * .98f, 1.45f, .1f), X(.16f, .10f, 1.35f), 3, gold, Mat.Solid); m.Blob(X(s * .35f, 2.95f, -.55f), X(.13f, .13f, .24f), 2, gold, Mat.Solid); }
            if (k == 0) for (int i = 0; i < 3; i++) m.Cylinder(X(0, 1.90f + i * .055f, 1.45f + i * .75f), X(0, 1.91f + i * .055f, 1.68f + i * .75f), .475f - i * .065f, .455f - i * .065f, 16, dk, Mat.Solid);
        }
        return m;
    }
    static MeshBuilder Blades() { var m = new MeshBuilder(); for (int i = 0; i < 4; i++) { var a = M.Fwd(i * M.Pi / 2); for (int j = 0; j < 6; j++) m.Box(new(a.X * (.5f + j * .55f), .012f * j * j * .3f, a.Y * (.5f + j * .55f)), a, .30f, .03f, .13f + (j > 3 ? .05f : 0), j == 5 ? M.Hex(0xf2c024) : M.Hex(0x3a3740), Mat.Solid, true); } return m; }
    static MeshBuilder Tail() { var m = new MeshBuilder(); for (int i = 0; i < 3; i++) { float a = i * M.Tau / 3; m.Cylinder(default, new(0, MathF.Cos(a) * .62f, MathF.Sin(a) * .62f), .06f, .09f, 8, M.Hex(0xf2c024), Mat.Solid); } return m; }
    static MeshBuilder PadShape() { var m = new MeshBuilder(); uint a = M.Hex(0x8f8478), y = M.Hex(0xf2c024), w = M.Hex(0xf6ead0); m.Cylinder(new(0, -2.6f, 0), new(0, .10f, 0), 5.9f, 5.4f, 28, a, Mat.Solid); Detailed.Ring(m, new(0, .12f, 0), Vector3.UnitX, Vector3.UnitZ, 4.7f, .10f, y, Mat.Solid, 40, 6); foreach (int s in new[] { -1, 1 }) m.Box(new Vector3(s * 1.1f, .115f, 0), Vector2.UnitX, .22f, .02f, 1.7f, w, Mat.Solid); m.Box(new(0, .115f, 0), Vector2.UnitX, 1.1f, .02f, .22f, w, Mat.Solid); for (int i = 0; i < 8; i++) { var p = M.Fwd(i * M.Pi / 4) * 5.2f; m.Cylinder(new(p.X, .1f, p.Y), new(p.X, .24f, p.Y), .13f, .10f, 10, M.Hex(0x57505a), Mat.Solid); m.Blob(new(p.X, .27f, p.Y), new(.11f, .09f, .11f), 2, i % 2 == 0 ? y : M.Hex(0xff5038), Mat.Glow); } return m; }
    static MeshBuilder Crate() { var m = new MeshBuilder(); m.Box(default, Vector2.UnitX, .45f, .36f, .45f, M.Hex(0xc58a4a), Mat.Solid, true); m.Box(default, Vector2.UnitX, .47f, .37f, .08f, M.Hex(0xe33a30), Mat.Solid, true); m.Box(default, Vector2.UnitX, .08f, .37f, .47f, M.Hex(0xe33a30), Mat.Solid, true); return m; }
    void Machine(int k, Vector3 at, float yaw, float tx, float tz, float turn, Vector3 col)
    {
        var c = All[k]; var b = Matrix4x4.CreateScale(c.Size) * Matrix4x4.CreateRotationX(tx) * Matrix4x4.CreateRotationZ(tz) * Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(at); Shape("heli" + k, () => Body(k), b, col); Shape("heli blades", Blades, Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(0, 3.32f, .1f) * b); Shape("heli tail", Tail, Matrix4x4.CreateRotationX(turn * 1.7f) * Matrix4x4.CreateTranslation(.26f, 2.5f, 4.8f) * b);
    }
    int Best_ => Owns(2) ? 2 : Owns(1) ? 1 : 0;
    public override void Draw()
    {
        if (!Sim.Playing) return; for (int i = 0; i < Pads.Count; i++) { var p = Pads[i].at; if (!Close(p, 420)) continue; float up = Deck(p) - Sim.Map.Terrain(p.X, p.Y); Shape("helipad", PadShape, p, 0, up - .06f); if (!(Flying && Pad == i) && Close(p, 260)) Machine((Best_ + i) % (Best_ + 1), On(p, up), i * 1.3f, 0, 0, i, All[(Best_ + i) % (Best_ + 1)].Paint); if (Close(p, 60) && !Flying) Label(On(p, 5 + up), Pads[i].name + " helipad", 26); }
        if (!Flying) return; Machine(Kind, At + new Vector3(0, .05f, 0), Yaw, tiltX, tiltZ, spin, Now_.Paint); if (falling) Shape("air parcel", Crate, Matrix4x4.CreateRotationY(parcel.Y * .4f) * Matrix4x4.CreateTranslation(parcel)); else if (Drop != null && Course < 0 && At.Y - Under(P2) > 1) Shape("air parcel", Crate, Matrix4x4.CreateRotationY(-Yaw) * Matrix4x4.CreateTranslation(At + new Vector3(-V.X * .02f, -.55f, -V.Z * .02f)));
        if (Course >= 0) { for (int i = Gate; i < Math.Min(Rings.Count, Gate + 4); i++) { var a = Rings[i]; var from = i > 0 ? Rings[i - 1] : At; Hoop(a, i == Gate ? 6.2f : 5.4f, i == Gate ? new(1, .75f, .1f) : new(.2f, .75f, 1), true, M.Yaw(new(a.X - from.X, a.Z - from.Z))); } }
        else if (Drop is { } d && Close(d, 700)) { float s = 1 + .06f * MathF.Sin(Clock * 4); var col = new Vector3(1, .25f, .45f); Hoop(On(d, .15f), 7 * s, col); Hoop(On(d, .15f), 3 * s, new(1, .8f, .2f)); Post(On(d), 60, .35f, col); }
        if (wash > .05f && Under(P2) < At.Y + 1) for (int i = 0; i < 10; i++) { float a = i * M.Tau / 10 + spin * .1f, t = (Clock * 1.3f + i * .37f) % 1; var q = P2 + M.Fwd(a) * (2 + t * 6); Shape("dust puff", () => { var m = new MeshBuilder(); m.Blob(default, new(.5f, .32f, .5f), 2, M.Hex(0xd8c8a4), Mat.Solid); return m; }, q, a, .15f + t * .5f, null, (1 - t) * wash * .9f + .01f); }
        var back = new Vector3(M.Fwd(Yaw).X, 0, M.Fwd(Yaw).Y); float pit = M.Clamp(Sim.LookPitch - .20f, -1.2f, .3f), dist = 11 * Now_.Size + new Vector2(V.X, V.Z).Length() * .10f; var mid = At + new Vector3(0, 2.4f, 0); var eye = mid - back * MathF.Cos(pit) * dist - new Vector3(0, MathF.Sin(pit) * dist, 0); var e2 = new Vector2(eye.X, eye.Z); float low = Sim.Map.Terrain(e2.X, e2.Y) + .8f; if (Sim.World.ShellAt(e2) is { } sh) low = MathF.Max(low, sh.Eave + 3.4f); eye.Y = MathF.Max(eye.Y, low); Film(eye, mid + back * 5, 1.08f + new Vector2(V.X, V.Z).Length() * .005f);
    }
    public override void Hud(Ui ui)
    {
        DrawList(ui); if (!Flying) return; float W = ScreenWidth, x = W - 250; uint ink = M.Hex(0x2b1a1c), dim = M.Hex(0x6d5648); ui.Brush(x, 610, 226, 150, M.Hex(0xfbf6e6, .97f)); ui.BrushText($"{new Vector2(V.X, V.Z).Length() * 2.237f:0} mph", x + 24, 622, 34, ink); ui.Text($"{MathF.Max(0, At.Y - Under(P2)):0} m up", x + 24, 668, 18, dim); ui.Rect(x + 24, 700, 178, 12, M.Hex(0xcdbf9f), 6); ui.Rect(x + 24, 700, 178 * M.Clamp(Hull / 100, 0, 1), 12, M.Hex(Hull < 35 ? 0xe5401c : 0x3fb060), 6); ui.Text("Bodywork", x + 24, 718, 14, dim);
        string t = Course >= 0 ? $"{Courses[Course]}   ring {Gate + 1} of {Rings.Count}   {Clock_:0.0} s   gold {golds[Course]:0}" : Drop is { } d ? $"Drop the parcel on the target   {Vector2.Distance(P2, d):0} m" + (Streak > 1 ? $"   {Streak} in a row" : "") : ""; if (t != "") { float w = ui.BrushWidth(t, 26) + 50; ui.Brush(W / 2 - w / 2, 96, w, 46, M.Hex(0xfbf6e6, .95f)); ui.BrushText(t, W / 2, 101, 26, ink, .5f); }
        if (hud > 0) { string h = Prompt.Or("W A S D  fly      Mouse  turn      Space  up      Shift  down      Q  sky rings", "Left stick  fly      Right stick  turn      RT  up      LT  down      RB  sky rings"); float w = ui.Width(h, 18) + 50; ui.Rect(W / 2 - w / 2, 160, w, 36, M.Hex(0x15101a, .75f), 8); ui.Text(h, W / 2, 168, 18, M.Hex(0xfaf4e4), .5f); }
    }
    public override IEnumerable<(Vector2, int, string)> Marks { get { foreach (var p in Pads) yield return (p.at, 0x30b8e8, p.name + " helipad"); if (Flying && Course < 0 && Drop is { } d) yield return (d, 0xff4070, "Parcel drop"); } }
    public override void Demo(string how) { Up(how == "" ? 0 : how[0] - '0', 0); At.Y += 24; Yaw = 1.4f; V = new(12, 0, -4); tiltX = -.2f; if (how.Length > 1) Begin(0); }
    /// For the checks: puts the machine somewhere.
    public void Put(Vector3 at, Vector3 v = default) { good = At = at; V = v; }
}
public sealed partial class Sim { /// In the air, so the walking body is put away.
    public bool Flying; }

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Against the clock, or for points sideways. Your best run comes back as a ghost.
public sealed record Trial(string Name, bool Drift, float Gold, Vector2[] Via) { public float Silver => Drift ? Gold * .6f : Gold * 1.15f; public float Bronze => Drift ? Gold * .3f : Gold * 1.4f; public int Purse(int medal) => medal switch { 3 => 200, 2 => 100, 1 => 50, _ => 0 }; }
public sealed partial class Sim { public Dictionary<string, float[]> Ghosts = new(); }
public sealed class Trials : Feature
{
    public override string Name => "Time trials and drift events";
    /// Gold for a time trial is an average speed in metres a second; for a drift event it is points per metre.
    static readonly Trial[] Plans = [
        new("Hill Climb", false, 24.5f, [new(-600, 74), new(-19, -6), new(354, 241)]), new("Colman Hill Dash", false, 24.5f, [new(354, 241), new(687, 192), new(901, 249)]), new("Lane Hopper", false, 23, [new(185, 198), new(168, -249), new(520, -384)]), new("Two Gates Run", false, 24.5f, [new(226, 731), new(151, 749), new(618, 534)]),
        new("Slide Rule", true, 3.2f, [new(-176, -137), new(-203, -346), new(-847, -248)]), new("Sideways Sunday", true, 3.2f, [new(406, 236), new(706, 181), new(695, -10)]), new("Rubber Match", true, 3.2f, [new(388, -383), new(168, -249), new(-19, -6)])];
    static readonly string[] Locals = ["Daz", "Shaz", "Kev", "Tink", "Gaz", "Jules"];
    public sealed class Course { public Trial T = null!; public Path P = null!; public Vector2 At, Dir; public float End => P.Len - 6; }
    public override IEnumerable<(Vector2, int, string)> Marks { get { if (On_ == null) foreach (var c in All) yield return (c.At, c.T.Drift ? 0x9fe04a : 0x4ad0e0, c.T.Drift ? "Drift" : "Time trial"); } }
    public readonly List<Course> All = new(); public Course? On_; public float T, D, Score; public int Medal = -1; float count, away, shown, best; float bank, was; readonly List<float> run = new(); Course? near; Vehicle? ghost;
    public override void Start()
    {
        All.Clear(); foreach (var q in Plans) if (Sim.Lay(new(q.Name, "", 0, 0, q.Via)) is { } l) { float s0 = 18; var at = l.path.Pos(s0, out var d); foreach (var r in Sim.Starts) if (Vector2.Distance(r.at, at) < 22) at = l.path.Pos(s0 += 34, out d); All.Add(new() { T = q with { Gold = q.Drift ? MathF.Round(q.Gold * l.path.Len / 100) * 100 : l.path.Len / q.Gold }, P = l.path, At = at, Dir = d }); }
    }
    public float Best(Trial t) => Load(t.Name, 0); public int MedalOf(Trial t) => Best(t) is var b and > 0 ? Judge(t, b) : 0;
    public static int Judge(Trial t, float v) => t.Drift ? v >= t.Gold ? 3 : v >= t.Silver ? 2 : v >= t.Bronze ? 1 : 0 : v <= t.Gold ? 3 : v <= t.Silver ? 2 : v <= t.Bronze ? 1 : 0;
    public List<(string who, float v)> Board(Trial t) { var l = Locals.Select((n, i) => (n, t.Drift ? MathF.Round(t.Gold * (1.12f - i * .17f) / 10) * 10 : t.Gold * (.97f + i * .085f))).ToList(); if (Best(t) is var b and > 0) l.Add(("You", b)); return t.Drift ? [.. l.OrderByDescending(q => q.Item2)] : [.. l.OrderBy(q => q.Item2)]; }
    public override bool Use() { if (On_ != null) return false; if (near == null || !Free) return false; Begin(near); return true; }
    public void Begin(Course c)
    {
        if (Car is not { } v) return; On_ = c; Sim.Doing = Name; T = 0; Score = bank = was = 0; Medal = -1; away = shown = 0; run.Clear(); count = 3; best = Best(c.T); v.Pos = c.At - M.RightOf(c.Dir) * 1.5f; v.Yaw = M.Yaw(c.Dir); v.Vel = default; v.W = 0; v.Drift = 0; v.Snap(Sim.Map); Sim.LookYaw = v.Yaw; Sim.Clear_(c.At); c.P.Pos(0, out _); D = 0; for (float s = 0, bd = 1e9f; s < 80; s++) { float d = Vector2.DistanceSquared(c.P.Pos(s, out _), c.At); if (d < bd) { bd = d; D = s; } } start = D;
        ghost = !c.T.Drift && Sim.Ghosts.TryGetValue(c.T.Name, out var g) && g.Length > 6 ? new Vehicle(Models.Specs[Math.Clamp((int)g[0], 0, Models.Specs.Length - 1)], new(g[1], g[2]), g[3], new(.55f, .85f, 1)) : null;
    }
    float start; void Quit(string why = "") { On_ = null; ghost = null; if (Sim.Doing == Name) Sim.Doing = null; if (why != "") Say(why); }
    public override void Update(float dt)
    {
        near = null; if (On_ is not { } c) { if (Free && Car is { Speed: < 6 } v0) foreach (var q in All) if (Vector2.DistanceSquared(q.At, v0.Pos) < 64) { near = q; Offer($"{q.T.Name}: {(q.T.Drift ? "drift for points" : "beat the clock")}"); } return; }
        if (Medal >= 0) { shown += dt; if (shown > 7) Quit(); return; } if (Sim.Wanted) { Quit("The police have called it off"); return; } if (Car is not { } v || v.Wreck) { Quit("Run abandoned"); return; }
        if (count > 0) { float w = count; count -= dt; v.Vel = default; v.W = 0; if (MathF.Ceiling(w) != MathF.Ceiling(count)) Sim.Audio.Beep(count <= 0 ? 1320 : 660); return; } T += dt;
        float bd = 1e9f, b = D; for (float s = MathF.Max(0, D - 15); s < MathF.Min(c.P.Len, D + 40); s += 1.5f) { float d = Vector2.DistanceSquared(c.P.Pos(s, out _), v.Pos); if (d < bd) { bd = d; b = s; } } if (bd < 500) { D = MathF.Max(D, b); away = 0; } else if ((away += dt) > 8) { Quit("Too far off the road"); return; }
        if (c.T.Drift) { if (v.Drift != 0) was = v.DriftPts; else if (was > 0) { Score += Sim.LastDriftT > 2 || v.ImpactOut < 3 ? was : 0; was = 0; } } else while (run.Count < (int)(T * 8) * 3 && run.Count < 9000) { run.Add(v.Pos.X); run.Add(v.Pos.Y); run.Add(v.Yaw); }
        if (D >= c.End) Finish(c, v);
    }
    void Finish(Course c, Vehicle v)
    {
        Score += was; was = 0; float r = c.T.Drift ? Score : T; int before = MedalOf(c.T); Medal = Judge(c.T, r); bool record = best <= 0 || (c.T.Drift ? r > best : r < best); if (record && r > 0) { Save(c.T.Name, r); if (!c.T.Drift) Sim.Ghosts[c.T.Name] = [(int)v.S.Kind, .. run]; } int pay = 0; for (int m = before + 1; m <= Medal; m++) pay += c.T.Purse(m); if (pay == 0 && Medal > 0) pay = 20; Prize(pay, Medal switch { 3 => "Gold", 2 => "Silver", 1 => "Bronze", _ => "No medal this time" }); if (Medal == 3 && before < 3) Sim.Tally("Trial golds", 1); if (record) Sim.Raises(new Headline($"there's a new number one time in town, set at the {c.T.Name}")); shown = 0;
    }
    static readonly Vector3 clock = new(.1f, .8f, 1), slide = new(1, .3f, .75f);
    public override void Draw()
    {
        if (On_ == null) { if (Free) foreach (var q in All) if (Close(q.At, 120)) { var col = q.T.Drift ? slide : clock; Hoop(On(q.At, .12f), 3.2f, col); if (Close(q.At, 45)) Label(On(q.At, 3), q.T.Name, 26); } return; }
        if (Medal >= 0) return; for (int i = 1; i < 5; i++) { float s = MathF.Ceiling((D + 6) / 30) * 30 + (i - 1) * 30; if (s < On_.End) { var p = On_.P.Pos(s, out var d); foreach (int k in new[] { -1, 1 }) Post(On(p + M.RightOf(d) * k * 3.6f), 1.1f, .06f, On_.T.Drift ? slide : clock); } } var e = On_.P.Pos(On_.End, out var ed); if (Close(e, 200)) Hoop(On(e, 2.2f), 4.2f, new(1, .85f, .2f), true, M.Yaw(ed));
        if (ghost != null && count <= 0 && Sim.Ghosts.TryGetValue(On_.T.Name, out var g)) { float at = T * 8; int k = (int)at; if (k * 3 + 6 < g.Length) { float f = at - k; Vector2 P(int i) => new(g[1 + i * 3], g[2 + i * 3]); float y0 = g[3 + k * 3], y1 = g[6 + k * 3]; ghost.Pos = Vector2.Lerp(P(k), P(k + 1), f); ghost.Yaw = y0 + M.Wrap(y1 - y0) * f; ghost.Snap(Sim.Map); if (!Close(ghost.Pos, 5)) Ghostly(ghost); } }
    }
    public override void Hud(Ui ui)
    {
        if (On_ is not { } c) return; float w = ScreenWidth; if (count > 0) { Text(((int)MathF.Ceiling(count)).ToString(), w / 2, 220, 150); Text(c.T.Name, w / 2, 160, 44); return; } string Show(float v) => c.T.Drift ? $"{v:n0}" : $"{(int)v / 60}:{v % 60:00.00}";
        if (Medal < 0) { Text(Show(c.T.Drift ? Score + was : T), w / 2, 40, 58); int now = Judge(c.T, c.T.Drift ? Score + was : T); string next = c.T.Drift ? now switch { 3 => "That's gold", 2 => $"Gold at {Show(c.T.Gold)}", 1 => $"Silver at {Show(c.T.Silver)}", _ => $"Bronze at {Show(c.T.Bronze)}" } : now switch { 3 => $"Gold until {Show(c.T.Gold)}", 2 => $"Silver until {Show(c.T.Silver)}", 1 => $"Bronze until {Show(c.T.Bronze)}", _ => "Just get there" }; Text($"{next}     {MathF.Max(0, c.End - D):0} m to go", w / 2, 102, 24); return; }
        Text(Medal switch { 3 => "GOLD!", 2 => "SILVER", 1 => "BRONZE", _ => "NO MEDAL" }, w / 2, 110, 84, Medal switch { 3 => M.Hex(0xffc82e), 2 => M.Hex(0xd6dbe4), 1 => M.Hex(0xe08a4a), _ => 0xffffffff }); int i = 0; foreach (var (who, v) in Board(c.T).Take(7)) { float y = 215 + i * 34; uint col = who == "You" ? M.Hex(0xffc82e) : 0xffffffff; Text($"{++i}", w / 2 - 170, y, 28, col, 0); Text(who, w / 2 - 125, y, 28, col, 0); Text(Show(v), w / 2 + 170, y, 28, col, 1); }
    }
    protected override void Cleanup() { Quit(); base.Cleanup(); }
    public override void Demo(string how) { var c = All.First(q => q.T.Drift == (how == "drift")); var v = new Vehicle(Models.Spec(CarKind.Hatch), c.At, 0, new(.9f, .2f, .15f)) { Look = [3, 4, 3, 0, 2] }; Sim.Enter(v); if (how == "board") { Begin(c); count = 0; T = c.T.Silver; D = c.End; Finish(c, v); return; } Begin(c); count = 0; T = 12; if (how == "ghost") { var g = new List<float> { 1 }; for (int i = 0; i < 400; i++) { var p = c.P.Pos(D - 2 + i * 1f, out var d); g.AddRange([p.X + d.Y * 1.5f, p.Y - d.X * 1.5f, M.Yaw(d)]); } Sim.Ghosts[c.T.Name] = [.. g]; ghost = new(Models.Spec(CarKind.Sports), c.At, 0, new(.55f, .85f, 1)); T = 1.5f; } }
}

/// Last car running, on the trading estate.
public sealed class Derby : Feature
{
    public override string Name => "Demolition derby"; public static readonly Vector2 Ring_ = new(248, -696); public const float R = 24; public sealed class Banger { public Vehicle V = null!; public string Who = ""; public Wheelman W = null!; public float Mood, Back, Stuck; public bool Out; public Vehicle? Prey; }
    public override IEnumerable<(Vector2, int, string)> Marks { get { if (!Running) yield return (Ring_, 0xe0503a, "Derby"); } }
    public readonly List<Banger> Field = new(); public bool Running; public float T, Count, Done = -1; public int Place, Level = 1; float still, over; bool here;
    static readonly CarKind[] Mix = [CarKind.Saloon, CarKind.Estate, CarKind.Hatch, CarKind.Muscle, CarKind.Mini, CarKind.Van, CarKind.Pickup, CarKind.Saloon, CarKind.Estate]; static readonly string[] Who = ["Bosher", "Dent", "Big Trace", "Scrapper", "Noddy", "Wreck-It Rita", "Crumple", "Tow Bar Tony", "Smithy"]; static readonly Vector3[] Paint = [new(.95f, .3f, .1f), new(.2f, .7f, .3f), new(.95f, .8f, .1f), new(.2f, .5f, .95f), new(.9f, .3f, .7f), new(.5f, .3f, .8f), new(.1f, .8f, .8f), new(.8f, .1f, .1f), new(.9f, .9f, .85f)];
    public override void Update(float dt)
    {
        here = Free && Car is { Speed: < 6 } && Close(Ring_, 14); if (here) Offer($"Demolition derby, round {Wins + 1}"); if (!Running) return; if (Done >= 0) { Done += dt; if (Done > 6) End(); return; }
        if (Count > 0) { float w = Count; Count -= dt; if (Car is { } c0) { c0.Vel = default; c0.W = 0; } if (MathF.Ceiling(w) != MathF.Ceiling(Count)) Sim.Audio.Beep(Count <= 0 ? 1320 : 660); return; } T += dt;
        foreach (var b in Field) if (!b.Out && (b.V.Wreck || b.V.Hp <= 0)) { b.Out = true; Sim.Wheelmen.Remove(b.W); if (!b.V.Wreck) Sim.Explode(b.V); Pay(15 * Level, b.V.Pos); Say($"{b.Who} is out"); }
        foreach (var b in Field) if (!b.Out) Bounce(b.V); if (Car is { } mine) Bounce(mine); int left = Field.Count(b => !b.Out); Place = left + 1; if (Car is not { } me || me.Hp <= 0 || Sim.OutT > 0) { Finish(left + 1); return; } if (left == 0) { Finish(1); return; }
        if (Vector2.Distance(me.Pos, Ring_) > R + 6) { if ((over += dt) > 5) { Finish(left + 1); return; } } else over = 0; still = me.Speed < 1.5f && MathF.Abs(Now.Move.Y) < .3f ? still + dt : 0; if (still > 12) { Finish(left + 1); return; } foreach (var b in Field) if (!b.Out && T > 60) Sim.Damage(b.V, dt * (T - 60) * .08f);
    }
    public int Wins => (int)Load("Wins"); public override bool Use() { if (!here) return false; Begin(); return true; }
    public void Begin()
    {
        if (Car is not { } me) return; if (me.S.Bike) { Say("Not on that, you won't"); return; } Level = Math.Min(Wins, 6) + 1; Running = Sim.Knocks = true; Sim.Doing = Name; Done = -1; Count = 3; T = still = over = 0; Field.Clear(); int n = Math.Min(4 + Wins, 8); foreach (var v in Sim.ParkedNear(Ring_, R + 4).ToArray()) if (v != me) Sim.RemoveCar(v); Sim.Clear_(Ring_);
        Vector2 Slot(int i) => Ring_ + M.Fwd(i * M.Tau / (n + 1)) * (R - 6); for (int i = 0; i < n; i++) { var p = Slot(i + 1); var b = new Banger { V = new Vehicle(Models.Spec(Mix[i]), p, M.Yaw(M.Norm(Ring_ - p)), Paint[i]) { Boost = .4f, Hp = 62 + Level * 6, Look = [0, 0, 2, 0, 0] }, Who = Who[i] }; b.V.Snap(Sim.Map); b.W = new(b.V, (dt, o) => Think(b, dt)); Field.Add(b); Sim.Wheelmen.Add(b.W); }
        me.Pos = Slot(0); me.Yaw = M.Yaw(M.Norm(Ring_ - me.Pos)); me.Vel = default; me.W = 0; me.Drift = 0; me.Hp = 100; me.Snap(Sim.Map); Sim.LookYaw = me.Yaw;
    }
    /// The tyres give a bit, then throw you back.
    static void Bounce(Vehicle v) { var d = v.Pos - Ring_; float l = d.Length(); if (l < R - .5f || l > R + 12) return; d /= l; float go = Vector2.Dot(v.Vel, d); if (go > 0) v.Vel -= d * go * 1.35f; v.Pos -= d * (l - R + .5f); }
    (float, float) Think(Banger b, float dt)
    { // pick the nearest, charge, back off when wedged, and keep off the edge
        if (Count > 0 || Done >= 0 || b.Out) return (0, 0); var v = b.V; b.Mood -= dt; b.Stuck = v.Speed < 1 ? b.Stuck + dt : 0; if (b.Stuck > .8f) { b.Back = .8f + .5f * (float)System.Random.Shared.NextDouble(); b.Stuck = 0; } if (b.Back > 0) { b.Back -= dt; return (-1, .7f * MathF.Sign(v.Colour.X - .5f)); }
        if (b.Mood <= 0 || b.Prey is { Wreck: true } || b.Prey == null) { b.Mood = Random(2.5f, 5); var pool = Field.Where(q => q != b && !q.Out).Select(q => q.V).ToList(); if (Car is { } c) { pool.Add(c); if (Random(0, 1) < .10f * Level) pool = [c]; } b.Prey = pool.Count == 0 ? null : pool.OrderBy(q => Vector2.Distance(q.Pos, v.Pos) * Random(.5f, 1.5f)).First(); }
        var to = b.Prey is { } p ? p.Pos + p.Vel * .35f : Ring_; if (Vector2.Distance(v.Pos, Ring_) > R - 2) to = Ring_; float turn = M.Wrap(M.Yaw(M.Norm(to - v.Pos)) - v.Yaw); return (MathF.Abs(turn) > 1.8f ? .45f : 1, M.Clamp(turn * 2, -1, 1));
    }
    void Finish(int place)
    {
        Place = place; Done = 0; int pay = place switch { 1 => 200 + 80 * Level, 2 => 80 + 20 * Level, 3 => 40, _ => 0 }; if (place == 1) { Save("Wins", Wins + 1); Sim.Tally("Derby wins", 1); } Prize(pay, place == 1 ? "Last one running!" : $"Out in {Sim.Ordinal(place)} place"); if (Car is { } me && place == 1) me.Hp = MathF.Max(me.Hp, 60);
    }
    void End() { Running = Sim.Knocks = false; if (Sim.Doing == Name) Sim.Doing = null; foreach (var b in Field) { Sim.Wheelmen.Remove(b.W); if (b.V.Wreck) Sim.RemoveCar(b.V); } Field.Clear(); }
    protected override void Cleanup() { End(); base.Cleanup(); }
    static MeshBuilder Tyres() { var m = new MeshBuilder(); for (int i = 0; i < 4; i++) Detailed.Ring(m, new(0, .13f + i * .22f, 0), Vector3.UnitX, Vector3.UnitZ, .30f, .13f, i == 3 ? M.Hex(0xe5401c) : M.Hex(0x24242a), Mat.Solid, 16, 7); return m; }
    public override void Draw()
    {
        if (!Close(Ring_, 170)) return; for (int i = 0; i < 48; i++) { var d = M.Fwd(i * M.Tau / 48); var p = Ring_ + d * (R + 1); if (Clear(p)) Shape("tyres", Tyres, p); } if (Running || !Free) return; Hoop(On(Ring_, .12f), 4, new(1, .35f, .1f)); if (Close(Ring_, 70)) Label(On(Ring_, 3.2f), "Demolition derby", 30);
    }
    public override void Hud(Ui ui)
    {
        if (!Running) return; float w = ScreenWidth; if (Done >= 0) { Text(Place == 1 ? "LAST ONE RUNNING!" : $"OUT IN {Sim.Ordinal(Place).ToUpper()}", w / 2, 150, 80, Place == 1 ? M.Hex(0xffc82e) : 0xffffffff); return; } if (Count > 0) { Text(((int)MathF.Ceiling(Count)).ToString(), w / 2, 220, 150); return; }
        Text($"{Field.Count(b => !b.Out)} still running", w / 2, 40, 44); if (over > 0) Text($"Get back in the ring! {5 - over:0}", w / 2, 100, 40, M.Hex(0xff6a4a)); else if (still > 6) Text($"No hiding! {12 - still:0}", w / 2, 100, 40, M.Hex(0xff6a4a));
    }
    public override void Demo(string how) { Sim.Enter(new Vehicle(Models.Spec(CarKind.Hatch), Ring_, 0, new(.95f, .95f, .9f)) { Look = [3, 4, 3, 0, 0] }); Begin(); Count = 0; }
}

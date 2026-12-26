using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// The add-ons, one at a time: `--selftest --more`, or MORE=Wireless for just one.
public static partial class MoreTest
{
    const float dt = 1 / 60f; static Action<string, bool, string> check = null!; static Sim s = null!;
    static void Wait(float t, Controls c = default) { for (int i = 0; i < t * 60; i++) { var q = c; if (i > 0) { q.Use = q.Radio = q.Cab = q.Swap = q.Jump = false; } s.Update(dt, q, false); } }
    static bool Until(Func<bool> done, float most, Func<Controls>? c = null) { for (int i = 0; i < most * 60 && !done(); i++) s.Update(dt, c?.Invoke() ?? default, false); return done(); }
    static void Tap(Controls c) => s.Update(dt, c, false); static void Use() => Tap(new() { Use = true });
    static Vehicle Ride(CarKind k = CarKind.Sports, Vector2? at = null, float yaw = 0) { Foot(); var v = new Vehicle(Models.Spec(k), at ?? s.Pos, yaw, new(1, 0, 0)); v.Snap(s.Map); s.Enter(v); return v; }
    static void Foot() { if (s.Car is { } c) { s.Pos = c.Pos; s.Unpark(c); s.Car = null; } }
    static void Tidy() { s.EndRace(); s.QuitJob(); s.Failed = null; s.Talking = null; s.Ringing = null; s.Heavies.Clear(); s.Heat = 0; s.Wanted = false; s.Police.Clear(); s.Doing = null; s.Hp = 100; Foot(); s.MoveTo(s.Start); Until(() => !s.Frozen, 12); s.Traffic.Cars.Clear(); }
    public static void Run(Action<string, bool, string> c, Sim sim)
    {
        check = c; s = sim; s.Traffic.Target = 0; var only = Environment.GetEnvironmentVariable("MORE"); foreach (var m in typeof(MoreTest).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Where(m => m.Name.StartsWith("T_") || m.Name == Environment.GetEnvironmentVariable("MORE")).OrderBy(m => m.Name)) if (only == null || (only == m.Name || only.Split(',').Contains(m.Name[2..]))) { Tidy(); m.Invoke(null, null); }
    }
    static float[] Heard(Audio a, float secs) { var o = new List<float>(); var b = new short[2048]; while (o.Count < secs * Audio.Rate) { a.Mix(b); for (int i = 0; i < b.Length; i += 2) o.Add(b[i] / 32768f); } return [.. o]; }
    static float Loud(IEnumerable<float> x) => MathF.Sqrt(x.Average(v => v * v));

    static void T_Chatter()
    {
        var v = Voice.Say("Yow daft lump!", 120, .8f); check("a shout makes a sound", v.Max(MathF.Abs) is > .1f and < 1 && v.All(float.IsFinite) && v.Length > Audio.Rate * .5f, $"{(float)v.Length / Audio.Rate:0.0} s, peak {v.Max(MathF.Abs):0.00}, average {Loud(v):0.000}");
        float Pitch(float hz) { var w = Voice.Say("aaaaaaaa", hz, .1f); int a = w.Length / 3, best = 0; float bs = 0; for (int lag = 120; lag < 700; lag++) { float t = 0; for (int i = 0; i < 4000 && a + i + lag < w.Length; i++) t += w[a + i] * w[a + i + lag]; if (t > bs) { bs = t; best = lag; } } return (float)Audio.Rate / best; } float lo = Pitch(100), hi = Pitch(200); check("deep and high voices differ", hi > lo * 1.6f, $"{lo:0} and {hi:0} Hz");
        var c = s.Add_On<Chatter>(); int n = c.Said; var p = s.People.Extra(s.Pos + new Vector2(2, 0), -Vector2.UnitX); s.People.All.Add(p); Wait(.2f); People.Knock(p, new(3, 3, 0)); Wait(.1f); check("people cry out when hit", c.Said > n, c.Last); s.People.All.Remove(p);
        var a = new Audio(); a.Speak(Voice.Say("Oi! Watch where you're going!", 150, .8f), .8f); var h = Heard(a, 1); check("it reaches the speakers", Loud(h) > .02f && h.Max(MathF.Abs) < .999f, $"{Loud(h):0.000}, peak {h.Max(MathF.Abs):0.00}");
    }
    static void T_Wireless()
    {
        var w = s.Add_On<Wireless>(); foreach (var st in Wireless.Stations) { var l = new List<float>(); foreach (var f in st.Songs) { var g = f(); for (int i = 0; i < Audio.Rate * 16; i++) l.Add(g.Next()); } check($"{st.Name} plays", l.All(float.IsFinite) && Loud(l) is > .03f and < .8f, $"average {Loud(l):0.00}, peak {l.Max(MathF.Abs):0.00}"); }
        Ride(); Wait(1); int was = w.Tuned; var seen = new HashSet<int>(); for (int i = 0; i < 5; i++) { seen.Add(w.Tuned); Tap(new() { Radio = true }); } check("every station and off come round", seen.Count == 5 && w.Tuned == was, $"{seen.Count} positions"); while (w.Tuned < 0) Tap(new() { Radio = true }); Wait(1); check("it plays in a car", s.Audio.Radio > 0 && s.Audio.Airing != null, ""); s.Offend(5); Wait(.5f); check("a chase makes the news", w.Waiting > 0, ""); string b = w.Bulletin(); check("and says where", b.Contains("Police are chasing"), b);
        s.Heat = 0; s.Wanted = false; s.Police.Clear(); w.Bulletin(); s.Raises(new Headline("x")); Until(() => w.Text_ != "", 70); check("the presenter talks between songs", w.Text_ != "", w.Text_); Foot(); Wait(.2f); check("and stops when you get out", s.Audio.Radio == 0, "");
    }
}
public static partial class MoreTest
{
    static void T_Bikes()
    {
        var road = s.Map.Edges.Where(e => e.Drivable && e.Len > 110).OrderBy(e => Vector2.Distance(e.Pts[0], s.Start)).First(); var path = new Path(road.Pts); var at = path.Pos(8, out var d); foreach (var k in new[] { CarKind.Moped, CarKind.Motorbike })
        {
            var v = Ride(k, at - M.RightOf(d) * 1.5f, M.Yaw(d)); foreach (var o in s.ParkedNear(at, 100).ToArray()) s.RemoveCar(o); Until(() => v.Speed > 9, 6, () => new() { Move = new(0, 1) }); check($"the {v.S.Name.ToLower()} goes", v.Speed > 9 && s.Car == v, $"{v.Speed * 2.237f:0} mph"); float lean = 0; for (int i = 0; i < 20; i++) { Tap(new() { Move = new(.5f, .3f) }); lean = MathF.Min(lean, v.LeanR); } check("and leans into a bend", lean < -.12f, $"{-lean * 57.3f:0} degrees"); Foot();
        }
        var b = Ride(CarKind.Motorbike, at - M.RightOf(d) * 1.5f, M.Yaw(d)); b.Boost = 1; b.Vel = d * 8; float up = 0; Until(() => b.Rear > .5f, 3, () => new() { Move = new(0, 1), Boost = true }); up = b.Rear; check("boost lifts the front", up > .5f, $"{up * 57.3f:0} degrees"); Until(() => b.Rear <= .01f, 3, () => new() { Move = new(0, .4f) }); check("letting go puts it down", b.Rear < .02f && s.Car == b, "");
        b.Boost = 1; b.Vel = b.F * 8; Until(() => s.Car == null, 5, () => new() { Move = new(0, 1), Boost = true }); check("holding on too long tips it over", s.Car == null && s.Sprawl > 0, $"{s.Hp:0} health left"); Wait(3); check("and you get up again", s.Sprawl <= 0 && s.Grounded && !s.Frozen, "");
        s.Hp = 100; b = Ride(CarKind.Moped); var wall = s.Places.First(q => s.Map.Push(q.At + q.Out * 6, .5f) == Vector2.Zero); b.Pos = wall.At + wall.Out * 5 + M.RightOf(wall.Out) * 1.2f; b.Yaw = M.Yaw(-wall.Out); b.Snap(s.Map); b.Vel = -wall.Out * 14; Until(() => s.Car == null, 1.5f, () => new() { Move = new(0, 1) }); check("hitting something throws you off", s.Car == null, $"{s.Hp:0} health left");
    }
    static void T_Deliveries()
    {
        var f = s.Add_On<Deliveries>(); check("every takeaway has a door", f.Doors.Count == Deliveries.Shops.Length, $"{f.Doors.Count}"); s.MoveTo(f.Doors[0].at); Wait(.2f); Use(); check("a run starts at the door", s.Job?.Job.Steps.Length >= 2, s.Job?.Now.Text ?? "nothing"); int cash = s.Cash; for (int i = 0; i < 8 && s.Job != null; i++) { s.MoveTo(s.Job.Goal); Wait(.4f); } check("and pays when the last one is dropped", s.Job == null && s.Cash > cash, $"£{s.Cash - cash}");
    }
}
public static partial class MoreTest
{
    static void T_Bodywork()
    {
        var k = CarKind.Hatch; s.Owned.Add(k); s.Broken.Remove(k); s.Cash = 500; for (int i = 0; i < Sim.Styling.Length; i++) { int cash = s.Cash; var r = s.Restyle(k, i); check($"{Sim.Styling[i].name.ToLower()} can be fitted", r == Sim.Ring.Ok && s.StyleOf(k, i) == 1 && s.Cash == cash - Sim.StylePrice, $"{r}"); }
        s.Cash = 0; check("not without the money", s.Restyle(k, 0) == Sim.Ring.Short && s.StyleOf(k, 0) == 1, ""); s.Cash = 500; for (int i = 0; i < 3; i++) s.Restyle(k, 0); check("and goes round to none for free", s.StyleOf(k, 0) == 0, ""); int bad = 0; foreach (var c in Models.Specs) for (int d = 1; d < 5; d++) if (!c.Bike && c.Kind != CarKind.Bus && Detailed.Decal(c, d).I.Count == 0) bad++; check("every car has every decal", bad == 0, $"{bad} missing");
    }
}
public static partial class MoreTest
{
    /// Not a check: lists the biggest open spots, for choosing where things go.
    static void Y_Spaces()
    {
        var map = s.Map; var found = new List<(float r, Vector2 p)>(); for (float x = -map.HX + 40; x < map.HX - 40; x += 8) for (float z = -map.HZ + 40; z < map.HZ - 40; z += 8) { var p = new Vector2(x, z); if (s.World.Shells.Any(b => World.Within(b.P, p))) continue; if (s.NearSchool(p, 90) || Vector2.Distance(p, new(450, -420)) > 700) continue; float r = 0; for (r = 6; r < 44; r += 2) { bool ok = true; for (int i = 0; i < 24 && ok; i++) { var q = p + M.Fwd(i * M.Tau / 24) * r; ok = map.Push(q, 1.5f) == Vector2.Zero && map.SurfaceAt(q) is not (Surf.Water or Surf.Wood or Surf.Road or Surf.Rail) && MathF.Abs(map.Ground(q) - map.Ground(p)) < r * .09f; } if (!ok) break; } if (r >= 14) found.Add((r, p)); }
        var keep = new List<(float r, Vector2 p)>(); foreach (var f in found.OrderByDescending(f => f.r)) if (keep.All(k => Vector2.Distance(k.p, f.p) > 60)) keep.Add(f); foreach (var (r, p) in keep.Take(24)) Console.WriteLine($"{r:0} m at {p.X:0},{p.Y:0} {map.SurfaceAt(p)} near {map.StreetAt(p, out _)}");
    }
}
public static partial class MoreTest
{
    /// Drives a course with the computer at the wheel.
    static float Lap(Trials f, Trials.Course c, float most)
    {
        Foot(); var v = Ride(CarKind.Sports, c.At, M.Yaw(c.Dir)); f.Begin(c); var d = new Driver(v) { Top = 30, Skill = .9f }; d.Follow(c.P); float left = most; while (f.On_ != null && f.Medal < 0 && left > 0) { var (go, turn) = d.Think(1f / 60, null, []); Tap(new() { Move = new(turn, go) }); left -= 1f / 60; if (d.Idle > 4) { var p = c.P.Pos(d.D + 5, out var w); v.Pos = p; v.Yaw = M.Yaw(w); v.Snap(s.Map); } } return f.T;
    }
    static void T_Trials()
    {
        var f = s.Add_On<Trials>(); check("every course is on real roads", f.All.Count == 7 && f.All.All(c => c.P.Len > 250), string.Join(", ", f.All.Select(c => $"{c.T.Name} {c.P.Len:0} m, gold {c.T.Gold:0}"))); var clash = f.All.SelectMany(a => f.All.Where(b => b != a && Vector2.Distance(a.At, b.At) < 16)).ToList(); check("no two start in the same place", clash.Count == 0, string.Join(", ", clash.Select(c => c.T.Name)));
        var c = f.All.Where(c => !c.T.Drift).MinBy(c => c.P.Len)!; int cash = s.Cash; float t = Lap(f, c, 150); check("a run can be finished", f.Medal >= 0, $"{t:0.0} s, gold is {c.T.Gold:0.0} s, medal {f.Medal}"); check("it's kept, with a ghost", f.Best(c.T) == t && s.Ghosts[c.T.Name].Length > 100, ""); check("and it's on the board", f.Board(c.T).Any(q => q.who == "You"), ""); check("a medal pays", f.Medal == 0 || s.Cash > cash, $"£{s.Cash - cash}"); Wait(8); check("then it lets you go", f.On_ == null && s.Doing == null, "");
        var g = f.All.First(c => c.T.Drift); Foot(); Ride(CarKind.Hatch, g.At); f.Begin(g); Wait(3.2f); f.Score = g.T.Silver; f.D = g.End; Wait(.1f); check("a drift event is judged on points", f.Medal == 2, $"medal {f.Medal}"); Wait(8);
        Ride(CarKind.Hatch, g.At); f.Begin(g); s.Exit(); s.Car = null; Wait(.2f); check("getting out ends it", f.On_ == null && s.Doing == null, "");
    }
    static void T_Derby()
    {
        var f = s.Add_On<Derby>(); check("it's nowhere near a school", !s.NearSchool(Derby.Ring_, 150), ""); check("it's out in the open", Enumerable.Range(0, 60).All(i => s.World.ShellAt(Derby.Ring_ + M.Fwd(i * M.Tau / 60) * Derby.R) == null) && s.World.ShellAt(Derby.Ring_) == null, s.Map.StreetAt(Derby.Ring_, out _)); var v = Ride(CarKind.Pickup, Derby.Ring_); int cash = s.Cash; Wait(.1f); Use(); check("it starts with a grid", f.Running && f.Field.Count >= 4, $"{f.Field.Count} cars"); Wait(3.2f); float far = 0; float left = 150; while (f.Running && f.Done < 0 && left > 0) { v.Hp = MathF.Max(v.Hp, 60); var prey = f.Field.Where(b => !b.Out).MinBy(b => Vector2.Distance(b.V.Pos, v.Pos)); var to = prey?.V.Pos ?? Derby.Ring_; if (Vector2.Distance(v.Pos, Derby.Ring_) > Derby.R - 3) to = Derby.Ring_; float a = M.Wrap(M.Yaw(M.Norm(to - v.Pos)) - v.Yaw); bool back = left % 3 < 1; Tap(new() { Move = new(back ? .6f : M.Clamp(a * 2, -1, 1), back ? -1 : 1) }); foreach (var b in f.Field) if (!b.Out) far = MathF.Max(far, Vector2.Distance(b.V.Pos, Derby.Ring_)); left -= 1f / 60; }
        check("they wreck each other", f.Done >= 0 && f.Place == 1, $"over in {f.T:0} s, place {f.Place}, {f.Field.Count(b => b.Out)} out"); check("and stay in the ring", far < Derby.R + 12, $"{far:0} m out"); check("winning pays", s.Cash > cash + 200, $"£{s.Cash - cash}"); Wait(7); check("and clears up after itself", !f.Running && s.Wheelmen.Count == 0 && s.Doing == null, "");
        v = Ride(CarKind.Hatch, Derby.Ring_); v.Hp = 100; f.Begin(); Wait(60); check("sitting still loses", !f.Running || f.Place > 1, $"place {f.Place}");
    }
}
public static partial class MoreTest
{
    static void T_Pursuit()
    {
        var f = s.Add_On<Pursuit>(); var road = s.Map.Edges.Where(e => e.Drivable && e.Rank <= 3 && e.Len > 90 && !s.NearSchool(e.Pts[0], 250)).OrderBy(e => Vector2.Distance(e.Pts[0], s.Start)).ToList(); void Chase(int level) { s.Wanted = true; s.Heat = 1; s.Level = level; s.Trouble = level == 3 ? 3 : 1; } Pursuit.Block? plain = null, spiked = null; Vehicle v = null!;
        foreach (var e in road.Take(12)) for (int t = 0; t < 8 && (plain == null || spiked == null); t++) { Tidy(); var d = M.Norm(e.Pts[1] - e.Pts[0]); v = Ride(CarKind.Hatch, e.Pts[0] - M.RightOf(d) * 1.4f, M.Yaw(d)); v.Vel = d * 15; Chase(2); if (f.Lay(v)) { var b = f.Blocks[^1]; if (b.Spikes) spiked = b; else plain = b; } }
        check("roadblocks go across the road ahead", plain is { Cars.Count: > 0, Crew.Count: > 0 }, plain == null ? "none" : $"{plain.Cars.Count} cars, {plain.Crew.Count} officers"); check("and so do stingers", spiked != null, spiked == null ? "none" : $"{spiked.Half * 2:0.0} m wide");
        if (spiked is { } k) { if (!f.Blocks.Contains(k)) f.Blocks.Add(k); k.Used = false; foreach (var c in k.Cars) s.RemoveCar(c); v = Ride(CarKind.Hatch, k.At - k.Dir * 6, M.Yaw(k.Dir)); Chase(2); v.Vel = k.Dir * 15; Wait(.8f); check("driving over one bursts the tyres", f.Flat > 0 && k.Used, $"{f.Flat:0.0} s"); Wait(10); check("which get better", f.Flat <= 0, ""); }
        Tidy(); Foot(); Chase(3); for (int i = 0; i < 60 * 25 && f.Lock <= .5f; i++) { Chase(3); s.Hp = 100; s.OutT = 0; s.Police.Clear(); s.Police.Bust = 0; Tap(new()); } check("the helicopter finds you", f.Flying && f.Lock > .5f, $"{f.Heli.Y - s.Y:0} m up"); check("and keeps the chase going", s.Police.Unseen == 0, ""); s.Inside = true; check("going indoors hides you", f.Hidden, ""); s.Inside = false; f.Fuel = .1f; Wait(.3f); s.Police.Clear(); s.Wanted = false; Wait(20); check("and it goes home", !f.Flying, ""); Wait(50); check("leaving nothing behind", f.Blocks.Count(b => Vector2.Distance(b.At, s.Pos) > 70) == 0, $"{f.Blocks.Count} blocks");
    }
}
public static partial class MoreTest
{
    static void T_Detective()
    {
        var f = s.Add_On<Detective>(); int good = 0, unique = 0; s.Duty = true; for (int i = 0; i < 12; i++) { s.MoveTo(s.Start); s.Doing = null; f.Begin(); if (f.Open is not { } o) continue; good++; var use = o.Clues.Select(c => c.trait).ToArray(); if (o.Suspects.Count(q => use.All(t => q.Is[t] == o.Suspects[o.Guilty].Is[t])) == 1) unique++; if (i < 11) { f.Arrest(o.Suspects[o.Guilty]); s.Doing = null; } } check("cases can be made anywhere", good == 12, $"{good} of 12"); check("and only one person ever fits", unique == good, $"{unique}");
        var c = f.Open!; foreach (var q in c.Clues.ToArray()) { s.MoveTo(q.at); Wait(.05f); Use(); } check("clues can be picked up", c.Found == 3, $"{c.Found}"); foreach (var q in c.Suspects) { s.MoveTo(q.Who.P.Pos + q.Who.P.Dir * 1.2f); for (int i = 0; i < 3; i++) { Wait(.05f); Use(); } } check("everyone answers", c.Suspects.All(q => c.Clues.All(k => q.Known(k.trait))), ""); int points = s.Points, cash = s.Cash; var bad = c.Suspects[c.Guilty]; s.MoveTo(bad.Who.P.Pos + bad.Who.P.Dir * 1.2f); Wait(.05f); Use(); check("an arrest asks twice", f.Open != null, ""); Wait(.05f); Use(); check("the right one pays and counts", f.Open == null && s.Points > points && s.Cash > cash, $"£{s.Cash - cash}, {s.Points - points} points"); check("and they all go home", !c.Suspects.Any(q => s.Folk_.Contains(q.Who)) && s.Doing == null, ""); s.SignOff();
    }
}
public static partial class MoreTest
{
    static void T_Routines()
    {
        var f = s.Add_On<Routines>(); check("there are plenty of regulars", f.All.Count >= 18, $"{f.All.Count}: " + string.Join(", ", f.All.Take(4).Select(r => $"{r.Name}, {r.Job}, drinks at {r.Local}"))); check("nobody works at a school", f.All.All(r => !r.Job.Contains("School") && !r.Job.Contains("Academy") && !r.Job.Contains("Nursery")), ""); float hpm = s.TimeScale / 3600 / 1.45f; int jumps = 0; float worst = 0; foreach (var r in f.All) { var last = Routines.Plan(r, 5, hpm); for (float h = 5; h < 29; h += .004f) { var q = Routines.Plan(r, h % 24, hpm); float d = Vector2.Distance(q.at, last.at); if (d > 2.5f) { jumps++; worst = MathF.Max(worst, d); } last = q; } } check("they get everywhere on foot", jumps == 0, $"{jumps} jumps, worst {worst:0.0} m"); check("the streets are quieter at night", Routines.Walkers(3) < .3f && Routines.Walkers(12) > .7f && Routines.Drivers(3) < .4f, "");
        var g = f.All[0]; s.Sky.Hour = g.Up + .4f * g.ToWork.Len * hpm; Wait(.1f); s.MoveTo(Routines.Plan(g, s.Sky.Hour, hpm).at + new Vector2(1, 0)); Wait(.3f); check("you can find them on the way to work", g.Out, g.Doing); Use(); check("and have a word", s.Modules.Saved.GetValueOrDefault("Routines.Met0") > 0, ""); float mood = f.Mood(g); check("which they like", mood > 0, $"{mood}"); for (int i = 0; i < 3; i++) s.Modules.Raise(new PersonHit(g.P, true)); Wait(.1f); check("they remember being run over", f.Mood(g) < -.9f && s.Grudge(g.P), $"{f.Mood(g)}"); s.Modules.Saved.Remove("Routines.Mood0"); s.Sky.Hour = 14;
    }
    static void T_Events()
    {
        var f = s.Add_On<Events>(); check("the market is out in the open", s.World.ShellAt(Events.MarketAt) == null && !s.NearSchool(Events.MarketAt, 60), ""); check("and so is the bonfire", s.World.ShellAt(Events.FireAt) == null && !s.NearSchool(Events.FireAt, 100), "");
        f.Force = Events.What.Market; s.Sky.Hour = 11; s.MoveTo(Events.MarketAt); Wait(.2f); check("stalls go up", f.Stalls.Count == 8 && s.Folk_.Count > 10, $"{f.Stalls.Count} stalls, {s.Folk_.Count} people"); var st = f.Stalls.First(q => q.kind == 0); s.Cash = 50; s.Hp = 40; s.MoveTo(st.at + st.dir * 1.5f); Wait(.05f); Use(); check("a bacon cob sorts you out", s.Hp > 95 && s.Cash == 47, $"{s.Hp:0}"); s.Sky.Hour = 17; Wait(.2f); check("and pack up at four", f.Stalls.Count == 0 && f.Crowd == 0, $"{f.Crowd} left");
        f.Force = Events.What.PowerCut; s.Sky.Hour = 20; Wait(.2f); check("the lights go out", s.Sky.Out > .5f && f.Boxes.Count == 3, $"{f.Boxes.Count} breakers"); int cash = s.Cash; foreach (var b in f.Boxes.ToArray()) { s.MoveTo(b.at + new Vector2(.4f, 0)); Wait(.05f); Use(); } Wait(.1f); check("until you fix them", s.Sky.Out < .5f && s.Cash >= cash + 200, $"£{s.Cash - cash}");
        f.Force = Events.What.Snow; s.Sky.Hour = 11; Wait(12); check("snow settles", s.Sky.Snow > .8f, $"{s.Sky.Snow:0.00}"); f.Force = Events.What.Nothing; Wait(25); check("and melts", s.Sky.Snow < .05f, $"{s.Sky.Snow:0.00}"); f.Force = Events.What.Carnival; s.Sky.Hour = 13; Wait(.2f); var v = s.Wheelmen.Select(w => w.V).ToArray(); var from = v.Select(q => q.Pos).ToArray(); Wait(25); float least = v.Select((q, i) => Vector2.Distance(q.Pos, from[i])).DefaultIfEmpty().Min(); check("the carnival comes through", v.Length == 6 && least > 25, $"{v.Length} floats, slowest went {least:0} m");
        f.Force = Events.What.Bonfire; s.Sky.Hour = 20; s.MoveTo(Events.FireAt + new Vector2(14, 0)); Wait(.2f); check("everyone turns out for the bonfire", s.Folk_.Count > 14, $"{s.Folk_.Count}"); f.Force = Events.What.Nothing; Wait(.2f); f.Force = null; s.Sky.Hour = 14; check("and every week has five events", Enumerable.Range(0, 7).Count(i => Events.Plan(i) != Events.What.Nothing) == 5, "");
    }
}
public static partial class MoreTest
{
    static void T_Pub()
    {
        check("the dartboard adds up", Darts.Score(new(0, 0)) == 50 && Darts.Score(Darts.Spot(20, .6f)) == 60 && Darts.Score(Darts.Spot(6, .96f)) == 12 && Darts.Score(Darts.Spot(3, .3f)) == 3 && Darts.Score(new(0, 1.05f)) == 0 && Enumerable.Range(1, 20).All(n => Darts.Score(Darts.Spot(n, .78f)) == n), ""); int won = 0; float longest = 0; for (int k = 0; k < 12; k++) { var d = new Darts(.5f); float t = 0; while (d.Result == 0 && t < 900) { t += .05f; d.Step(.05f, default, d.Mine, false, default); } longest = MathF.Max(longest, t); if (d.Result > 0) won++; } check("a game of darts always finishes", longest < 900, $"longest {longest:0} s, throwing blind wins {won} of 12");
        won = 0; longest = 0; int fin = 0; for (int k = 0; k < 14; k++) { var p = new Pool(.6f); float t = 0; while (p.Result == 0 && t < 900) { t += 1 / 60f; if (p.Mine && !p.Moving) { var (a, q) = p.Plan(); p.Shoot(a + (k * 37 % 11 - 5) * .002f, q); } p.Step(1 / 60f, default, false, false, default); } if (p.Result != 0) fin++; if (p.Result > 0) won++; longest = MathF.Max(longest, t); } check("and a game of pool", fin >= 13, $"{fin} of 14, longest {longest:0} s, a steady hand wins {won}");
        for (int w = 0; w < 3; w++) { float sum = 0, len = 0; for (int k = 0; k < 6; k++) { var c = new Cabinet(w); float t = 0; while (c.Result == 0 && t < 400) { t += 1 / 60f; c.Step(1 / 60f, new(MathF.Sin(t * 1.3f + k), 0), false, true, default); } sum += c.Points; len += t; } check($"{Cabinet.Names[w]} ends", len / 6 < 399, $"waving about scores {sum / 6:0} in {len / 6:0} s, prize at {Cabinet.Target[w]}"); }
        var seen = new Dictionary<string, (Interior i, Vector2 at)>(); foreach (var door in s.World.AllDoors.Where(d => d.Shell.B.Signs.Length > 0).GroupBy(d => d.Shell.Id).Select(g => g.First())) { if (Interior.For(s.World, door) is not { } i) continue; if (i.Kind is not ("pub" or "games")) continue; foreach (var q in i.Play) seen.TryAdd(q.what, (i, q.at)); } check("pubs and arcades have them", seen.Count == 3, string.Join(", ", seen.Select(q => $"{q.Key} in {q.Value.i.Name}")));
        var f = s.Add_On<PubGames>(); f.Begin(new Darts(.5f)); s.MoveTo(s.Start); Wait(.1f); check("wandering off ends it", f.Game == null && !s.Seated, "");
    }
    static void T_Looks()
    {
        var f = s.Add_On<Looks>(); s.Cash = 500; var was = s.Look.Pack(); f.Mirror(Looks.Kind.All); check("the mirror opens", f.Listing && s.Seated, ""); int rows = f.Lines().Count; foreach (var r in f.Lines().Where(r => r.Turn != null)) for (int i = 0; i < 20; i++) { r.Turn!(1); r.Turn!(1); r.Turn!(-1); } var back = Getup.From(s.Look.Pack()); check("every choice stays in range", back.Pack().SequenceEqual(s.Look.Pack()) && rows == 15, $"{rows} rows"); f.Choose("That's me"); check("making yourself is free", s.Cash == 500 && !s.Seated && !s.Posing, $"£{s.Cash}");
        f.Mirror(Looks.Kind.Clothes); f.Choose("Top colour", 1); check("a new top costs", f.Bill == 35, $"£{f.Bill}"); f.Choose("Pay"); check("and is paid for", s.Cash == 465, $"£{s.Cash}"); s.Cash = 3; var keep = s.Look.Pack(); f.Mirror(Looks.Kind.Hair); f.Choose("Hair", 1); f.Choose("Pay"); check("no money, no haircut", s.Look.Pack().SequenceEqual(keep) && s.Cash == 3, ""); int shops = 0; foreach (var d in s.World.AllDoors.Where(d => d.Shell.B.Signs.Length > 0)) { if (Interior.For(s.World, d) is not { } q) continue; if (q.Name is "Fancy That" or "Curl Up Hair Salon") { s.Pos = q.Rooms[0].Mid; } if (q.Name is "Fancy That" or "The Ribbon Box" or "Buster's" or "Velvet Moon") shops |= 1 << Array.IndexOf(new[] { "Fancy That", "The Ribbon Box", "Buster's", "Velvet Moon" }, q.Name); } check("the clothes shops are all there", shops == 15, $"{shops}"); s.Look = Getup.From(was); s.MoveTo(s.Start);
    }
    static void T_Scenes()
    {
        var f = s.Add_On<Scenes>(); s.Places.First(q => q.Sort == Sort.House).Mine = true; foreach (var n in new[] { "arrive", "chapter", "king", "slick", "bus", "nev", "house", "chief" }) { int p = f.Played, folk = s.Folk_.Count; f.Play(n); bool on = f.Rolling && s.Filming; s.Hp = 50; s.Harm(20); Until(() => !f.Rolling, 40); check($"\"{n}\" plays through", on && f.Played == p + 1 && !s.Filming && !s.Seated && f.OnStage == 0 && s.Hp >= 50, $"{on} {f.Played - p} {s.Filming} {s.Seated} {s.Folk_.Count - folk} {s.Hp:0}"); }
        f.Play("king"); Wait(.6f); for (int i = 0; i < 6; i++) { Use(); Wait(.05f); } check("they can be skipped", !f.Rolling, ""); f.Due = "bus"; Until(() => f.Rolling, 5); check("they wait their turn", f.Rolling, ""); Until(() => !f.Rolling, 40); s.Places.First(q => q.Sort == Sort.House).Mine = false; s.Hp = 100;
    }
    static void T_Arrival()
    {
        var f = s.Add_On<Arrival>(); f.Begin(); check("the opening starts on the bus", s.Opening && s.Filming && s.JobHere() == null, ""); Until(() => !s.Filming, 60); check("nan has a house nearby", f.Nans.Shell != null && Vector2.Distance(f.Nans.At, s.Start) < 200, $"{Vector2.Distance(f.Nans.At, s.Start):0} m");
        s.MoveTo(f.Nans.At + f.Nans.Out * 1.1f); Wait(.2f); check("finding it moves things on", f.Stage == Arrival.Part.Letter, $"{f.Stage}"); s.LookYaw = s.Yaw = M.Yaw(-f.Nans.Out); Use(); Wait(.6f); check("her door opens", s.In?.Shell == f.Nans.Shell, ""); s.Inside = true; s.Pos = f.Spot; s.Y = s.In!.Floors[0]; Wait(.1f); Use(); check("the letter can be read", f.Reading && s.Seated, ""); Wait(.6f); Use(); Wait(.1f); check("and put down", !f.Reading && !s.Seated && f.Stage == Arrival.Part.Motor, $"{f.Stage}");
        s.Leave(); s.MoveTo(s.Mine!.Pos - s.Mine.R * 2); s.Enter(s.Mine); Wait(.3f); check("getting in the car starts the drive", f.Stage == Arrival.Part.Spin && s.Job is { Side: true }, $"{f.Stage}"); var j = s.Job!; s.Car!.Pos = j.Goal; s.Car.Vel = default; Until(() => j.Step > 0, 5); check("up the lane", j.Step == 1, $"{j.Step}"); s.Car.Pos = j.Goal; s.Car.Vel = default; Until(() => j.Step > 1, 5); check("and back", j.Step == 2, $"{j.Step}"); Foot(); s.MoveTo(s.Start); Wait(1); check("two lads are waiting", j.Foes.Count == 2, $"{j.Foes.Count}");
        s.QuitJob(); s.Failed = null; Until(() => s.Job != null, 8); check("losing gives you another go", s.Job != null && f.Stage == Arrival.Part.Spin, ""); s.Job!.Step = 2; var won = s.Job.Won; s.QuitJob(); won!(); check("winning ends it", !s.Opening && f.Stage == Arrival.Part.Done, ""); Until(() => s.Filming, 6); check("then chapter one", s.Filming, ""); Until(() => !s.Filming, 60); s.MoveTo(s.Giver.At + s.Giver.Dir); Wait(.1f); check("and Beryl's first job", s.JobHere() != null, ""); f.Begin(); Wait(.5f); s.Add_On<Scenes>().Play("arrive"); Until(() => !s.Filming, 60); f.Skip(); check("it can be skipped", !s.Opening && !s.Seated, "");
    }
    static void T_Mates()
    {
        var f = s.Add_On<Mates>(); for (int i = 0; i < 4; i++) check($"{Mates.All[i].Name} has somewhere to stand", f.Home(i) != default && !s.NearSchool(f.Home(i), 80) && s.Map.Push(f.Home(i), .3f) == Vector2.Zero, $"{f.Home(i).X:0},{f.Home(i).Y:0}"); s.MoveTo(f.Home(0) + new Vector2(1, 0)); Wait(.3f); Use(); check("you can talk to them", f.Listing, ""); f.Choose(Mates.All[0].Tales[0].Title); check("a favour is a job", s.Job != null && !f.Listing, s.Job?.Job.Name ?? ""); s.Job!.Won!(); s.QuitJob(); s.Failed = null; check("which wins them over", f.Joined(0) && f.With == 0, "");
        s.MoveTo(s.Start); Wait(2.5f); check("they keep up", Vector2.Distance(f.Body!.P.Pos, s.Pos) < 5, $"{Vector2.Distance(f.Body!.P.Pos, s.Pos):0.0} m"); s.LookYaw = 0; Wait(4, new() { Move = new(0, 1), Run = true }); Wait(1.5f); check("even when you run", Vector2.Distance(f.Body!.P.Pos, s.Pos) < 6, $"{Vector2.Distance(f.Body!.P.Pos, s.Pos):0.0} m"); s.MoveTo(new(40, 78)); Ride(CarKind.Hatch, s.Road_(s.Start).at); Wait(.2f); check("they get in with you", s.Passenger != null && !s.Folk_.Contains(f.Body!), ""); Foot(); Wait(.2f); check("and out again", s.Passenger == null && s.Folk_.Contains(f.Body!), "");
        s.MoveTo(s.Road_(new(276, 60)).at); s.SideJob("x", 0, "", [new(Do.Brawl, "x", default, 0, 3, Who: "LLL")]); int all = s.Heavies.Count; bool hit = Until(() => { s.Hp = 100; return s.Heavies.Any(h => h.Out); }, 40);  check("they fight for you", hit, $"{s.Heavies.Count(h => h.Out)} of {all} down, {string.Join(" ", s.Heavies.Select(h => $"{h.Life:0}"))}, without you lifting a finger"); s.QuitJob(); s.Heavies.Clear(); f.SendHome(); check("and go home", f.With < 0 && Vector2.Distance(f.Home(0), s.Folk_.First(e => e.P.Seed == 30.3f).P.Pos) < 1, "");
    }
    static void T_Homes_()
    {
        var f = s.Add_On<Homes_>(); s.Cash = 9000; int fitted = 0, want = 0; foreach (var (h, i) in s.Places.Select((p, i) => (p, i)).Where(x => x.p.Sort == Sort.House)) { h.Mine = true; var q = Interior.For(s.World, h.Door)!; s.In = q; var room = q.Rooms.Where(r => r.Level == 0).MaxBy(r => r.Area)!; s.Pos = room.Mid; s.Y = q.Floors[0]; s.Pos += q.Push(s.Pos, s.Y, .3f); s.Vel = default; s.Inside = true; Wait(.2f); if (!f.AtHome) { check(h.Name + " counts as home", false, ""); continue; }
            want++; f.Menu(); f.Choose("Lucky gnome"); bool held = f.Carrying != null; int n = f.Things.Count; for (int k = 0; k < 80 && f.Carrying != null; k++) { s.LookYaw += .7f; if (k % 9 == 8) Wait(.4f, new() { Move = new(0, 1) }); Wait(.05f); Use(); } if (held && f.Things.Count == n + 1) fitted++; }
        check("furniture goes in every house", fitted == want && want == 5, $"{fitted} of {want}"); var last = f.Things[^1]; check("and is solid", last.In != null && s.In!.Items.Contains(last.In), ""); int cash = s.Cash; s.Pos = last.At + new Vector2(.6f, 0); f.Menu(); f.Choose("Sell the lucky gnome"); check("and sells for half", s.Cash == cash + 7, $"£{s.Cash - cash}"); f.Choose("That'll do"); s.Leave(); int saved = f.Things.Count; f.Start(); check("it is all remembered", f.Things.Count == saved, $"{saved}");
        f.BuyGarage(); s.Owned.Add(CarKind.Mini); var p = s.Places.First(q => q.Sort == Sort.House); s.MoveTo(p.At); f.Garage(p); f.Choose("Nipper"); check("the garage has your cars", s.Mine?.S.Kind == CarKind.Mini && Vector2.Distance(s.Mine.Pos, p.Kerb) < 25, ""); foreach (var h in s.Places) if (h.Sort == Sort.House) h.Mine = false; f.Things.Clear();
        foreach (var t in Homes_.Range) { var m = t.Make(); if (m == null) check(t.Name, false, ""); }
    }
    static void T_Heists()
    {
        var f = s.Add_On<Heists>(); s.Cash = 0; check("there is somewhere to plan", f.Board != default && !s.NearSchool(f.Board, 80), ""); s.MoveTo(f.Board); Wait(.2f); Use(); check("the plan opens", f.Listing, ""); f.Choose("Locks", 1); f.Choose("Muscle", 1); f.Choose("Driver", 1); check("crew can be picked", f.Lock == 1 && f.Heavy == 1 && f.Wheel == 1, $"{f.Cut:P0} between them"); f.Choose("Not today");
        void To() { s.MoveTo(s.Job!.Goal); Wait(.3f); } void Pins(bool well) { Until(() => f.Cracking, 1); Use(); Until(() => f.Cracking, 1); bool down = false; Until(() => !f.Cracking, 60, () => { bool near = MathF.Abs(M.Wrap(f.Needle - f.Gap)) < f.Width * .7f; down = !down && (well ? near : !near && MathF.Abs(M.Wrap(f.Needle - f.Gap)) > 1); return new() { Use = down }; }); }
        f.Loud = false; f.Set(0); check("off you go", s.Job != null, ""); To(); check("the safe is there", s.Job == null && s.Doing == f.Name, ""); s.MoveTo(f.Marks.Last().Item1); Wait(.2f); Pins(true); check("a steady hand opens it", s.Job != null && s.Job.Now.What == Do.Go, $"{f.Slips} slips"); To(); check("and you get paid", s.Cash > 1100 && f.Done == 1, $"£{s.Cash}"); check("no police if it was clean", !s.Wanted, "");
        s.Cash = 0; f.Set(1); To(); s.MoveTo(f.Marks.Last().Item1); Wait(.2f); Pins(false); check("slipping three times sets it off", s.Job != null && s.Job.Now.What == Do.Brawl, $"{f.Slips} slips"); for (int k = 0; k < 40 && s.Job?.Now.What == Do.Brawl; k++) { foreach (var h in s.Heavies.ToArray()) s.Wallop(h, 999, Vector2.UnitX, true); s.Hp = 100; Wait(.5f); } Wait(.1f); check("and brings the police", s.Wanted && s.Job?.Now.What == Do.Lose, ""); s.Wanted = false; s.Heat = 0; s.Police.Clear(); Wait(.2f); To(); check("you still get something", s.Cash is > 800 and < 2400, $"£{s.Cash}");
        f.Loud = true; f.Set(2); To(); check("loud means fighting first", s.Job?.Now.What == Do.Brawl, ""); s.QuitJob(); s.Failed = null; check("walking away ends it", f.On_ == null && s.Doing == null, ""); f.Loud = false;
    }
    static void T_Chopshop()
    {
        var f = s.Add_On<Chopshop>(); check("there is a yard", f.Yard != default && !s.NearSchool(f.Yard, 80), $"{f.Yard.X:0},{f.Yard.Y:0}"); s.MoveTo(f.Yard + new Vector2(1, 0)); Wait(.2f); Use(); check("Sparky has a list", f.Listing && f.Orders.Count == 3, string.Join(", ", f.Orders.Select(o => $"{o.Kind} £{o.Pay} {o.Street}"))); f.Choose("Leave it"); int first = f.Orders[0].Pay; s.Cash = 0;
        void Bring(Chopshop.Order o, float hp) { s.Unpark(o.Car!); s.Enter(o.Car!); Wait(.1f); s.Wanted = false; s.Heat = 0; s.Car!.Hp = hp; s.Car.Pos = f.Yard; s.Car.Vel = default; s.Car.Snap(s.Map); s.Wanted = false; Wait(.1f); Use(); } var a = f.Orders[0]; Bring(a, 100); check("a mint one pays best", s.Cash == (int)(first * 1.2f) && s.Car == null && f.Orders.Count == 2, $"£{s.Cash} for a £{first} car"); s.Cash = 0; var b = f.Orders[0]; Bring(b, 50); check("a bent one pays less", s.Cash < b.Pay * .5f && s.Cash > 0, $"£{s.Cash} for a £{b.Pay} car");
        var c = f.Orders[0]; s.Unpark(c.Car!); s.Enter(c.Car!); Wait(.1f); check("taking one can be noticed", c.Taken, $"heat {s.Heat:0.00}"); s.Wanted = true; s.Heat = 1; s.Car!.Pos = f.Yard; s.Car.Snap(s.Map); Wait(.05f); Use(); check("not with the police behind you", s.Car != null, "");
    }
    static void T_Together()
    { // two whole games over the loopback, in real time because the connection is
        var A = s; var B = new Sim(new Font(false), A.Project.Root); B.Look = Getup.From([1, 2, 1, 3, 2, 1, 2, 0, 1, 0, 1, 0, 1]); var o = Online.Host(A, "Ann", 0); var q = Online.Join(B, "Bob", $"127.0.0.1:{o.BoundPort}"); var fa = A.Add_On<Together>(); var fb = B.Add_On<Together>();
        void Go(float sec, Func<bool>? done = null, Controls a = default, Controls b = default) { var w = System.Diagnostics.Stopwatch.StartNew(); double last = 0; while (w.Elapsed.TotalSeconds < sec && done?.Invoke() != true) { o.Update(); q.Update(); float d = (float)(w.Elapsed.TotalSeconds - last); last = w.Elapsed.TotalSeconds; A.Update(d, a, false); B.Update(d, b, false); Thread.Sleep(6); } }
        void Move(Sim g, Vector2 p) { o.Relax(3); if (g.Car is { } c) { c.Pos = p; c.Vel = default; c.Snap(g.Map); } else g.MoveTo(p); }
        try
        {
            Go(6, () => o.Others.Count == 1 && o.Others.Values.First().Seen && q.Others.Count == 1); Go(.4f); check("two games join up", o.Others.Count == 1 && q.Others.Count == 1, ""); if (o.Others.Count == 0) return; int bob = o.Others.Keys.First(); check("each sees how the other looks", o.Others[bob].Look.Pack().SequenceEqual(B.Look.Pack()), "");
            // doors
            var sh = A.World.Shells.First(x => A.World.AllDoorsOf(x).Any() && Vector2.Distance(A.World.AllDoorsOf(x).First().At, A.Start) < 60); var door = A.World.AllDoorsOf(sh).First(); Move(A, door.At + door.Out * .9f); Move(B, door.At + door.Out * 1.6f); Go(.4f); A.UseDoor(); Go(1); bool open = B.In != null && B.In.Doors.Any(l => l.Ref.Door == door.Door && l.Open > .5f || l.Want); check("a door opened by one is open for both", open, ""); Move(B, door.At + door.Out * 1.6f); Go(1, () => B.In != null && B.In.Doors.Any(l => l.Want)); B.UseDoor(); Go(1.2f); check("and either can shut it", A.In?.Doors.Any(l => l.Want) != true, "");
            // a race
            fb.Start_(Together.What.Race, 0); Go(6, () => fa.On_ == Together.What.Race && fb.On_ == Together.What.Race && fb.Count <= 0 && fa.Count <= 0); check("a guest can start a race", fa.On_ == Together.What.Race && fb.On_ == Together.What.Race && A.Car != null && B.Car != null && Vector2.Distance(A.Car.Pos, B.Car.Pos) > 2, fa.Aim()?.ToString() ?? ""); check("with a line up and no telling off", q.Corrections == 0, $"{q.Corrections} corrections");
            void Lap(Sim g, Together f) { var c = g.Car!; for (int i = 0; i < 80 && f.Aim() is { } p; i++) { Move(g, p); Go(.05f); } } float far0 = fb.D; Lap(B, fb); Go(.4f); check("first over the line is first", fa.Order_.Count == 1 && fa.Order_[0].who == bob && fb.D > far0, $"{fb.D:0} m"); int cash = A.Cash, cb = B.Cash; Lap(A, fa); Go(4, () => fa.On_ == Together.What.None && fb.On_ == Together.What.None); check("it ends and pays both", fa.On_ == Together.What.None && fb.On_ == Together.What.None && B.Cash - cb > A.Cash - cash && A.Cash > cash, $"£{B.Cash - cb} and £{A.Cash - cash}");
            // a chase
            fa.Start_(Together.What.Chase, 0); Go(6, () => fb.On_ == Together.What.Chase && fb.Count <= 0 && fa.Count <= 0); bool aRuns = fa.Hunted == 0; var cop = aRuns ? B : A; var robber = aRuns ? A : B; check("one runs and one is the police", fa.On_ == Together.What.Chase && fa.Hunted == fb.Hunted && cop.Car?.S.Kind == CarKind.Police && robber.Car?.S.Kind != CarKind.Police, $"{(aRuns ? "Ann" : "Bob")} runs"); Go(1); check("not nicked from a distance", fa.On_ == Together.What.Chase, ""); Move(cop, robber.Car!.Pos + robber.Car.R * 4); Go(5, () => fa.On_ == Together.What.None && fb.On_ == Together.What.None); check("blocked in means nicked", fa.On_ == Together.What.None && fb.On_ == Together.What.None, $"held {fa.Held:0.0}");
            // a job of each sort of step
            check("story jobs can be shared", Together.Shared.Length >= 4, $"{Together.Shared.Length}: {string.Join(", ", Together.Shared.Select(i => Sim.Jobs[i].Name))}"); int all = 0, tried = 0; foreach (int j in Together.Shared)
            {
                if (tried++ >= 4) break; int was = B.Cash; fb.Start_(Together.What.Job, j); Go(2, () => fb.On_ == Together.What.Job && fb.Now_ != null && fb.Clock_ > 0); for (int n = 0; n < 60 && fa.On_ == Together.What.Job; n++)
                { if (fa.Now_.What == Do.Wreck) { if (fb.Target is { } t && B.Car is { } c) { Move(B, t.Pos - t.F * 5.2f); c.Yaw = t.Yaw; c.Vel = t.Vel + t.F * 16; } Go(.5f); if (n > 50) break; } else { var g = n % 2 == 0 ? B : A; var f = n % 2 == 0 ? fb : fa; if (f.Aim() is { } p) Move(g, p); Go(.35f); } } Go(1.5f, () => fb.On_ == Together.What.None); if (B.Cash > was) all++; else { Console.WriteLine($"  stuck: {Sim.Jobs[j].Name} step {fa.Stage} {fa.Now_.What} net {fa.Net:0}"); fa.Start_(Together.What.None, 0); }
            }
            check("and finished by two people, who are both paid", all == Math.Min(4, tried), $"{all} of {tried}");
            q.Dispose(); Go(12, () => o.Others.Count == 0); check("leaving tidies up", o.Others.Count == 0 && B.Online == null, "");
        }
        finally { o.Dispose(); q.Dispose(); A.Online = null; A.Traffic.Target = 0; }
    }
    static void T_Saves()
    {
        string d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bostin-saves-" + Guid.NewGuid().ToString("N")); Settings.Elsewhere = d; try
        {
            var a = Settings.Load(); check("no saves yet", !a.Begun && a.Slot == 1 && Settings.Peek(2) == null, ""); a.Cash = 500; a.Story = 3; a.Volume = .2f; a.Feats = ["Ton Up"]; a.Numbers["Heists.Done"] = 2; a.Save(); bool went = a.SwitchTo(2); var b = Settings.Load(); check("another slot starts fresh", went && b.Slot == 2 && !b.Begun && b.Numbers.Count == 0 && b.Volume == .2f && b.Feats.Count == 1, "options and achievements come along");
            b.Cash = 70; b.Feats.Add("Leg It"); b.Save(); check("the first one shows in the list", Settings.Peek(1) is { Cash: 500, Story: 3 }, ""); b.SwitchTo(1); var c = Settings.Load(); check("and comes back whole", c.Slot == 1 && c.Cash == 500 && c.Story == 3 && c.Numbers["Heists.Done"] == 2 && c.Feats.Count == 2 && Settings.Peek(2)!.Cash == 70, "");
            c.Cash = 600; c.Save(); c.Cash = 601; c.Save(); string f = System.IO.Path.Combine(d, "settings.json"); var t = File.ReadAllText(f); File.WriteAllText(f, t[..(t.Length / 2)]); check("half a file doesn't lose the game", Settings.Load().Cash == 600, "the one before it is used"); check("silly slots are refused", !c.SwitchTo(1) && !c.SwitchTo(9), "");
        }
        finally { Settings.Elsewhere = null; Directory.Delete(d, true); }
    }
    static void T_Photo()
    {
        var p = new Photographer(); var at = new Vector3(s.Pos.X, s.Y + 1.3f, s.Pos.Y); p.Open(at, 0, 0, at, false); for (int i = 0; i < 600; i++) p.Move(new(4, 9, -6), new(.01f, .03f), dt, s.Map.Ground); check("the camera stays near and above ground", Vector3.Distance(p.Eye, at) < 32 && p.Eye.Y > s.Map.Ground(new(p.Eye.X, p.Eye.Z)) + .2f && p.Pitch < 1.5f, $"{Vector3.Distance(p.Eye, at):0} m away"); p.Zoom(99); check("and zooms within reason", p.Fov == .25f, "");
    }
    static void T_Steam()
    {
        var ids = Sim.AllFeats.Select(f => Steam.Id(f.Name)).ToList(); check("every achievement has its own Steam name", ids.Distinct().Count() == ids.Count && ids.All(i => i.Length is > 2 and < 64 && i.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')), $"{ids.Count}, such as {ids[^1]}"); check("not a Steam copy", !Steam.Here() && Steam.Start() == null, "");
        if (Environment.GetEnvironmentVariable("FAKE_STEAM") is { } d) { var st = Steam.Start(d); check("talks to Steam's library", st != null, ""); st!.Sync(["Ton Up", "Leg It"], .1f); st.Sync(["Ton Up", "Leg It", "Leg It"], .1f); st.Dispose(); }
    }
}
public static partial class MoreTest
{
    static void T_Choppers()
    {
        var f = s.Add_On<Choppers>(); check("helipads are on open ground", f.Pads.Count == 5 && f.Pads.All(p => s.World.ShellAt(p.at) == null && !s.NearSchool(p.at, 85)), string.Join(", ", f.Pads.Select(p => $"{p.name} {p.at.X:0},{p.at.Y:0}")));
        s.Cash = 100; s.MoveTo(f.Pads[0].at + new Vector2(3, 0)); Wait(.1f); Use(); check("walking up shows what you can fly", f.Listing && !f.Choose("Fly the Town"), ""); check("hiring costs money", f.Choose("Fly the Bumble") && f.Flying && s.Cash == 60, $"£{s.Cash}"); float g = f.At.Y;
        Wait(.6f); Wait(3, new() { Hand = true }); check("it climbs", f.At.Y > g + 14, $"{f.At.Y - g:0} m"); var from = f.At; Wait(4, new() { Move = new(0, 1) }); float gone = Vector3.Distance(from, f.At); check("and flies forward", gone > 45 && MathF.Abs(f.At.Y - from.Y) < 8, $"{gone:0} m"); Use(); check("no getting out up there", f.Flying, s.Toast);
        // straight at a house
        var h = s.World.Shells.First(q => q.Eave - q.Floor is > 4 and < 8 && Vector2.Distance(q.P[0], s.Start) < 200 && q.Len(0) > 6 && Enumerable.Range(1, 14).All(i => s.World.ShellAt(q.At(0, q.Len(0) / 2) + q.Out(0) * i) == null)); var wall = h.At(0, h.Len(0) / 2); var off = wall + h.Out(0) * 13; f.Put(new(off.X, h.Floor + 2, off.Y)); f.Yaw = M.Yaw(-h.Out(0)); float hull = f.Hull; bool inside = false; for (int i = 0; i < 60 * 5 && f.Flying; i++) { Tap(new() { Move = new(0, 1) }); inside |= f.Flying && s.World.ShellAt(new(f.At.X, f.At.Z)) == h && f.At.Y < h.Eave - 1; } check("walls stop it, and it hurts", !inside && f.Hull < hull, $"{hull - f.Hull:0} off");
        if (!f.Flying) f.Up(0, 0); f.Put(new(f.Pads[0].at.X, s.Map.Ground(f.Pads[0].at) + 9, f.Pads[0].at.Y)); f.Hull = 100; Wait(9, new() { Aim = true }); check("it lands", f.Landed && f.Hull > 90, $"{f.Hull:0}"); Use(); check("and you get out", !f.Flying && s.Car == null && MathF.Abs(s.Y - s.Map.Ground(s.Pos)) < .5f && !s.Seated, "");
        s.Cash = 50000; f.Buy(2); f.Up(2, 0); int cash = s.Cash; var d = f.Drop!.Value; f.Put(new(d.X, s.Map.Ground(d) + 20, d.Y)); Wait(.5f); Use(); Until(() => s.Cash != cash, 8); check("parcels land and pay", s.Cash > cash && f.Dropped == 1 && f.Drop != d, $"£{s.Cash - cash}"); for (int c = 0; c < Choppers.Courses.Length; c++)
        { f.Begin(c); float len = 0; for (int i = 0; i < f.Rings.Count; i++) { var to = f.Rings[i]; for (int k = 0; k < 60 * 45 && f.Course == c && f.Gate == i; k++) { var v = to - (f.At + new Vector3(0, 1.2f, 0)); f.Hull = 100; f.Yaw = M.Yaw(new(v.X, v.Z)); float flat = new Vector2(v.X, v.Z).Length(); float up = f.At.Y - s.Map.Terrain(f.At.X, f.At.Z); bool over = flat < 5; Tap(new() { Move = new(0, over || up < 45 && flat > 5 ? 0 : M.Clamp(flat / 40, .08f, 1)), Hand = !over && up < 60, Aim = over }); } len++; } check($"{Choppers.Courses[c]} can be flown", f.Course < 0 && f.Best(c) > 0, $"{f.Best(c):0} s, medal {f.MedalOf(c)}, ring {f.Gate} of {f.Rings.Count}, at {f.At:0} v {f.V:0}, wants {f.Rings[Math.Min(f.Gate, f.Rings.Count - 1)]:0}, flying {f.Flying}, course {f.Course}"); }
        f.Hull = 0; Wait(.1f); check("wrecking it puts you back on foot", !f.Flying && !s.Flying, s.Toast); s.Cash = 0;
    }
}
public static partial class MoreTest
{
    static void T_Finds()
    {
        var f = s.Add_On<Finds>(); int bad = f.At.Count(p => s.World.ShellAt(p) != null || s.Map.SurfaceAt(p) == Surf.Road || s.NearSchool(p, 85) || s.Roads.Nearest(p, 4).Item3 > 36); check("places to find are all in reach", bad == 0 && f.At.Distinct().Count() == Finds.Spots.Length, $"{bad} badly placed"); int paid = s.Cash, stuck = 0; for (int i = 0; i < f.At.Length; i++) { s.MoveTo(f.At[i] + new Vector2(2, 0)); Wait(.1f); Use(); if (!f.Found(i)) stuck++; } check("every one can be found", stuck == 0 && f.SetsDone == 5, $"{f.FoundCount} found, £{s.Cash - paid}");
        for (int i = 0; i < f.LookoutCount; i++) { s.MoveTo(f.Lookouts[i] + new Vector2(2, 0)); Wait(.1f); Use(); } check("lookouts can be climbed", Enumerable.Range(0, f.LookoutCount).All(f.Climbed), ""); s.Hp = 30; int had = f.Has(1); f.Give(1); check("tea does you good", f.Consume(1) && s.Hp > 40 && f.Has(1) == had, $"{s.Hp:0}"); s.Hp = 100; check("not when you're full", !f.Consume(1), s.Toast);
        int dug = 0; string bad_ = ""; for (int i = 0; i < 60; i++) { f.Give(Finds.Maps); if (!f.Consume(Finds.Maps)) { bad_ += $" no spot from {s.Pos}: {s.Toast};"; s.MoveTo(s.Start); continue; } var g = f.Grave!.Value; s.MoveTo(g + new Vector2(1, 0)); Wait(.05f); int cash = s.Cash; Use(); Wait(.05f); if (f.Grave == null && s.Cash > cash) dug++; else { bad_ += $" {g}, me {s.Pos}, car {s.Car != null}, in {s.Inside}, seated {s.Seated}, says {s.Toast};"; Foot(); s.MoveTo(g + new Vector2(1, 0)); Wait(.05f); Use(); } } check("torn maps lead to treasure", dug == 60, $"{dug} of 60{bad_}"); f.Save_(0); s.Tally("Driven", 9000); Wait(.1f); check("the daily list ticks off", f.Ticked(0), $"{f.Today(0).Text}, {f.Worth}"); foreach (var t in new[] { "Walked", "Driven", "Knocked out", "Smashed", "Races won", "Parcels", "Fares", "Flown", "Good turns", "Looked", "Chapters", "Combos" }) s.Tally(t, 9000); Wait(.1f); check("and all three make a streak", f.Streak == 1, ""); f.Fresh(); check("a new day brings a new list", !f.Ticked(0) && f.Streak == 1, f.Today(1).Text);
    }
}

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
        check = c; s = sim; s.Traffic.Target = 0; var only = Environment.GetEnvironmentVariable("MORE"); foreach (var m in typeof(MoreTest).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Where(m => m.Name.StartsWith("T_")).OrderBy(m => m.Name)) if (only == null || only.Split(',').Contains(m.Name[2..])) { Tidy(); m.Invoke(null, null); }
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

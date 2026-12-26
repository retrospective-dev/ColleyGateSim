using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// A street race: `Via` are points on real roads, joined up by the shortest way through them.
public sealed record RaceDef(string Name, string Where, int Laps, int Prize, Vector2[] Via) { public bool Loop => Laps > 0; }
public sealed class Rival(Vehicle v, string name) { public readonly Vehicle V = v; public readonly Driver Dr = new(v); public string Name = name; public float Done = -1, Lost; public bool Out; }
public sealed class Race
{
    public RaceDef Def = null!; public Path P = null!; public readonly List<float> Gates = new(); public readonly List<Rival> Rivals = new(); public int Next; public float Count = 3.6f, Time, D, Lap, Close, Wrong; public int Place = 1; public float Finished = -1; public int Won, Level; public bool Record; public Host? Host;
    public const float Grid = 30; public float End => P.Len - 12; public int LapNo => Def.Loop ? Math.Min(Def.Laps, 1 + (int)(MathF.Max(0, D - Grid) / Lap)) : 1;
}

public sealed partial class Sim
{
    public static readonly RaceDef[] Races = [
        new("High Street Dash", "Windmill Hill to Lyde Green", 0, 120, [new(354, 241), new(-19, -6), new(-218, -77), new(-600, 74)]),
        new("Colman Hill Circuit", "Three laps, Bellevale to Shelton Lane", 3, 180, [new(901, 249), new(687, 192), new(406, 236)]),
        new("Banners Lane Blast", "Two laps, all hills", 2, 220, [new(520, -384), new(168, -249), new(185, 198), new(354, 241), new(706, 181), new(695, -10)]),
        new("Black Country Grand Prix", "One very long lap", 1, 400, [new(-212, -76), new(262, 228), new(151, 749)]),
        new("Overend Sprint", "The estate to Colman Hill", 0, 260, [new(388, -383), new(168, -249), new(185, 198), new(600, 196)]),
        new("Park Lane Loop", "Two laps, west side", 2, 300, [new(-176, -137), new(-203, -346), new(-847, -248)]),
        new("Abbey Road Run", "Overend to Two Gates, the long way", 0, 320, [new(490, -585), new(618, 534), new(226, 731), new(71, 190)]),
        new("The Long Way Round", "Everywhere, once", 1, 750, [new(55, 79), new(375, -67), new(-320, 327), new(-168, -753), new(-686, -736)])];
    public Race? Race; public readonly Dictionary<string, float> Best = new(); public readonly List<(RaceDef def, Path path, Vector2 at, Vector2 dir, float lap)> Starts = new();
    static readonly string[] Names = ["Daz", "Shaz", "Kev", "Tink", "Bab", "Gaz", "Mo", "Jules"]; static readonly Vector3[] Paints = [new(.98f, .78f, .05f), new(.10f, .62f, .90f), new(.95f, .30f, .05f), new(.35f, .80f, .18f), new(.72f, .18f, .72f)];
    void FindRaces() { foreach (var d in Races) if (Lay(d) is { } s) Starts.Add(s); }
    public (RaceDef def, Path path, Vector2 at, Vector2 dir, float lap)? Lay(RaceDef d)
    {
        { // one lap first, then as many copies as there are laps
            var used = new HashSet<int>(); var pts = new List<Vector2>(); var head = Vector2.Zero; int n = d.Via.Length; for (int i = 0; i + (d.Loop ? 0 : 1) < n; i++) { var leg = Roads.Points(d.Via[i], d.Via[(i + 1) % n], head, used); if (leg == null || leg.Count < 2) continue; pts.AddRange(pts.Count > 0 ? leg.Skip(1) : leg); int k = pts.Count - 1; while (k > 0 && Vector2.Distance(pts[k - 1], pts[^1]) < 1) k--; head = M.Norm(pts[^1] - pts[Math.Max(0, k - 1)]); }
            if (pts.Count < 3) return null; float lap = new Path(pts).Len; var all = new List<Vector2>(pts); for (int i = 1; i < d.Laps; i++) all.AddRange(pts.Skip(1)); if (d.Loop) { var one = new Path(pts); for (float s = 0; s < Game.Race.Grid + 14; s += 5) all.Add(one.Pos(s, out _)); } var path = Roads.Smooth(all, 8); if (d.Loop) lap = (path.Len - Game.Race.Grid - 12) / d.Laps; var at = path.Pos(Game.Race.Grid, out var dir); return (d, path, at, dir, lap);
        }
    }
    public (RaceDef def, Path path, Vector2 at, Vector2 dir, float lap)? StartHere() => HostHere()?.Start;
    public void BeginRace((RaceDef def, Path path, Vector2 at, Vector2 dir, float lap) s)
    { if (Modules.Find("Races") is { Enabled: false }) { Say("Races are switched off"); return; }
        if (Car == null || Car.Wreck) { Say("You need a car for this"); return; } EndRace(); var host = Hosts.Find(h => h.Race == s.def.Name) ?? Hosts.Find(h => h.League && s.def.Name.StartsWith("Street League")); int level = host?.League == true ? Math.Min(9, (League - 1) / 3) : Math.Min(2, Wins(s.def.Name)); var q = new Race { Host = host, Level = level, Def = s.def, P = s.path, Lap = s.lap }; float step = 110; int n = Math.Max(3, (int)((q.End - Game.Race.Grid) / step)); for (int i = 1; i <= n; i++) q.Gates.Add(M.Lerp(Game.Race.Grid, q.End, (float)i / n));
        Vector2 Slot(int i, out Vector2 d) { var p = s.path.Pos(Game.Race.Grid - 3 - i / 2 * 6.5f, out d); return p + M.RightOf(d) * (i % 2 == 0 ? -1.6f : 1.6f); }
        foreach (var t in Traffic.Cars.ToArray()) Traffic.Take(t); Traffic.Closed = true; foreach (var v in ParkedNear(s.at, 60).ToArray()) { for (float k = 2; k < Game.Race.Grid + 25; k += 3) if (Vector2.Distance(s.path.Pos(k, out _), v.Pos) < 3.4f) { Unpark(v); loose.Remove(v); break; } }
        for (int i = 0; i < 5; i++) { var p = Slot(i, out var d); var v = new Vehicle(Models.Specs[(int)(i % 3 == 0 ? CarKind.Sports : i % 3 == 1 ? CarKind.Saloon : CarKind.Hatch)], p, M.Yaw(d), Paints[i]) { Boost = 1 }; if (i == 0 && host != null) v = new Vehicle(Models.Spec(host.Kind == CarKind.Estate ? CarKind.Saloon : host.Kind), p, M.Yaw(d), host.Paint) { Boost = 1 }; v.Snap(Map); var r = new Rival(v, Names[(i * 3 + Rand(Names.Length)) % Names.Length]) { }; if (i == 0 && host != null) r.Name = host.Name; while (q.Rivals.Any(z => z.Name == r.Name)) r.Name = Names[Rand(Names.Length)]; r.Dr.Follow(s.path); r.Dr.Lane = i % 2 == 0 ? -1.3f : 1.3f; q.Rivals.Add(r); }
        var me = Slot(5, out var md); Car.Pos = me; Car.Vel = default; Car.W = 0; Car.Drift = 0; Car.Yaw = M.Yaw(md); Car.Hp = MathF.Max(Car.Hp, 60); Car.Snap(Map); LookYaw = Car.Yaw; q.D = Game.Race.Grid - 16; q.Place = 6; Race = q; Traffic.Update(0, Focus, new(), null);
    }
    public void EndRace() { Race = null; }
    void Racing(float dt)
    {
        if (Race is not { } r) return; if (Car == null) { r.Close += dt; if (r.Close > 12 || Vector2.Distance(Focus, r.P.Pos(r.D, out _)) > 120) { EndRace(); Say("Race abandoned"); } return; } r.Close = 0;
        if (r.Count > 0) { float was = r.Count; r.Count -= dt; if (MathF.Ceiling(was) != MathF.Ceiling(r.Count) && r.Count < 3) Audio.Beep(r.Count <= 0 ? 1320 : 660); return; } if (r.Finished < 0) r.Time += dt;
        // how far round everyone is
        float bd = 1e9f, b = r.D; for (float s = MathF.Max(0, r.D - 20); s < MathF.Min(r.P.Len, r.D + 45); s += 1.5f) { float d = Vector2.DistanceSquared(r.P.Pos(s, out _), Car.Pos); if (d < bd) { bd = d; b = s; } } float gate = r.Next < r.Gates.Count ? r.Gates[r.Next] : r.End; if (bd < 900) r.D = MathF.Min(b, gate + 25); r.P.Pos(r.D, out var way); r.Wrong = Vector2.Dot(Car.Vel, way) < -4 ? r.Wrong + dt : 0;
        if (r.Next < r.Gates.Count && Vector2.Distance(r.P.Pos(gate, out _), Car.Pos) < 13) { r.Next++; Audio.Beep(980); if (r.Next == r.Gates.Count) Finish(r); }
        foreach (var q in r.Rivals) { if (q.Out) continue; if (q.Done < 0 && q.Dr.D >= r.End) q.Done = r.Time; if (q.Dr.Idle > 4) { if ((q.Lost += dt) > 1 && Vector2.Distance(q.V.Pos, Focus) > 40) { var p = r.P.Pos(MathF.Min(q.Dr.D + 6, r.P.Len), out var d); if (!Traffic.Cars.Any(t => Vector2.Distance(t.V.Pos, p) < 6)) { q.V.Pos = p; q.V.Yaw = M.Yaw(d); q.V.Vel = d * 6; q.V.W = 0; q.V.Drift = 0; q.V.Snap(Map); q.Dr.Back = 0; q.Dr.D += 6; q.Lost = 0; } } } else q.Lost = 0; }
        if (r.Finished < 0) r.Place = 1 + r.Rivals.Count(q => !q.Out && (q.Done >= 0 || q.Dr.D > r.D)); else if ((r.Finished += dt) > 9) EndRace();
    }
    void Finish(Race r)
    {
        r.Finished = 0; r.Place = 1 + r.Rivals.Count(q => !q.Out && q.Done >= 0); r.Won = r.Place switch { 1 => Prize(r), 2 => Prize(r) / 2, 3 => Prize(r) / 4, _ => 0 }; int Prize(Race q) => q.Host?.League == true ? q.Def.Prize : Purse(q.Def, q.Level); if (r.Host?.League == true) r.Record = false; else if (!Best.TryGetValue(r.Def.Name, out float b) || r.Time < b) { Best[r.Def.Name] = r.Time; r.Record = true; } if (r.Won > 0) { Cash += r.Won; Audio.Coin(); } Say(r.Place == 1 ? "You won!" : $"Finished {Ordinal(r.Place)}"); if (r.Place == 1) { string key = "Race." + (r.Host?.League == true ? "League" : r.Def.Name); Modules.Saved[key] = Modules.Saved.GetValueOrDefault(key) + 1; if (r.Host?.League != true) WonRace(r.Def.Name); if (r.Host is { } hb) Say($"{hb.Name}: \"{hb.Beaten}\""); Dirty = true; } Modules.Raise(new RaceDone(r.Def.Name, r.Place, r.Time));
    }
    public static string Ordinal(int n) => n + (n switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    (float throttle, float steer) Drive(Rival q, float dt, IEnumerable<Vehicle> others)
    { // held at the line, then flat out, easing off when well ahead of the player and digging in when behind
        var r = Race!; if (r.Count > 0 || q.Out) return (0, 0); float gap = r.D - q.Dr.D; if (q.Done >= 0) { q.Dr.Top = 0; return (q.V.Forward > .5f ? -.6f : 0, 0); } q.Dr.Skill = (q.V.S.Kind == CarKind.Hatch ? .98f : 1.08f) + r.Level * (r.Host?.League == true ? .018f : .045f) + M.Clamp(gap / 260, -.22f, .28f); q.Dr.Top = 31 + r.Level * (r.Host?.League == true ? .5f : 1.2f) + M.Clamp(gap / 14, -7, 8); q.Dr.Boost = gap > 25 && q.V.Speed > 8; if (q.Dr.Boost) q.V.Boost = MathF.Max(q.V.Boost, .2f); return q.Dr.Think(dt, null, others);
    }
}

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Somebody stood by their car who fancies their chances. Drive up to them to race.
public sealed class Host { public string Name = "", Race = "", Boast = "", Beaten = ""; public Local L = null!; public CarKind Kind; public Vector3 Paint; public Vehicle? Motor; public (RaceDef def, Path path, Vector2 at, Vector2 dir, float lap)? Start; public bool League => Race == ""; }

public sealed partial class Sim
{
    static readonly (string race, string name, CarKind car, Vector3 paint, int style, Vector3 skin, Vector3 top, Vector3 hair, string boast, string beaten)[] Racers = [
        ("High Street Dash", "Shaz", CarKind.Hatch, new(.95f, .20f, .50f), 4, new(.93f, .75f, .64f), new(.95f, .30f, .60f), new(.96f, .82f, .30f), "First to Lyde Green. Loser buys the chips.", "I had a stone in me shoe. Go again?"),
        ("Colman Hill Circuit", "Kev", CarKind.Saloon, new(.12f, .42f, .85f), 3, new(.86f, .66f, .54f), new(.14f, .40f, .80f), new(.36f, .22f, .12f), "Three times round my hill. MY hill.", "All right. Our hill."),
        ("Banners Lane Blast", "Tink", CarKind.Sports, new(.98f, .80f, .10f), 4, new(.55f, .36f, .25f), new(.98f, .74f, .10f), new(.10f, .07f, .06f), "It's all hills. Hope your brakes are paid for.", "You drive like my nan. She's terrifying."),
        ("Black Country Grand Prix", "Gaz", CarKind.Estate, new(.22f, .62f, .30f), 5, new(.90f, .70f, .58f), new(.20f, .55f, .28f), new(.62f, .30f, .12f), "One lap. The dog's coming with me.", "The dog says best of three."),
        ("Overend Sprint", "Jules", CarKind.Mini, new(.95f, .42f, .12f), 3, new(.72f, .50f, .36f), new(.94f, .44f, .12f), new(.12f, .08f, .08f), "Small car. Big gob. Let's have it.", "Fine. But my gob's still bigger."),
        ("Park Lane Loop", "Mo", CarKind.HotRod, new(.50f, .16f, .72f), 1, new(.40f, .26f, .18f), new(.48f, .18f, .70f), new(.08f, .07f, .08f), "Two laps. Try not to look at the engine.", "You looked at the engine. I saw you."),
        ("Abbey Road Run", "Bab", CarKind.Pickup, new(.80f, .14f, .12f), 4, new(.94f, .78f, .68f), new(.80f, .16f, .14f), new(.80f, .34f, .14f), "It's the long way. I've brought sandwiches.", "You can have the egg one."),
        ("The Long Way Round", "Old Spence", CarKind.Sports, new(.10f, .12f, .16f), 1, new(.84f, .66f, .56f), new(.24f, .24f, .28f), new(.86f, .86f, .88f), "I raced this in 1974. Never been beaten.", "1974 was a good year. So's this one, for you."),
        ("", "Clipboard Carol", CarKind.Hatch, new(.96f, .96f, .92f), 3, new(.88f, .68f, .58f), new(.98f, .86f, .14f), new(.40f, .28f, .22f), "Street League. New route every time, and it never ends.", "Up you go. Next one's quicker.")];
    public readonly List<Host> Hosts = new();
    static readonly Vector2 LeagueSpot = new(60, 120);
    void PlaceHosts()
    {
        foreach (var r in Racers)
        {
            (RaceDef def, Path path, Vector2 at, Vector2 dir, float lap)? st = null; foreach (var s in Starts) if (s.def.Name == r.race) st = s; if (r.race != "" && st == null) continue; var near = st?.at ?? LeagueSpot; Local? l = null; for (int i = 0; i < 12 && l == null; i++) { var q = Verge(near + M.Fwd(i * 2.4f) * (i * 7)); if (q != null && !Locals.Any(o => Vector2.Distance(o.Kerb, q.Kerb) < 17) && !Hosts.Any(o => Vector2.Distance(o.L.Kerb, q.Kerb) < 17)) l = q; }
            if (l == null) continue; l.Name = r.name; var b = l.Body = People.Extra(l.At, l.Dir); b.Style = r.style; b.Skin = r.skin; b.Top = r.top; b.Legs = new(.14f, .15f, .22f); b.Hair = r.hair; Hosts.Add(new() { Name = r.name, Race = r.race, Boast = r.boast, Beaten = r.beaten, L = l, Kind = r.car, Paint = r.paint, Start = st });
        }
        foreach (var h in Hosts) Pose(h);
    }
    /// Puts their car back at the kerb, just past them, so that there is room to pull up.
    void Pose(Host h)
    {
        if (h.Motor is { } old) { if (Car == old || Vector2.Distance(old.Pos, Focus) < 60) return; Unpark(old); loose.Remove(old); h.Motor = null; } var f = M.Fwd(h.L.KerbYaw); foreach (float k in new[] { 8.5f, -8.5f, 11.5f, -11.5f }) { var v = new Vehicle(Models.Spec(h.Kind), h.L.Kerb + f * k, h.L.KerbYaw, h.Paint); bool clear = true; for (int i = 0; i < 3; i++) clear &= Map.Push(v.Circle(i), v.Rad) == Vector2.Zero && Map.SurfaceAt(v.Circle(i)) == Surf.Road; if (!clear) continue; foreach (var o in ParkedNear(v.Pos, 12).ToArray()) if (o != Mine && Vector2.Distance(o.Pos, v.Pos) < 5.2f) { Unpark(o); loose.Remove(o); } v.Snap(Map); Park(v); h.Motor = v; return; }
    }
    /// How many times this race has been won. The rivals sharpen up after each of the first two.
    public int Wins(string race) => (int)Modules.Saved.GetValueOrDefault("Race." + race); public int League => 1 + (int)Modules.Saved.GetValueOrDefault("Race.League");
    public static readonly string[] Grades = ["Friendly", "Serious", "No mercy"]; public static int Purse(RaceDef d, int level) => (int)(d.Prize * (level switch { 0 => 1, 1 => 1.6f, _ => 2.4f }) / 10) * 10;
    public Host? HostHere() { if (!Playing || Race != null || Wanted || Job != null || Duty || Talking != null || Doing != null || Inside || Opening) return null; float r = Car != null ? 9 : 3; foreach (var h in Hosts) if (Vector2.DistanceSquared(Car != null ? h.L.Kerb : h.L.At, Focus) < r * r) return h; return null; }
    /// A route nobody has driven before: a loop through three points on real roads, the same for everyone at the same level.
    public (RaceDef def, Path path, Vector2 at, Vector2 dir, float lap)? LeagueRoute(int level)
    {
        var r = new Random(level * 7919 + 13); var home = Hosts.Find(h => h.League)?.L.Kerb ?? LeagueSpot; int laps = level % 3 == 0 ? 2 : 1;
        for (int t = 0; t < 50; t++)
        {
            var via = new List<Vector2>(); float a0 = (float)r.NextDouble() * M.Tau, reach = 200 + 22 * MathF.Min(level, 10) - t * 3; int n = 2 + r.Next(2); via.Add(RoadAt(home).at); for (int i = 0; i < n; i++) { float a = a0 + i * M.Tau / n + ((float)r.NextDouble() - .5f) * .5f; var p = home + M.Fwd(a) * reach * (.5f + .5f * (float)r.NextDouble()); p.X = M.Clamp(p.X, 130 - Map.HX, Map.HX - 130); p.Y = M.Clamp(p.Y, 130 - Map.HZ, Map.HZ - 130); via.Add(RoadAt(p).at); }
            if (Lay(new($"Street League {level}", laps == 1 ? "One lap" : "Two laps", laps, Math.Min(1500, 120 + 35 * level), [.. via])) is not { } s || s.path.Len is < 900 or > 4400) continue; bool ok = true; for (float d = 4; d < s.path.Len - 8 && ok; d += 4) { s.path.Pos(d, out var a); var p = s.path.Pos(d + 8, out var b); ok = Vector2.Dot(a, b) > -.5f && Map.Push(p, 1.2f) == Vector2.Zero && !NearSchool(p, 60); } if (ok) return s;
        }
        return null;
    }
    public void Challenge(Host h)
    {
        if (Car == null || Car.Wreck || Car.S.Kind is CarKind.Bus) { Say(Car?.S.Kind == CarKind.Bus ? $"{h.Name}: \"Not in a bus.\"" : $"{h.Name}: \"Come back in a car.\""); return; }
        var s = h.League ? LeagueRoute(League) : h.Start; if (s is not { } go) { Say("Roadworks. Try again in a bit"); return; } Speak(h.Boast, h.L.Body.Style == 4 ? 200 : 120, .7f, .3f, h.Name.Length * 5); BeginRace(go);
    }
    /// The roads are closed for races, trials and the derby.
    public bool RoadsShut => Race != null || Trialling?.On_ != null; Trials? trialling; Trials? Trialling => trialling ??= Features.OfType<Trials>().FirstOrDefault();
    void ShutRoads() { Traffic.Closed = RoadsShut; if (Traffic.Closed && Traffic.Cars.Count > 0) foreach (var t in Traffic.Cars.ToArray()) if (Race != null || Vector2.Distance(t.V.Pos, Focus) > 25) Traffic.Take(t); else t.Gone = false; }
    void HostsTick(float dt) { foreach (var h in Hosts) { var b = h.L.Body; b.Phase += dt * 2; var to = Vector2.Distance(Focus, h.L.At) < 14 ? M.Norm(Focus - h.L.At) : h.L.Dir; b.Dir = M.Norm(Vector2.Lerp(b.Dir, to, M.Damp(5, dt))); if (Race == null && (h.Motor == null || !Parked.Contains(h.Motor) || h.Motor.Wreck) && Vector2.Distance(Focus, h.L.At) > 120) Pose(h); } }
}

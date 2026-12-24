using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// The law. Trouble fills the heat meter; when it is full they come for you, in greater numbers the longer it goes on, until they catch you or lose sight of you for long enough.
public sealed class Police(Sim s)
{
    public sealed class Car(Vehicle v) { public readonly Vehicle V = v; public readonly Driver Dr = new(v); public float Repath, Life; public bool Crewed = true, Sees; }
    public sealed class Officer { public People.Ped P = null!; public Car From = null!; public Vector2 Vel; public float Cool = 1.2f, Walk; public bool Aim, Sees; }
    public readonly List<Car> Cars = new(); public readonly List<Officer> Officers = new(); float next; public bool Seen, Spotted; public float Unseen, Bust; public int Dispatched;
    static readonly int[] Wanted = [0, 2, 4, 6];
    public void Clear() { Cars.Clear(); Officers.Clear(); Bust = 0; Unseen = 0; next = 0; }
    public bool Dispatch(Func<Vector2, bool>? hidden)
    { // somewhere on the road network out of sight, already heading over
        var at = s.Focus; for (int t = 0; t < 40; t++)
        {
            var e = s.Map.Edges[s.Rand(s.Map.Edges.Length)]; if (!e.Drivable || e.Len < 14) continue; var p = new Path(e.Pts).Pos(e.Len * (.2f + .6f * s.Rand()), out var d); float q = Vector2.Distance(p, at); if (q < 65 || q > 190 || MathF.Abs(p.X) > s.Map.HX - 25 || MathF.Abs(p.Y) > s.Map.HZ - 25 || hidden != null && q < 150 && !hidden(p)) continue;
            if (Vector2.Dot(d, at - p) < 0) d = -d; var lane = p - M.RightOf(d) * e.w / 4; if (s.Traffic.Cars.Any(c => Vector2.DistanceSquared(c.V.Pos, lane) < 90) || Cars.Any(c => Vector2.DistanceSquared(c.V.Pos, lane) < 90) || s.ParkedNear(lane).Any(v => Vector2.DistanceSquared(v.Pos, lane) < 20) || s.Map.Push(lane, 1.2f) != Vector2.Zero) continue; if (s.Roads.Go(lane, at, d) is not { } way || way.Len > q * 3 + 120) continue;
            var c = new Car(new Vehicle(Models.Specs[(int)CarKind.Police], lane, M.Yaw(d), new(.95f, .96f, .98f)) { Vel = d * 9 }); c.V.Snap(s.Map); c.Dr.Follow(way); c.Repath = 1.5f; Cars.Add(c); Dispatched++; return true;
        }
        return false;
    }
    public void Update(float dt, Func<Vector2, bool>? hidden)
    {
        var at = s.Focus; Seen = false; var aim = new Vector3(at.X, s.Y + 1, at.Y); foreach (var c in Cars) { c.Sees = Vector2.DistanceSquared(c.V.Pos, at) < 85 * 85 && !s.Map.Blocked(c.V.Pos, at) && !s.Inside; Seen |= c.Sees; } foreach (var o in Officers) { o.Sees = o.P.Down <= 0 && Vector2.DistanceSquared(o.P.Pos, at) < 50 * 50 && !s.Map.Blocked(o.P.Pos, at) && !s.Inside; Seen |= o.Sees; }
        if (!s.Wanted) { for (int i = Cars.Count - 1; i >= 0; i--) { var c = Cars[i]; c.Life += dt; if (c.Life > 3 && Vector2.Distance(c.V.Pos, at) > 45 && (hidden == null || hidden(c.V.Pos)) || c.Life > 14) Cars.RemoveAt(i); } Officers.RemoveAll(o => Vector2.Distance(o.P.Pos, at) > 30 && (hidden == null || hidden(o.P.Pos)) || !Cars.Contains(o.From)); Bust = 0; return; }
        Spotted |= Seen; Unseen = Seen ? 0 : Unseen + dt; next -= dt; if (next <= 0 && Cars.Count < Wanted[s.Level]) next = Dispatch(hidden) ? 2.6f : .4f; Cars.RemoveAll(c => Vector2.Distance(c.V.Pos, at) > 260 || c.Crewed && c.Dr.Idle > 5 && !c.Sees && (hidden == null || hidden(c.V.Pos))); Officers.RemoveAll(o => !Cars.Contains(o.From) && Vector2.Distance(o.P.Pos, at) > 60);
        // caught: boxed in and stopped, or an officer has hold of you
        bool held = !s.Inside && (s.Car != null ? s.Car.Speed < 2.2f && Cars.Any(c => Vector2.Distance(c.V.Pos, at) < 7.5f && c.Sees) || s.Car.Speed < 2.2f && Officers.Any(o => o.P.Down <= 0 && Vector2.Distance(o.P.Pos, at) < 2.8f) : Officers.Any(o => o.P.Down <= 0 && Vector2.Distance(o.P.Pos, at) < 1.9f)); Bust = M.Clamp(Bust + (held ? dt / (s.Car != null ? 2.4f : 1.1f) : -dt * .7f), 0, 1); if (Bust >= 1 && !s.Frozen) s.Busted();
        foreach (var o in Officers.ToArray()) // a copy: a shot can knock you out, which sends them all home
        {
            var p = o.P; if (People.Tumble(p, s.Map, dt)) { o.Vel = default; o.Aim = false; continue; } p.Fear = 0; var to = at - p.Pos; float d = to.Length(); bool chase = d < 40 || o.Sees; var goal = chase ? at : o.From.V.Pos; var dir = M.Norm(goal - p.Pos); bool shoot = s.Level >= 2 && o.Sees && d < 28 && (s.Car == null || s.Car.Speed < 20); o.Aim = shoot; float want = shoot && d > 6 && s.Level == 3 ? 1.4f : d < (s.Car != null ? 1.6f : .7f) ? 0 : 5.1f;
            o.Vel += (dir * want - o.Vel) * M.Damp(7, dt); p.Pos += o.Vel * dt; p.Pos += s.Map.Push(p.Pos, .32f, .9f); foreach (var v in s.ParkedNear(p.Pos, 8).Concat(Cars.Select(c => c.V)).Concat(s.Car != null ? [s.Car] : [])) for (int i = 0; i < v.Circles; i++) { var q = p.Pos - v.Circle(i); float l = q.Length(), r = v.Rad + .3f; if (l < r && l > .01f) p.Pos += q / l * (r - l) + M.RightOf(q / l) * 1.5f * dt; }
            float sp = o.Vel.Length(); if (shoot || sp > .3f) p.Dir = M.Norm(Vector2.Lerp(p.Dir, shoot ? M.Norm(to) : M.Norm(o.Vel), M.Damp(9, dt))); p.Phase += sp * dt * (sp > 3 ? 2.5f : 4.1f); o.Walk = MathF.Min(sp / 1.6f, 1.5f);
            o.Cool -= dt; if (shoot && o.Cool <= 0 && !s.Frozen)
            {
                o.Cool = (s.Level == 3 ? .8f : 1.35f) + s.Rand() * .5f; var from = s.On(p.Pos, 1.4f); s.Show(FxKind.Flash, from + Vector3.Normalize(aim - from) * .7f); s.Audio.Shot(.35f); bool hit = s.Rand() < .62f - d * .012f - (s.Vel.Length() > 4 || s.Car != null ? .18f : 0); var end = aim + (hit ? default : new Vector3(s.Rand() - .5f, s.Rand() * .8f, s.Rand() - .5f) * 3); s.Show(FxKind.Tracer, from, end); if (hit) { if (s.Car != null) { s.Damage(s.Car, 5); s.Harm(2); s.Audio.Ping(); } else s.Harm(8); }
            }
        }
        foreach (var c in Cars.ToArray())
        { // a car that has pulled up lets its crew out
            if (c.Crewed && Vector2.Distance(c.V.Pos, at) < 17 && c.V.Speed < 3 && (s.Car == null || s.Car.Speed < 3) && !s.Inside && c.Sees) { c.Crewed = false; var side = c.V.R * (c.V.S.Wid / 2 + .6f); foreach (float k in s.Level > 1 ? new[] { 1f, -1f } : [1f]) { var q = c.V.Pos + side * k; if (s.Map.Push(q, .3f) != Vector2.Zero) continue; var p = s.People.Extra(q, M.Norm(at - q)); p.Officer = true; p.Top = new(.80f, .92f, .12f); p.Legs = new(.07f, .08f, .13f); p.Style = 6 + s.Rand(3); p.Pause = 0; Officers.Add(new() { P = p, From = c }); } }
            else if (!c.Crewed && s.Car != null && s.Car.Speed > 6 && Vector2.Distance(c.V.Pos, at) > 14) { c.Crewed = true; Officers.RemoveAll(o => o.From == c && o.P.Down <= 0); } // back in and after you
        }
    }
    public (float throttle, float steer) Drive(Car c, float dt, IEnumerable<Vehicle> others)
    {
        var at = s.Focus; float d = Vector2.Distance(c.V.Pos, at); if (!s.Wanted) return (c.V.Speed > 7 ? -.4f : .3f, c.Dr.P != null ? c.Dr.Think(dt, null, others).steer : 0); if (!c.Crewed || s.Inside) return (c.V.Forward > .5f ? -1 : 0, 0); c.Repath -= dt; float tv = s.Car?.Speed ?? s.Vel.Length(); bool near = c.Sees && d < 34;
        if (!near && c.Repath <= 0) { c.Repath = 1.1f + s.Rand() * .5f; if (s.Roads.Go(c.V.Pos, at + (s.Car?.Vel ?? default) * MathF.Min(d / 40, 1.2f), c.V.Speed > 3 ? M.Norm(c.V.Vel) : c.V.F) is { } way) c.Dr.Follow(way); }
        c.Dr.Top = d < 16 ? MathF.Max(s.Car == null ? 0 : 7, tv + 2 + s.Level * 2.5f) : 27 + s.Level * 3.5f; c.Dr.Skill = .95f + s.Level * .12f; if (s.Car == null && d < 13 || s.Car != null && tv < 2 && d < 8) return (c.V.Forward > .5f ? -1 : 0, 0);
        int n = Cars.IndexOf(c); Vector2? straight = near ? at + (s.Car?.Vel ?? default) * M.Clamp(d / 30, 0, .8f) + (s.Car != null ? s.Car.R * ((n % 3 - 1) * 1.6f) : default) : null; return c.Dr.Think(dt, straight, others);
    }
}

public sealed partial class Sim
{
    public Police Police = null!; public Roads Roads = null!; public float Heat, Trouble, Calm; public bool Wanted; public int Level = 1; public float Rand() => (float)rnd.NextDouble(); public int Rand(int n) => rnd.Next(n);
    /// Something that would have the neighbours on the phone.
    public void Offend(float n) { if (!Playing || Frozen) return; if (Duty) { Reprimand(n); return; } Calm = 0; if (Wanted) { Trouble += n; Heat = MathF.Min(1, Heat + n); int l = Trouble > 2.4f ? 3 : Trouble > .9f ? 2 : 1; if (l > Level) { Level = l; Modules.Raise(new WantedChanged(l)); Say(l == 2 ? "More police on the way" : "Every police car in Cradley is on the way"); } return; } Heat += n; if (Heat < 1) return; Heat = 1; Wanted = true; Level = 1; Trouble = 0; Police.Unseen = 0; Police.Spotted = false; Say("The police are after you!"); Modules.Raise(new WantedChanged(1)); }
    public void Busted() { Fine = Math.Min(Cash, 50 * Level); Cash -= Fine; BustedT = 3; Modules.Raise(new Nicked(Fine)); Heat = 0; Wanted = false; if (Race != null) EndRace(); if (Car != null) { Car.Vel = default; Car.Throttle = 0; } }
    void Law(float dt, Func<Vector2, bool>? hidden)
    {
        if (!Playing) { Heat = 0; Wanted = false; Police.Clear(); return; } if (Frozen) return; Calm += dt; Police.Update(dt, hidden); if (!Wanted) { if (Calm > 3) Heat = MathF.Max(0, Heat - dt * .045f); return; }
        if (Police.Seen) Heat = MathF.Min(1, Heat + dt * .4f); else if (Police.Unseen > (Police.Spotted ? 1.5f : 20)) Heat -= dt / (9 + 4 * Level); if (Heat <= 0) { Heat = 0; Wanted = false; Say("You lost them!"); Modules.Raise(new WantedChanged(0)); Coins(Focus, 15 * Level); foreach (var c in Police.Cars) c.Life = 0; }
    }
}

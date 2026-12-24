using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Somebody legging it.
public sealed class Runner { public People.Ped P = null!; public Path? Way; public float D, Puff = 1; public Vector2 Vel; }

/// The police side: shifts, calls on the radio, arrests and promotion.
public sealed partial class Sim
{
    public static readonly (string name, int points)[] Ranks = [("Special", 0), ("Constable", 4), ("Sergeant", 12), ("Inspector", 25), ("Chief Inspector", 45), ("Chief Constable", 75)];
    public bool Duty; public int Points; public float Blame; float callIn; int lastCall = -1; Vehicle? patrol; public int Rank => Array.FindLastIndex(Ranks, r => Points >= r.points); public string RankName => Ranks[Rank].name; public int NextRank => Rank + 1 < Ranks.Length ? Ranks[Rank + 1].points : 0; public int Wage(int basic) => (int)(basic * (1 + .3f * Rank) / 5) * 5;
    public void SignOn()
    {
        if (!Playing || Duty) return; Duty = true; GoStraight(); Blame = 0; Heat = 0; callIn = 5; Ringing = null; Failed = null; var n = Nick; Tidy(n.Kerb); if (Mine is { } m && m != Car && Vector2.Distance(m.Pos, n.Kerb) < 7) { Unpark(m); loose.Remove(m); m.Pos = n.Kerb - M.Fwd(n.KerbYaw) * 7.5f; m.Snap(Map); Park(m); }
        if (patrol != null && patrol != Car) RemoveCar(patrol); patrol = new Vehicle(Tune(Models.Spec(CarKind.Police), Math.Min(3, Rank), Math.Min(3, Rank), Math.Min(3, Rank), Math.Min(3, Rank)), n.Kerb, n.KerbYaw, new(.95f, .96f, .98f)); patrol.Snap(Map); Park(patrol); Say($"On duty, {RankName}. Your car's outside"); Dirty = true;
    }
    public void SignOff() { if (!Duty) return; Duty = false; Ringing = null; if (Job is { Side: true }) QuitJob(); if (patrol != null && patrol != Car && Vector2.Distance(patrol.Pos, Focus) > 40) { RemoveCar(patrol); patrol = null; } Say("Off duty"); Dirty = true; }
    /// Police who cause trouble get told off, and then sent home.
    void Reprimand(float n) { if (Job is { Now.What: Do.Stop or Do.Nab }) n *= .35f; Blame += n * .7f; if (Blame < 1) return; int fine = Math.Min(Cash, 40 + 30 * Rank); Cash -= fine; Points = Math.Max(Ranks[Rank].points, Points - 1); SignOff(); Blame = 0; Say(fine > 0 ? $"Sent home for that, and docked £{fine}" : "Sent home for that"); }
    void Beat(float dt)
    {
        if (Job?.Run is { } run) MoveRunner(run, dt); if (!Duty) return; if (!Playing) { Duty = false; return; } Blame = MathF.Max(0, Blame - dt * .012f); if (Doing != null || Job != null || Ringing != null || Frozen || Race != null) return; if ((callIn -= dt) > 0) return; callIn = 4; Call_();
    }
    /// A spot out on the roads that is a drive away, and nowhere near a school.
    Vector2? Somewhere(float least, float most) { for (int i = 0; i < 60; i++) { var e = Map.Edges[Rand(Map.Edges.Length)]; if (!e.Drivable || e.v <= 0 || e.Len < 25) continue; var p = new Path(e.Pts).Pos(e.Len / 2, out _); float d = Vector2.Distance(p, Focus); if (d < least || d > most || NearSchool(p, 130) || MathF.Abs(p.X) > Map.HX - 90 || MathF.Abs(p.Y) > Map.HZ - 90) continue; if (Roads.Go(Focus, p) is { } w && w.Len < d * 2.6f + 80) return p; } return null; }
    public void Call_(int which = -1)
    {
        int n = Rank >= 2 ? 6 : 5, k = which >= 0 ? which : Rand(n); if (which < 0 && k == lastCall) k = (k + 1) % n; if (which < 0 && Grubbs && Rand(5) < 2) k = 6 + Rand(3); lastCall = k; if (k >= 6 && (GrubbCall(k) || which >= 0)) return; if (k >= 6) k = Rand(n); if (Somewhere(150, 520) is not { } at) return; string street = Map.StreetAt(at, out _); if (street == "") street = "town"; float r = Rank;
        Vector3[] paints = [new(.80f, .12f, .10f), new(.95f, .72f, .08f), new(.12f, .45f, .20f), new(.35f, .12f, .45f)]; var paint = paints[Rand(paints.Length)];
        void Radio(string text, string name, int pay, int points, string after, params Step[] steps) => Ring_("Radio", text, 16, () => Side(name, Wage(pay), after, steps, () => Earn(points), null, paint), () => { });
        switch (k)
        {
            case 0: Radio("Boy racer tearing about near you. Pull him over.", "Boy racer", 80, 2, "He says he was late for his tea.", new Step(Do.Stop, "Pull over the boy racer", at, 17.5f + r, 0, Rand(2) == 0 ? CarKind.Hatch : CarKind.Mini)); break;
            case 1: Radio($"Shoplifter on foot, {street}. Trousers full of bacon.", "Bacon bandit", 75, 2, "Eleven packs. Smoked and unsmoked.", new Step(Do.Go, $"Get to {street}", at, 10), new Step(Do.Nab, "Catch the shoplifter")); break;
            case 2: Radio($"Burglary, {street}. They're loading a van.", "Break-in", 130, 3, "Two tellies, a toaster and somebody's budgie.", new Step(Do.Go, $"Get to {street}", at, 11), new Step(Do.Stop, "Stop the burglars' van", at, 16.5f + r, 0, CarKind.Van)); break;
            case 3: Radio($"Evidence bags all over the road near {street}. Don't ask.", "Dropped evidence", 85, 1, "Nobody needs to know about this.", new Step(Do.Collect, "Pick up the evidence", at, 7.5f, 7)); break;
            case 4: Radio($"Punch-up over a parking space, {street}. Quick as you can.", "Blues and twos", 60, 1, "They'd made friends by the time you got there.", new Step(Do.Go, $"Get to {street}, fast", at, 10)); break;
            default: Radio("Ram raid! They've got a pickup and half a cash machine.", "Ram raid", 240, 4, "The other half's still in the wall.", new Step(Do.Stop, "Stop the ram raiders", at, 20 + r, 0, CarKind.Pickup)); break;
        }
    }
    void Earn(int n) { int was = Rank; Points += n; callIn = 6; if (Rank == was) return; Say($"Promoted to {RankName}!"); Modules.Raise(new Promoted(Rank)); Audio.Beep(1320); if (patrol is { } p) p.S = Tune(Models.Spec(CarKind.Police), Math.Min(3, Rank), Math.Min(3, Rank), Math.Min(3, Rank), Math.Min(3, Rank)); }

    // ---- on foot
    Runner LetRun()
    {
        var (p, d) = RoadAt(Focus + (Car?.F ?? M.Fwd(Yaw)) * 24); if (Map.Push(p, .4f) != Vector2.Zero) p = RoadAt(Focus).at; var q = People.Extra(p, d); q.Pause = 0; q.Top = new(.92f, .32f, .10f); q.Legs = new(.12f, .12f, .16f); q.Officer = false; return new() { P = q };
    }
    void MoveRunner(Runner r, float dt)
    {
        var p = r.P; if (People.Tumble(p, Map, dt)) { r.Vel = default; r.Way = null; p.Speed = 0; return; } p.Fear = 1; p.Threat = Focus; if (Car is { } c && c.Speed > 4) for (int i = 0; i < c.Circles; i++) if (Vector2.Distance(c.Circle(i), p.Pos) < c.Rad + .4f) { People.Knock(p, new(c.Vel.X * .5f, 3, c.Vel.Y * .5f), 3.5f); Show(FxKind.Pow, On(p.Pos, 1.7f), default, 1, "OOF!"); Audio.Thud(.4f); Reprimand(.25f); return; }
        if (r.Way == null || r.D > r.Way.Len - 4) { Path? best = null; float far = 0; for (int i = 0; i < 5; i++) if (Somewhere(60, 260) is { } g && Roads.Go(p.Pos, g) is { Len: > 30 } w) { var ahead = w.Pos(MathF.Min(20, w.Len), out _); float a = Vector2.Distance(ahead, Focus); if (a > far) { far = a; best = w; } } r.Way = best; r.D = 0; if (best == null) return; }
        float gap = Vector2.Distance(p.Pos, Focus); r.Puff = M.Clamp(r.Puff + (gap < 25 ? -dt / 26 : dt / 14), .55f, 1); float run = (gap > 60 ? 2.6f : 5.2f) * (.62f + .38f * r.Puff); r.D += run * dt; var on = r.Way.Pos(MathF.Min(r.D + 1.5f, r.Way.Len), out var dir); var goal = on - M.RightOf(dir) * 2.6f; if (Map.Push(goal, .35f) != Vector2.Zero) goal = on; var to = goal - p.Pos; if (to.Length() > 7) r.D = MathF.Max(0, r.D - run * dt * 1.2f);
        r.Vel += (M.Norm(to) * run - r.Vel) * M.Damp(8, dt); p.Pos += r.Vel * dt; p.Pos += Map.Push(p.Pos, .3f, .5f); foreach (var v in ParkedNear(p.Pos, 8)) for (int i = 0; i < v.Circles; i++) { var q = p.Pos - v.Circle(i); float l = q.Length(), rr = v.Rad + .3f; if (l < rr && l > .01f) p.Pos += q / l * (rr - l) + M.RightOf(q / l) * 1.5f * dt; } p.Speed = r.Vel.Length(); if (p.Speed > .3f) p.Dir = M.Norm(Vector2.Lerp(p.Dir, M.Norm(r.Vel), M.Damp(9, dt))); p.Phase += p.Speed * dt * 2.5f;
    }
    void ChaseOnFoot(Active a, float dt)
    {
        if (a.Run is not { } r) { Fail("They got away"); return; } float gap = Vector2.Distance(Focus, r.P.Pos); a.Far = gap > 130 ? a.Far + dt : 0; if (a.Far > 7) { Fail("They got away"); return; } if (Car != null || gap > 1.6f) return; Show(FxKind.Pow, On(r.P.Pos, 2.2f), default, 1.4f, Duty ? "NICKED!" : "GOTCHA!"); Next();
    }
}

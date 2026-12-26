using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Plays every job from the first word to the pay-out with a computer at the wheel: `--selftest --jobs` (JOB=0..21 for one).
public static class MissionTest
{
    const float dt = 1 / 60f;
    public static void Run(Action<string, bool, string> check, Sim s, int only)
    {
        if (only <= 0)
        {
            check("locals", s.Locals.Count == 6 && s.Locals.All(l => s.Map.SurfaceAt(l.At) != Surf.Road && s.Map.SurfaceAt(l.Kerb) == Surf.Road && !s.NearSchool(l.At)), string.Join(", ", s.Locals.Select(l => $"{l.Name} on {s.Map.StreetAt(l.At, out _)}")));
            int bad = s.Gnomes.Count(q => s.Map.Push(q, .5f) != Vector2.Zero || s.NearSchool(q)); foreach (var q in s.Gnomes) { s.MoveTo(q); s.Update(dt, default, false); } check("golden gnomes", s.Gnomes.Count == Sim.GnomeCount && bad == 0 && s.Found.Count == Sim.GnomeCount && new Settings().Gnomes.Count == 0, $"{s.Found.Count} found of {s.Gnomes.Count}, {bad} stuck in something");
            int have = 0; string tight = ""; for (int i = 0; i < Sim.Jobs.Length; i++) { if (Sim.Jobs[i].Needs is { } k && !s.Owned.Contains(k)) { int price = Sim.DealFor(k).Price; if (have < price) tight += $" {k} costs {price}, {have} earned by then."; have -= price; } have += Sim.Jobs[i].Prize; } check("cars the story needs can be afforded", tight == "", tight == "" ? $"£{have} left at the end from jobs alone" : tight);
            var g = s.Giver; s.MoveTo(g.At + g.Dir * 1.5f); s.Update(dt, new() { Use = true }, false); bool talk = s.Talking == Sim.Jobs[0]; int said = 0; while (s.Talking != null && said++ < 20) s.Hear(); check("talking starts a job", talk && s.Job?.Index == 0, $"{said} lines"); for (int i = 0; i < 60 * 200 && s.Job != null; i++) s.Update(dt, default, false); check("clock runs out", s.Failed is { why: "Out of time" }, s.Failed?.why ?? "still going"); s.Update(dt, new() { Use = true }, false); check("try again", s.Job?.Index == 0 && s.Car != null && s.Failed == null, "back at the start with a car"); s.QuitJob(); check("give up", s.Job == null, "job dropped");
            s.Story = 4; s.Begin(4); check("wrong car is turned away", s.Job == null, s.Toast); s.Story = 0;
        }
        for (int i = 0; i < Sim.Jobs.Length; i++) if (only < 0 || only == i) Play(check, s, i);
    }
    static void Play(Action<string, bool, string> check, Sim s, int i) => Play(check, s, $"job {i + 1}", Sim.Jobs[i], () => { s.Story = i; return s.Giver; }, () => { s.Talk(); while (s.Talking != null) s.Hear(); }, () => s.Story == i + 1);
    public static void Play(Action<string, bool, string> check, Sim s, string label, Job j, Func<Local> who, Action begin, Func<bool> counted)
    {
        string log = ""; bool done = false; float t = 0; int go = 0; for (; go < 3 && !done; go++)
        {
            s.Police.Clear(); s.Wanted = false; s.Heat = 0; s.Hp = 100; s.Failed = null; for (int k = 0; k < 300 && s.Frozen; k++) s.Update(dt, default, false); s.Failed = null; s.Hp = 100; s.Passed = null; var g = who(); if (s.Car != null) { s.Car.Vel = default; s.Unpark(s.Car); s.Car = null; } var v = new Vehicle(Models.Spec(j.Needs ?? CarKind.Sports), g.Kerb, g.KerbYaw, new(1, 0, 0)); v.Snap(s.Map); s.Enter(v); s.MoveTo(g.Kerb); s.Fill(); int cash = s.Cash; begin(); if (s.Job == null) { log += "would not start: " + s.Toast; break; }
            var me = new Driver(s.Car!); float plan = 0, step = 0, near = 0; int was = 0; Vector2 goal = default; var rnd = new Random(go); t = 0; var hide = new List<Vector2>(Sim.Races.SelectMany(r => r.Via)); int hi = go; var fists = new Fighter(s, false); bool foot = false; float slide = 0, still = 0; Vector2 mark = default; int laps = 0; 
            while (s.Job is { } a && t < 480)
            {
                if (s.Job.Now.What is Do.Brawl or Do.Hold or Do.Nab)
                { // on foot, fists up
                    if (s.Car != null) { var cv = s.Car; cv.Vel = default; s.Car = null; s.Pos = cv.Pos + cv.R * 1.6f; s.AddCar(cv.S.Kind, cv.Pos, cv.Yaw, cv.Colour); fists = new Fighter(s, false); } if (s.Aim() is { } fa && Vector2.Distance(fa, s.Pos) > 30) s.MoveTo(fa + M.Norm(s.Pos - fa) * 6); if (s.Job.Now.What == Do.Nab && s.Job.Run is { } run) { s.LookYaw = s.Yaw = M.Yaw(run.P.Pos - s.Pos); if (Vector2.Distance(run.P.Pos, s.Pos) > 12) s.MoveTo(run.P.Pos + M.Norm(s.Pos - run.P.Pos) * 5); s.Update(dt, new() { Move = new(0, 1), Run = true }, false); } else s.Update(dt, fists.Think(dt), false); t += dt; foot = true; continue;
                }
                if (foot) { foot = false; plan = 0; }
                if (s.Car == null) { var nv = new Vehicle(Models.Spec(j.Needs ?? CarKind.Sports), s.Pos, 0, default); nv.Snap(s.Map); s.Enter(nv); s.ResetCar(); me = new Driver(s.Car!); plan = 0; } s.Car!.Hp = MathF.Max(s.Car.Hp, 40); // a person would swap a dying car
                if (a.Step != was) { was = a.Step; plan = step = 0; } step += dt; var n = a.Now; var aim = s.Aim() ?? hide[hi % hide.Count]; if (n.What == Do.Lose && Vector2.Distance(s.Focus, aim) < 30) hi++; float d = Vector2.Distance(s.Focus, aim); Vector2? straight = null; me.Top = 27;
                if ((plan -= dt) <= 0 || Vector2.Distance(goal, aim) > 25) { plan = n.What is Do.Tail or Do.Wreck ? .8f : 4; goal = aim; if (s.Roads.Go(s.Focus, aim, s.Car!.F) is { } w) me.Follow(w); }
                switch (n.What)
                {
                    case Do.Go: if (d < 28) me.Top = 7; if (d < 14) straight = aim; break;
                    case Do.Collect: case Do.Smash: if (d < 26) { straight = aim; me.Top = 11; } break;
                    case Do.Carry: me.Top = 15; me.Skill = .8f; if (d < 34) me.Top = 7; if (d < 14) straight = aim; break;
                    case Do.Boards: if (d < 26) { straight = aim; me.Top = 14; } break;
                    case Do.Flash: { var q = s.SpeedCams.Where(q => q.Cool <= 0).MinBy(q => Vector2.Distance(q.At, s.Focus))!; if (Vector2.Distance(q.Road, s.Focus) > 8) { s.MoveTo(q.Road - q.Dir * 3); s.Car!.Yaw = M.Yaw(q.Dir); s.Car.Vel = q.Dir * 21; } break; }
                    case Do.Beat: me.Skill = 1.1f; me.Top = 32; if (d < 16) straight = aim; break;
                    case Do.Tail: me.Top = M.Clamp(a.Target!.Speed + (d - 38) * .4f, 0, 30); near = MathF.Max(near, d); break;
                    case Do.Wreck: me.Top = 34; me.Skill = 1.2f; if (d < 24) straight = aim + a.Target!.Vel * .25f; break;
                    case Do.Lose: if (step > 45) { foreach (var c in s.Police.Cars) c.V.Pos = new(900, 900); s.Police.Officers.Clear(); } break;
                }
                var (th, st) = me.Think(dt, straight, s.Traffic.Cars.Select(q => q.V).Where(q => q != a.Target && Vector2.Distance(q.Pos, s.Focus) < 50)); if (n.What == Do.Tail && d < 18) th = -.4f; if (n.What == Do.Drift) { if (slide <= 0 && s.Car!.Drift == 0) { var q = s.SpeedCams[laps++ % s.SpeedCams.Count]; s.MoveTo(q.Road - q.Dir * 14); s.Car.Yaw = M.Yaw(q.Dir); s.Car.Vel = q.Dir * 19; slide = 2.6f; } slide -= dt; th = 1; float sw = slide > 1.9f ? 1 : MathF.Sin(slide * 4); st = slide < .5f ? 0 : sw; } bool stuck = n.What != Do.Drift && (me.Idle > 9 || still > 9); if (Vector2.Distance(s.Focus, mark) > 5) { mark = s.Focus; still = 0; } else still += dt; if (stuck) still = 0; if (stuck) { s.ResetCar(); me = new Driver(s.Car!); plan = 0; }
                s.Update(dt, new() { Move = new(st, th), Boost = n.What is Do.Wreck or Do.Beat && d > 30, Hand = n.What == Do.Drift && slide > .5f && s.Car.Speed > 8 }, false); t += dt;
            }
            done = s.Passed is { } p && p.title == j.Name && counted() && s.Cash >= cash; if (!done) { log += $"[{(s.Failed is { } f ? f.why : $"unfinished at step {was}, {s.Job?.Now.Text ?? s.Toast}")} after {t:0} s] "; s.QuitJob(); }
        }
        check($"{label}, {j.Name}", done, done ? $"done in {t:0} s on go {go}, £{j.Prize} {log}" : log);
    }
}

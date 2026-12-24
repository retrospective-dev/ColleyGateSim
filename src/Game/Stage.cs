using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Sets up the action for `--shot x.png --scene drift|race|chase|shoot|boom|nicked`, so that it can be looked at without playing.
public sealed partial class App
{
    string? stage; Driver? stagehand; bool staged; int stageGoal, stageGoalCar; float stageHp = 100;
    void Stage(float t, float e, ref Controls c)
    {
        if (stage == null) return; var s = sim; s.FirstPerson = false; void Car(CarKind k) { if (s.Car != null) return; var v = new Vehicle(Models.Specs[(int)k], s.Pos, 0, new(.92f, .16f, .12f)); v.Snap(s.Map); s.Enter(v); s.ResetCar(); }
        switch (stage)
        {
            case "drift": Car(CarKind.Sports); s.LookPitch = -.16f; if (!staged) { staged = true; s.Car!.Vel = s.Car.F * 17; } c = new() { Move = new(t < .5f ? .1f : t < .8f ? .8f : -.25f, 1), Hand = t is > .5f and < .8f }; break;
            case "race": Car(CarKind.Sports); if (!staged) { staged = true; var st = s.Starts[1]; s.MoveTo(st.at); s.Fill(); s.BeginRace(st); stagehand = new Driver(s.Car!) { Top = 28 }; stagehand.Follow(st.path); } if (s.Race is { Count: <= 0 }) { var (th, sr) = stagehand!.Think(1 / 60f, null, s.Race.Rivals.Select(q => q.V)); c = new() { Move = new(sr, th) }; } break;
            case "chase": Car(CarKind.Hatch); if (!staged) { staged = true; s.Offend(1.1f); s.Offend(1); stagehand = new Driver(s.Car!) { Top = 17 }; } if (stagehand!.P == null || stagehand.D > stagehand.P.Len - 25) { if (s.Roads.Go(s.Car!.Pos, Sim.Races[stageGoal++ % 4].Via[1], s.Car.F) is { } w) stagehand.Follow(w); } { var (th, sr) = stagehand.Think(1 / 60f, null, s.Traffic.Cars.Select(q => q.V)); c = new() { Move = new(sr, th) }; if (s.Police.Cars.Count > 0 && t > e - .1f) { var n = s.Police.Cars.MinBy(q => Vector2.Distance(q.V.Pos, s.Focus))!; s.LookYaw = M.Yaw(n.V.Pos - s.Focus); } } break;
            case "shoot": case "boom": s.Held = stage == "boom" ? Gun.Shotgun : Gun.Smg; if (!staged && t > .3f) { staged = true; var f = M.Fwd(s.LookYaw); for (int i = 0; i < 3; i++) s.People.All.Add(s.People.Extra(s.Pos + f * (6 + i * 2) + M.Right(s.LookYaw) * (i - 1) * 1.3f, -f)); s.PlaceVehicle(90000, CarKind.Hatch, new(.2f, .5f, .9f), s.Pos + f * 13 + M.Right(s.LookYaw) * 3, s.LookYaw + 1); } c = new() { Aim = true, Fire = stage == "shoot" && t > e - .5f }; if (stage == "boom" && staged && t > e - .32f) { stage = "aim"; s.Explode(s.ParkedNear(s.Pos, 20).First(v => v.Id == 90000)); } break;
            case "phone": if (!staged) { staged = true; s.Cash = 700; s.Owned.Add(CarKind.Mini); s.Broken.Add(CarKind.Mini); var b = s.Booths[0]; s.MoveTo(b.At + b.Out * 1.1f); s.Calling = b; Phone(0, 0, false, false); pick = stageGoalCar; Preview(); } break;
            case "booth": if (!staged) { staged = true; var b = s.Booths[0]; s.MoveTo(b.At + b.Out * 1.2f); s.LookYaw = M.Yaw(-b.Out) + .5f; } break;
            case "lineup": if (!staged) { staged = true; var f = M.Fwd(s.LookYaw); var r = M.Right(s.LookYaw); int n = 0; foreach (var q in Sim.Deals.Skip(stageGoalCar).Take(7)) { var v = new Vehicle(Models.Spec(q.Kind), s.Pos + f * 9 + r * (n * 3.1f - 9.3f), s.LookYaw + 2.6f, q.Paint); s.PlaceVehicle(91000 + n, q.Kind, q.Paint, v.Pos, v.Yaw); if (stageHp < 100) s.ParkedNear(v.Pos, 3).First(z => z.Id == 91000 + n).Hp = stageHp; n++; } } break;
            case "faces": if (!staged) { staged = true; var f = M.Fwd(s.LookYaw); var r = M.Right(s.LookYaw); for (int i = 0; i < 7; i++) { var p = s.People.Extra(s.Pos + f * 3.2f + r * (i * .95f - 2.85f), -f); p.Style = i; if (i == 2) p.Talk = true; if (i == 4) { p.Fear = 9; } s.People.All.Add(p); } } break;
            case "leap": if (!staged) { staged = true; s.Yaw = s.LookYaw; } c = new() { Move = new(0, 1), Run = true, Jump = t > e - .45f && t < e - .35f }; break;
            case "tumble": if (!staged) { staged = true; var f = M.Fwd(s.LookYaw); for (int i = 0; i < 3; i++) s.People.All.Add(s.People.Extra(s.Pos + f * 4 + M.Right(s.LookYaw) * (i - 1) * 1.6f, -f)); } if (t > e - .5f && stageGoal++ == 0) foreach (var p in s.People.All.Where(q => q.Pause > 1e8f && Vector2.Distance(q.Pos, s.Pos) < 7)) People.Knock(p, new(1, 6, 2), 4); break;
            case "police": if (!staged) { staged = true; s.Offend(1.1f); s.Offend(1); var f = M.Fwd(s.LookYaw); var r = M.Right(s.LookYaw); var v = new Vehicle(Models.Specs[(int)CarKind.Police], s.Pos + f * 9 + r * 1.5f, s.LookYaw + 2.2f, new(.95f, .96f, .98f)); v.Snap(s.Map); var pc = new Police.Car(v) { Crewed = false }; s.Police.Cars.Add(pc); for (int i = 0; i < 2; i++) { var p = s.People.Extra(s.Pos + f * 8 + r * (i * 6 - 2.5f), -f); p.Officer = true; p.Top = new(.80f, .92f, .12f); p.Legs = new(.07f, .08f, .13f); p.Style = 6; p.Pause = 0; s.Police.Officers.Add(new() { P = p, From = pc }); } } break; case "aim": c = new() { Aim = true }; break; case "nicked": if (!staged) { staged = true; s.Cash = 180; s.Offend(1.1f); s.Offend(1); } if (s.Police.Officers.Count > 0) s.LookYaw = M.Yaw(s.Police.Officers[0].P.Pos - s.Pos); break;
        }
    }
}

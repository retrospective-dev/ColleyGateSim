using System.Diagnostics;
using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Headless checks of the simulation: `ColleyGate --selftest`.
public static class SelfTest
{
    static int fails; static void Check(string n, bool ok, string d) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {n}: {d}"); if (!ok) fails++; }
    public static int Run(bool engineOnly = false)
    {
        EngineTest.Run(Check); if (engineOnly) { Console.WriteLine(fails == 0 ? "ALL PASSED" : $"{fails} FAILED"); return fails == 0 ? 0 : 1; }
        var sw = Stopwatch.StartNew(); var s = new Sim(new Font(false)); Console.WriteLine($"loaded in {sw.ElapsedMilliseconds} ms"); var map = s.Map; const float dt = 1 / 60f;
        Check("surfaces", Enum.GetValues<Surf>().Length == App.MapColours.Length && map.Surface.Max() < App.MapColours.Length, $"{App.MapColours.Length} types");
        Check("start", map.StreetAt(s.Pos, out _) is "Windmill Hill" or "Colley Gate" && map.SurfaceAt(s.Pos) == Surf.Pave, $"{map.StreetAt(s.Pos, out _)}, {map.SurfaceAt(s.Pos)}"); Check("car waiting", s.Usable() != null || s.ParkedNear(s.Pos).Any(v => Vector2.Distance(v.Pos, s.Pos) < 12), "within 12 m");
        // player cannot walk through any building
        var r = new Random(1); int inside = 0; var home = s.Pos; for (int k = 0; k < 40; k++) { s.Pos = home; s.LookYaw = (float)r.NextDouble() * M.Tau; for (int i = 0; i < 240; i++) s.Update(dt, new() { Move = new(0, 1), Run = true }, false); foreach (var b in map.J.buildings) if (Inside(b.p, s.Pos)) inside++; } Check("walls are solid", inside == 0, $"{inside}/40 runs ended inside a building"); s.Pos = home;
        // flat-out acceleration, braking and cornering for each vehicle, on a synthetic straight along the A458
        Vector2 flatAt = default; float fg = 9; foreach (var e in map.Edges) if (e.Drivable) { float q = map.Gradient(e.Pts[0]).Length(); if (q < fg && MathF.Abs(e.Pts[0].X) < 1000 && MathF.Abs(e.Pts[0].Y) < 1000 && map.Push(e.Pts[0], 3) == Vector2.Zero && map.SurfaceAt(e.Pts[0]) == Surf.Road) { fg = q; flatAt = e.Pts[0]; } }
        foreach (var spec in Models.Specs)
        {
            var v = new Vehicle(spec, flatAt, 0, default); var flat = map; float t60 = -1, d = 0; var p0 = v.Pos; for (int i = 0; i < 120 * 40 && t60 < 0; i++) { v.Pos = p0; v.Drive(flat, 1 / 120f, 1, 0, false, 0); d += v.Speed / 120; if (v.Speed > 26.8f) t60 = i / 120f; } float top = v.Speed; float stop = 0; int g = 0; while (v.Speed > .1f && g++ < 2400) { v.Pos = p0; v.Drive(flat, 1 / 120f, v.Forward > .5f ? -1 : 0, 0, false, 0); stop += v.Speed / 120; }
            bool bus = spec.Kind == CarKind.Bus; Check(spec.Name, (bus ? top > 15 : t60 is > 5 and < 25) && stop is > 10 and < 75 && float.IsFinite(v.Yaw), $"0-60 {(t60 < 0 ? "n/a" : $"{t60:0.0} s")}, reached {top * 2.237f:0} mph, stops in {stop:0} m");
        }
        var c = new Vehicle(Models.Specs[0], flatAt, 0, default); float yaw0 = 0, turned = 0; for (int i = 0; i < 120 * 6; i++) { c.Pos = flatAt; c.Drive(map, 1 / 120f, c.Forward < 6 ? .6f : 0, 1, false, 0); turned += M.Wrap(c.Yaw - yaw0); yaw0 = c.Yaw; } Check("steers right", turned > 1.5f, $"{turned * 57.3f:0} deg in 6 s"); for (int i = 0; i < 120 * 3; i++) { c.Pos = flatAt; c.Drive(map, 1 / 120f, 0, 0, true, 0); } Check("holds on handbrake", c.Speed < .05f, $"{c.Speed:0.00} m/s");
        // two minutes of traffic around the high street
        var tr = s.Traffic; float dist = 0, worst = 0; int overlaps = 0, samples = 0, offroad = 0; sw.Restart(); for (int i = 0; i < 60 * 120; i++) { s.Update(dt, default, false); if (i % 30 != 0) continue; for (int a = 0; a < tr.Cars.Count; a++) { var A = tr.Cars[a]; dist += A.Speed * .5f; worst = MathF.Max(worst, A.Wait); samples++; if (map.SurfaceAt(A.V.Pos) != Surf.Road && MathF.Abs(A.V.Pos.X) < map.HX - 5 && MathF.Abs(A.V.Pos.Y) < map.HZ - 5) offroad++; for (int b = a + 1; b < tr.Cars.Count; b++) if (Vector2.Distance(A.V.Pos, tr.Cars[b].V.Pos) < 1.7f) { var B = tr.Cars[b]; if (overlaps++ % 20 == 0) Console.WriteLine($"     overlap t{i / 60} {A.V.Pos} {A.V.S.Kind} sw{A.Sw:0.0}/{A.SwT} D{A.D:0}/{A.Cur.Len:0} e{A.Lane.Edge}{A.Lane.Fwd} v{A.Speed:0.0} | {B.V.S.Kind} sw{B.Sw:0.0}/{B.SwT} D{B.D:0}/{B.Cur.Len:0} e{B.Lane.Edge}{B.Lane.Fwd} v{B.Speed:0.0}"); } } }
        float avg = dist / (samples * .5f); Check("traffic flows", avg > 3.0f, $"{tr.Cars.Count} cars, mean {avg * 2.237f:0.0} mph, longest wait {worst:0} s, {tr.Completed} junctions passed"); Check("traffic stays on road", offroad < samples * .01f, $"{offroad}/{samples}"); Check("cars don't overlap", overlaps < samples * .004f, $"{overlaps}/{samples}"); foreach (var w in tr.Cars.OrderByDescending(q => q.Wait).Take(3)) Console.WriteLine($"     waiting {w.Wait:0}s at {w.V.Pos} on {map.Edges[w.Lane.Edge].n} rank {map.Edges[w.Lane.Edge].Rank} left {w.Lane.Len - w.D:0.0}/{w.Lane.Len:0.0} blocked {w.Blocked} onConn {w.Cur != w.Lane} signal {s.World.SignalNodes.Contains(w.Lane.To)} hold {w.Holding}"); int road = s.People.All.Count(p => map.SurfaceAt(p.Pos) == Surf.Road); Check("people keep to pavements", road <= s.People.All.Count / 5, $"{road}/{s.People.All.Count} in the road"); Console.WriteLine($"sim cost {sw.ElapsedMilliseconds / 7200f:0.00} ms/frame");
        // drive the player's car into things at speed
        var car = s.ParkedNear(s.Pos).OrderBy(v => Vector2.Distance(v.Pos, s.Pos)).First(); s.Enter(car); int bad = 0; for (int i = 0; i < 60 * 45; i++) { s.Update(dt, new() { Move = new(MathF.Sin(i * .011f), 1) }, false); if (i % 400 == 399) s.ResetCar(); if (!float.IsFinite(car.Pos.X + car.Yaw + car.Y) || MathF.Abs(car.Y - map.Ground(car.Pos)) > 1.2f) bad++; } foreach (var b in map.J.buildings) if (Inside(b.p, car.Pos)) bad++; Check("crash driving is stable", bad == 0, $"{bad} bad frames in 45 s"); s.Car!.Vel = default; s.ResetCar(); Check("can get out", s.Exit() && s.Car == null, s.Toast);
        var audio = s.Audio; audio.EngineVol = .55f; audio.Rpm = 3000; audio.Load = .7f; var buf = new short[Audio.Rate * 2]; audio.Mix(buf); int peak = buf.Max(x => Math.Abs((int)x)), clip = buf.Count(x => Math.Abs((int)x) > 29900); Check("audio synth", peak > 1500 && clip < 100, $"peak {peak}, clipped {clip}");
        Console.WriteLine(fails == 0 ? "ALL PASSED" : $"{fails} FAILED"); return fails == 0 ? 0 : 1;
    }
    static bool Inside(float[][] p, Vector2 q) { bool o = false; for (int i = 0, k = p.Length - 1; i < p.Length; k = i++) if (p[i][1] > q.Y != p[k][1] > q.Y && q.X < (p[k][0] - p[i][0]) * (q.Y - p[i][1]) / (p[k][1] - p[i][1]) + p[i][0]) o = !o; return o; }
}

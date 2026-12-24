using System.Numerics;
using Phyrexian;
using B = ColleyGate.Game.Motion.B;
namespace ColleyGate.Game;

/// Checks that people move properly and that closed buildings cost nothing.
public static class FigureTest
{
    public static void Run(Action<string, bool, string> check)
    {
        var m = new Matrix4x4[Motion.Bones]; Vector3 At(B b, Vector3 rest) => Vector3.Transform(rest, m[(int)b]); Vector3 J(B b) => At(b, Motion.Rest[(int)b]);
        foreach (var (name, speed) in new[] { ("walk", 1.4f), ("run", 5.6f) })
        {
            float run = Motion.RunAt(speed), slip = 0, sink = 0, gap = 0, jump = 0, bent = 0; string who = ""; const float dt = 1 / 240f; float ph = 0, z = 0; var last = new Vector3[Motion.Bones]; Vector3? toe = null; bool was = false; int n = 0;
            for (int i = 0; i < 240 * 4; i++)
            {
                Motion.Pose(new Stance { Phase = ph, Walk = 1, Run = run, Time = i * dt }, m); var (_, _, tilt, down) = Motion.Step(ph / M.Tau, run); var sole = new Vector3(-Motion.HipX, 0, tilt < 0 ? -.115f : .055f); var p = At(B.FootL, sole) + new Vector3(0, 0, z); bool roll = tilt < 0;
                if (down && toe is { } q && was == roll) { slip = MathF.Max(slip, MathF.Abs(p.Z - q.Z) / dt); n++; } if (down) sink = MathF.Max(sink, MathF.Abs(p.Y)); toe = down ? p : null; was = roll;
                for (int k = 0; k < Motion.Bones; k++) { var j = J((B)k); float v = i > 0 ? Vector3.Distance(j, last[k]) / dt : 0; if (v > jump) { jump = v; who = $"{(B)k} at {ph / M.Tau % 1:0.00}"; } last[k] = j; }
                foreach (var (a, b) in new[] { (B.Pelvis, B.Spine), (B.Spine, B.Chest), (B.Chest, B.Neck), (B.Neck, B.Head), (B.ArmL, B.ForeL), (B.ForeL, B.HandL), (B.ArmR, B.ForeR), (B.LegL, B.ShinL), (B.ShinL, B.FootL), (B.LegR, B.ShinR), (B.ShinR, B.FootR) }) gap = MathF.Max(gap, Vector3.Distance(At(a, Motion.Rest[(int)b]), J(b)));
                foreach (var h in new[] { B.LegL, B.LegR }) { var d = Vector3.Normalize(J(h + 2) - J(h)); var knee = J(h + 1) - J(h); bent = MathF.Max(bent, (knee - d * Vector3.Dot(knee, d)).Z); } float ds = speed * dt; z -= ds; ph += ds * Motion.Rate(run);
            }
            check($"{name}: planted foot stays put", slip < .06f && sink < .012f && n > 300, $"slides {slip * 100:0.0} cm/s at {speed} m/s, {sink * 1000:0} mm off the ground"); check($"{name}: joints hold together", gap < .004f && bent < .004f, $"{gap * 1000:0.0} mm apart, knee {bent * 1000:0.0} mm backwards"); check($"{name}: moves smoothly", jump < 12 && m.All(q => float.IsFinite(q.M11 + q.M42)), $"fastest joint {jump:0.0} m/s ({who})");
        }
        float worst = 0; var a0 = new Matrix4x4[Motion.Bones]; for (int i = 0; i <= 100; i++) { Motion.Pose(new Stance { Phase = 2, Walk = i / 100f, Time = 3 }, m); if (i > 0) for (int k = 0; k < Motion.Bones; k++) worst = MathF.Max(worst, Vector3.Distance(Vector3.Transform(Motion.Rest[k], m[k]), Vector3.Transform(Motion.Rest[k], a0[k]))); m.CopyTo(a0, 0); } check("stopping is a smooth blend", worst < .02f, $"{worst * 1000:0.0} mm at most between steps of 1%");
        var bad = new List<string>(); var tris = new int[3]; for (int l = 0; l < 3; l++) { var all = Enumerable.Range(0, Figures.Outfits).Select(o => ($"body {o}", Figures.Body(o, l))).Concat(Enumerable.Range(0, Figures.Hairs).Select(h => ($"hair {h}", Figures.Hair(h, l)))).Append(("head", Figures.Head(l))).ToList(); foreach (var (n, b) in all) if (b.V.Any(v => !float.IsFinite(v.P.X + v.P.Y + v.P.Z + v.N.X) || MathF.Abs(v.N.Length() - 1) > .01f || v.P.Y is < -.02f or > 2f) || b.S.Any(s => s.A >= Motion.Bones || s.B >= Motion.Bones || s.Palette > 5) || b.V.Count != b.S.Count) bad.Add($"{n} lod {l}"); tris[l] = all[0].Item2.Tris + all[3].Item2.Tris + all[^1].Item2.Tris; }
        check("figures are well formed", bad.Count == 0 && tris[0] > 8000 && tris[2] < 2500, bad.Count > 0 ? string.Join(", ", bad) : $"{tris[0]}, {tris[1]} and {tris[2]} triangles by distance");
    }
    /// Walks along the street, then opens and shuts one door.
    public static void Doors(Action<string, bool, string> check, Sim s)
    {
        s.MoveTo(s.Start); int shown = 0, made = 0; for (int i = 0; i < 60 * 20; i++) { s.Update(1 / 60f, new() { Move = new(0, 1) }, false); if (s.In != null) made++; if (s.Showing != null) shown++; } check("closed buildings have no inside", shown == 0 && made == 0, $"{shown} frames with an interior in 20 s of walking past shops");
        var d = s.World.AllDoors.OrderBy(q => Vector2.Distance(q.At, s.Start)).First(q => q.Door.Kind == Hole.Door); s.MoveTo(d.At + d.Out * 1.0f); bool before = s.Showing == null; s.Update(1 / 60f, new() { Use = true }, false); for (int i = 0; i < 40; i++) s.Update(1 / 60f, default, false); bool open = s.Showing != null; if (s.DoorAt() != null) s.UseDoor(); for (int i = 0; i < 90; i++) s.Update(1 / 60f, default, false); check("opening the door shows it, shutting it hides it", before && open && s.Showing == null, $"before {(before ? "hidden" : "shown")}, open {(open ? "shown" : "hidden")}, shut {(s.Showing == null ? "hidden" : "shown")}"); s.MoveTo(s.Start);
    }
}

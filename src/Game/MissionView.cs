using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Conversations, markers and the to-do list for jobs.
public sealed partial class App
{
    static readonly Vector3 Pink = new(1f, .22f, .55f);
    void JobMarks()
    {
        var s = sim; void Pad(Vector2 p, float r) { float k = r + .2f * MathF.Sin(time * 3); padM.Add(Matrix4x4.CreateScale(k, 3, k) * Matrix4x4.CreateRotationY(time * .5f) * Matrix4x4.CreateTranslation(s.Map.On(p, .12f)), new(1.1f, .12f, .45f, 0)); }
        for (int i = 0; i < s.Gnomes.Count; i++) if (!s.Found.Contains(i) && Vector2.DistanceSquared(s.Gnomes[i], s.Focus) < 110 * 110) junkM[9].Add(Matrix4x4.CreateRotationY(time * 1.2f) * Matrix4x4.CreateTranslation(s.On(s.Gnomes[i], .05f)), new(1, 1, 1, 0));
        if (s.Job == null) { if (s.Talking == null && s.Race == null && !s.Duty && !s.Opening && Vector2.Distance(s.Giver.At, s.Focus) < 200) Pad(s.Giver.At, 1.5f); return; }
        var a = s.Job; if (a.Now.What is Do.Go or Do.Beat && Vector2.Distance(a.Goal, s.Focus) < 260) { Pad(a.Goal, 5); if (a.Now.What == Do.Beat && a.Way is { Len: > 12 } w) { w.Pos(w.Len - 2, out var d); ArchAt(a.Goal, d, Pink); } }
        foreach (var p in a.Things) if (Vector2.DistanceSquared(p, s.Focus) < 220 * 220) junkM[a.Now.Item].Add(Matrix4x4.CreateScale(1.7f) * Matrix4x4.CreateRotationY(time * 2) * Matrix4x4.CreateTranslation(s.On(p, .25f + .12f * MathF.Sin(time * 3 + p.X))), new(1, 1, 1, 0));
    }
    void TalkCamera()
    { // over the shoulder of whoever is listening
        var l = sim.Giver; var f = l.Body.Dir = sim.Car == null ? M.Norm(sim.Pos - l.At) : l.Dir; var r = M.RightOf(f); float g = sim.Map.Ground(l.At); var p = l.At + f * 1.75f + r * .75f; if (sim.Map.Push(p, .2f) != Vector2.Zero) p = l.At + f * 1.6f; eye = new(p.X, MathF.Max(g, sim.Map.Ground(p)) + 1.62f, p.Y); var at = new Vector3(l.At.X, g + 1.48f * l.Body.Scale, l.At.Y) - new Vector3(r.X, 0, r.Y) * -.10f; rend.SetCamera(eye, Matrix4x4.CreateLookAt(eye, at, Vector3.UnitY), .95f); camDist = 0;
    }
    void TalkHud(float W, float H)
    {
        var j = sim.Talking!; float w = MathF.Min(900, W - 80), x = W / 2 - w / 2, y = H - 220; ui.Brush(x, y, w, 150, Panel); float nw = ui.BrushWidth(sim.Giver.Name, 38) + 50; ui.Brush(x + 26, y - 34, nw, 54, Gold); ui.BrushText(sim.Giver.Name, x + 26 + nw / 2, y - 30, 38, M.Hex(0xfdf6e3), .5f); float sz = 30; string t = j.Lines[Math.Min(sim.Line, j.Lines.Length - 1)]; while (ui.BrushWidth(t, sz) > w - 70 && sz > 16) sz -= 1; ui.BrushText(t, x + 36, y + 46 - (sz - 30) / 2, sz, Ink);
        ui.Text(sim.Line < j.Lines.Length - 1 ? Prompt.Or("E  Next     Esc  Not now", "A  Next     B  Not now") : $"{Prompt.Or("E", "A")}  Do it for £{(sim.Speaker != null ? j.Prize : sim.PrizeOf(sim.NextJob)):n0}     {Prompt.Or("Esc", "B")}  Not now", x + w - 30, y + 112, 17, Dim, 1); Outline(j.Name, W / 2, 44, 60, M.Hex(0xffd21f));
    }
    void JobHud(float W, float H)
    {
        var s = sim; if (s.Job == null && s.Race == null && s.Failed == null && !s.Duty)
        {
            var g = s.Giver; float d = Vector2.Distance(g.At, s.Focus); if (!s.Inside && !s.Opening && d < 90 && Project(s.On(g.At, 2.35f + .08f * MathF.Sin(time * 4)), W, H) is { } p) Outline("!", p.X, p.Y - 40, M.Lerp(72, 34, M.Smooth(5, 70, d)), M.Hex(0xff4fa0)); if (s.JobHere() != null) Hint(W, H - (s.Car != null ? 130 : 0), Prompt.Or("E", "X"), $"Talk to {g.Name}");
        }
        if (s.Race == null && s.Job == null && !s.Duty && !s.Opening && !s.Inside) foreach (var h in s.Hosts) { float d = Vector2.Distance(h.L.At, s.Focus); if (d < 90 && Project(s.On(h.L.At, 2.35f + .08f * MathF.Sin(time * 4 + 1)), W, H) is { } hp) Outline("!", hp.X, hp.Y - 40, M.Lerp(66, 30, M.Smooth(5, 70, d)), M.Hex(0xffb81f)); }
        if (s.Failed is { } f && !s.Frozen) { float w = 620; ui.Brush(W / 2 - w / 2, H * .28f, w, 200, Panel); ui.BrushText("Job failed", W / 2, H * .28f + 10, 64, Gold, .5f); ui.BrushText(f.why, W / 2, H * .28f + 88, 30, Ink, .5f); ui.Text(Prompt.Or("E  Try again     Backspace  Leave it", "X  Try again     B  Leave it"), W / 2, H * .28f + 146, 18, Dim, .5f); }
        if (s.Passed is { } q) { float a = M.Clamp((5 - q.t) * 2, 0, 1); Outline(s.Duty ? "RESULT!" : "JOB DONE!", W / 2, H * .20f, 100 + 40 * MathF.Exp(-q.t * 8), M.Hex(0xffd21f, a)); if (q.prize > 0) Outline($"+£{q.prize}", W / 2, H * .20f + 110, 60, M.Hex(0x8cf07a, a)); string line = q.after; Outline(line, W / 2, H * .20f + 182, 26, M.Hex(0xffffff, a)); }
        if (s.Job is not { } j) return; var n = j.Now; float y = 22; Outline(n.Text, 30, y, 38, M.Hex(0xffffff), 0); y += 48; string count = n.What switch { Do.Collect => $"{j.Got} of {n.N}", Do.Smash => $"{j.Got} of {n.N}", Do.Brawl => $"{j.Got} of {Math.Max(n.N, j.Foes.Count)} down", Do.Go or Do.Beat => $"{Vector2.Distance(j.Goal, s.Focus):0} m", Do.Tail => j.Near > .3f ? "Too close!" : j.Far > 0 ? "Catch up!" : $"{Vector2.Distance(j.Target?.Pos ?? s.Focus, s.Focus):0} m behind", Do.Stop => j.Pinned > .1f ? "Hold them there!" : $"{Vector2.Distance(j.Target?.Pos ?? s.Focus, s.Focus):0} m ahead", Do.Nab => j.Run is { } rn ? Vector2.Distance(rn.P.Pos, s.Focus) < 14 && s.Car != null ? "Get out and grab them" : $"{Vector2.Distance(rn.P.Pos, s.Focus):0} m away" : "", _ => "" }; if (count != "") { Outline(count, 32, y, 32, j.Near > .3f || j.Far > 0 ? M.Hex(0xff5a3a) : M.Hex(0xff9fcc), 0); y += 42; }
        if (n.What is Do.Wreck or Do.Stop && j.Target is { } t) { Bar(34, y + 6, 220, 13, n.What == Do.Stop ? (t.Hp - 45) / 55 : t.Hp / 100, M.Hex(0xff4fa0)); y += 32; } if (j.Clock > 0) { Outline(Clock(j.Clock)[..^1], 32, y, 40, j.Clock < 10 && time * 4 % 1 < .5f ? M.Hex(0xff3a2a) : M.Hex(0xffd21f), 0); y += 48; } ui.Text(Prompt.Or("Backspace to give up", "Hold D-pad down to give up"), 34, y + 4, 14, M.Hex(0xffffff, .8f));
        if (j.Step == 0 && j.Banner > 0) Outline(j.Job.Name, W / 2, H * .20f, 84, M.Hex(0xffd21f, M.Clamp(j.Banner * 2, 0, 1)));
        if (j.Target is { Wreck: false } v && n.What is Do.Tail or Do.Wreck or Do.Beat or Do.Stop && Project(new(j.Target!.Pos.X, j.Target.Y + j.Target.S.Tall + .7f, j.Target.Pos.Y), W, H) is { } vp) Outline("V", vp.X, vp.Y - 34, 40, M.Hex(0xff4fa0));
    }
}

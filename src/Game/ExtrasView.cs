using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Billboards, speed cameras, the taxi, the Pit and the achievements page.
public sealed partial class App
{
    InstancedMesh[] hoardM = []; InstancedMesh? camM; bool feats;
    void ExtraMeshes()
    {
        if (hoardM.Length == 0)
        {
            hoardM = Sim.Slogans.Select((t, i) =>
            {
                var b = new MeshBuilder(); uint post = M.Hex(0x4a4f58), back = M.Hex(i % 2 == 0 ? 0xe9dfc8 : 0xd8d2c4), ink = M.Hex(0x23262c), gold = M.Hex(0xb08a3a); foreach (int k in new[] { -1, 1 }) b.Box(new(k * .72f, .64f, 0), Vector2.UnitX, .05f, .64f, .05f, post, Mat.Plain, true); b.Box(new(0, 1.85f, 0), Vector2.UnitX, 1.05f, .62f, .05f, back, Mat.Plain, true); b.Box(new(0, 2.38f, 0), Vector2.UnitX, 1.05f, .10f, .055f, gold, Mat.Plain, true);
                foreach (int z in new[] { -1, 1 })
                {
                    var r = new Vector3(z, 0, 0); float o = z * .056f; font.World(b, "SLICK HOMES", new(0, 2.38f, z * .061f), r, .15f, M.Hex(0xfdf6e3)); var words = t.Split(' '); int half = 0, sum = 0; if (t.Length > 18) { while (sum < t.Length / 2) sum += words[half++].Length + 1; } string[] lines = half == 0 ? [t] : [string.Join(' ', words[..half]), string.Join(' ', words[half..])]; for (int q = 0; q < lines.Length; q++) { float s = MathF.Min(.26f, .26f * 1.35f / font.Width(lines[q], .26f)); font.World(b, lines[q], new(z * -.28f, 1.98f - q * .28f, o), r, s, ink); }
                    for (int f = 0; f < 3; f++) { float x = z * (.55f + f * .17f), h = .30f + .16f * f; b.Box(new(x, 1.30f + h / 2, z * .052f), Vector2.UnitX, .07f, h / 2, .006f, M.Hex(0x9aa4b0), Mat.Plain, true); for (int w = 0; w < 3; w++) b.Box(new(x, 1.36f + w * .12f, z * .060f), Vector2.UnitX, .035f, .025f, .004f, M.Hex(0xf6e7a0), Mat.Plain, true); }
                }
                return new InstancedMesh(b);
            }).ToArray();
            var c = new MeshBuilder(); c.Box(new(0, 1.1f, 0), Vector2.UnitX, .07f, 1.1f, .07f, M.Hex(0x50555e), Mat.Plain, true); c.Box(new(0, 2.45f, 0), Vector2.UnitX, .22f, .32f, .30f, M.Hex(0xf6c81e), Mat.Plain, true); foreach (int z in new[] { -1, 1 }) { c.Box(new(-.07f, 2.52f, z * .305f), Vector2.UnitX, .075f, .075f, .01f, M.Hex(0x15171c), Mat.Plain, true); c.Box(new(.09f, 2.52f, z * .305f), Vector2.UnitX, .05f, .10f, .01f, M.Hex(0xe8f2f6), Mat.Plain, true); for (int i = 0; i < 3; i++) c.Box(new(0, 2.20f + i * .06f, z * .305f), Vector2.UnitX, .20f, .014f, .008f, M.Hex(0xb8201c), Mat.Plain, true); } camM = new(c);
        }
        foreach (var m in hoardM) m.Items.Clear(); camM!.Items.Clear(); if (!sim.Playing) return; var s = sim;
        foreach (var h in s.Hoardings) if (!h.Down && Near(h.At, 200)) hoardM[h.Text].Add(Matrix4x4.CreateRotationY(-M.Yaw(h.Out)) * Matrix4x4.CreateTranslation(s.On(h.At, 0)), new(1, 1, 1, 0));
        foreach (var q in s.SpeedCams) if (Near(q.At, 220)) { camM.Add(Matrix4x4.CreateRotationY(-M.Yaw(q.Dir)) * Matrix4x4.CreateTranslation(s.On(q.At, 0)), new(1, 1, 1, 0)); if (q.Flash > .38f) s.Show(FxKind.Flash, s.On(q.At, 2.5f), default, 4); }
        void Stood(People.Ped p, Vector2 at, bool wave) => Figure(at, s.Map.Ground(at), M.Yaw(M.Norm(s.Focus - at)), p.Phase + time * 2, 0, p.Scale, p.Skin, p.Top, p.Legs, p.Hair, false, p.Style, new() { Seed = p.Seed + .01f, Up = wave });
        if (s.Rider is { } r && Near(s.RiderAt, 160)) Stood(r, s.RiderAt, true);
        if (s.Job is { Now: { What: Do.Collect, Item: 10 } } a) for (int i = 0; i < a.Things.Count; i++) if (Near(a.Things[i], 200) && s.Locals.Count > 0) { var p = s.Locals[(i + (int)MathF.Abs(a.Things[i].X)) % s.Locals.Count].Body; Stood(p, a.Things[i], true); }
        if (Near(s.Pit.At, 200) && !s.Duty && s.Job == null) { float k = 2.2f + .15f * MathF.Sin(time * 3); padM.Add(Matrix4x4.CreateScale(k, .9f, k) * Matrix4x4.CreateRotationY(time * .5f) * Matrix4x4.CreateTranslation(s.Map.On(s.Pit.At, .12f)), new(1.2f, .25f, .08f, 0)); }
    }
    IEnumerable<InstancedMesh> ExtraMovers() => camM == null ? [] : hoardM.Append(camM);

    void ExtraHud(float W, float H)
    {
        var s = sim; if (!s.Playing) return; if (s.AtPit) Hint(W, H, Prompt.Or("E", "X"), $"Fight in the Pit. Your best is round {s.Count("Pit rounds"):0} of 10");
        if (Near(s.Pit.At, 70) && s.Job == null && Project(s.On(s.Pit.At, 2.4f), W, H) is { } pp) Outline("THE PIT", pp.X, pp.Y - 30, 34, M.Hex(0xff8a3a));
        if (s.Cabbing) { Outline("TAXI", W - 26, H - 330, 40, M.Hex(0xffd21f), 1); Outline($"{s.Fares} in a row", W - 26, H - 286, 24, M.Hex(0xffffff), 1); }
        if (s.Job is { } j) { if (j.Now.What == Do.Carry) { Outline(j.Load > .7f ? "Steady" : j.Load > .45f ? "Careful!" : "It's going everywhere!", 32, 178, 24, M.Hex(0xffffff), 0); Bar(34, 212, 220, 13, (j.Load - .25f) / .75f, j.Load > .5f ? M.Hex(0x8cf07a) : M.Hex(0xff5a3a)); } if (j.Now.What == Do.Hold) { Outline($"{MathF.Max(0, j.Left):0} s", 32, 72, 40, M.Hex(0xffd21f), 0); if (j.Far > 0) Outline("Get back there!", 32, 120, 26, M.Hex(0xff5a3a), 0); } }
        if (s.Boast is { } b) { float a = M.Clamp((5 - b.t) * 2, 0, 1) * M.Clamp(b.t * 4, 0, 1), w = MathF.Max(420, ui.BrushWidth(b.f.Name, 34) + 120), x = W / 2 - w / 2, y = H - 262; ui.Brush(x, y, w, 84, M.Hex(0x231a2c, .94f * a)); ui.Enso(x + 44, y + 42, 24, 1, M.Hex(0xffd21f, a), true); ui.BrushText("!", x + 44, y + 16, 40, M.Hex(0x231a2c, a), .5f); ui.BrushText(b.f.Name, x + 84, y + 10, 34, M.Hex(0xffd21f, a)); ui.Text(b.f.How, x + 86, y + 52, 17, M.Hex(0xfdf6e3, a)); }
    }
    void MapExtras(Func<Vector2, Vector2> P)
    {
        void Dot(Vector2 at, float r, uint c) { var q = P(at); ui.Enso(q.X, q.Y, r + 2, 1, M.Hex(0x23202a), true); ui.Enso(q.X, q.Y, r, 1, c, true); } foreach (var h in sim.Hoardings) if (!h.Down) { var q = P(h.At); ui.Rect(q.X - 5, q.Y - 4, 10, 8, M.Hex(0x23202a)); ui.Rect(q.X - 4, q.Y - 3, 8, 6, M.Hex(0xe9dfc8)); } for (int i = 0; i < sim.SpeedCams.Count; i++) Dot(sim.SpeedCams[i].At, 4, sim.Count("Camera " + i) >= 60 ? M.Hex(0x35c24a) : sim.Count("Camera " + i) >= 45 ? M.Hex(0xffa02a) : M.Hex(0xf6e21e)); Dot(sim.Pit.At, 7, M.Hex(0xe5501c)); var p = P(sim.Pit.At); ui.Text("The Pit", p.X + 10, p.Y - 9, 15, M.Hex(0xa8300c));
    }
    /// The whole list, two columns, over the menu.
    void FeatPage(float W, float H)
    {
        var all = Sim.AllFeats; float w = MathF.Min(1180, W - 40), h = MathF.Min(860, H - 30), x = W / 2 - w / 2, y = H / 2 - h / 2; ui.Rect(0, 0, W, H, M.Hex(0x15101a, .45f)); ui.Brush(x, y, w, h, M.Hex(0xf6ecd4, .985f)); ui.BrushText("Achievements", x + 34, y + 12, 58, Gold); ui.Text($"{sim.Feats.Count} of {all.Length}", x + w - 40, y + 36, 24, Ink, 1);
        int rows = (all.Length + 1) / 2; float rh = (h - 140) / rows; for (int i = 0; i < all.Length; i++) { var f = all[i]; bool got = sim.Feats.Contains(f.Name); float cx = x + 34 + i / rows * (w / 2 - 14), cy = y + 88 + i % rows * rh; ui.Enso(cx + 11, cy + rh * .42f, 9, 1, got ? M.Hex(0x2f9c46) : M.Hex(0xc8bda2), true); ui.Text(f.Name, cx + 32, cy + 1, 18, got ? Ink : Dim); ui.Text(f.How, cx + 32, cy + 20, 14, Dim); if (!got) { float v = MathF.Min(f.Have(sim), f.Need); ui.Text(f.Need == 1 ? "" : f.Need > 9000 ? $"{v / f.Need:P0}" : $"{v:n0} / {f.Need:n0}", cx + w / 2 - 74, cy + 6, 15, Dim, 1); } } ui.Text(Prompt.Or("Enter or Esc to go back", "B to go back"), W / 2, y + h - 32, 16, Dim, .5f);
    }
}

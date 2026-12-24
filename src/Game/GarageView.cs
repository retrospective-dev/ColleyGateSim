using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// The phone box screen, the boxes themselves, and everything that bounces down the road when you hit it.
public sealed partial class App
{
    InstancedMesh[] junkM = []; Vehicle? preview; int pick, phoneN; float phoneT; Booth? phoneAt; struct Tumble { public Vector3 At, Vel, Col; public float Age, Yaw; public int Kind; } readonly List<Tumble> tumbles = new();
    /// 0 crate, 1 wheelie bin, 2 cone, 3 coin, 4 bumper, 5 panel, 6 phone box.
    static MeshBuilder JunkMesh(int k)
    {
        if (k == 9) { var g = JunkMesh(7); for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; v.C = M.Hex(v.N.Y > .35f ? 0xffe680 : 0xffc21f); g.V[i] = v; } return g; }
        var b = new MeshBuilder(); uint w = ~0u, dark = M.Hex(0x1c1d22), red = M.Hex(0xd8201c), glass = M.Hex(0xcdeaf2); void Bx(float x, float y, float z, float hx, float hy, float hz, uint c, Mat m = Mat.Solid) => b.Box(new(x, y, z), Vector2.UnitX, hx, hy, hz, c, m, true);
        switch (k)
        {
            case 0: uint wood = M.Hex(0xb9773a), slat = M.Hex(0xe0a55c); Bx(0, .34f, 0, .31f, .31f, .31f, wood); foreach (float y in new[] { .10f, .34f, .58f }) Bx(0, y, 0, .345f, .075f, .345f, slat); foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) Bx(i * .32f, .34f, j * .32f, .045f, .34f, .045f, wood); break;
            case 1: b.Cylinder(new(0, .10f, 0), new(0, .92f, 0), .30f, .40f, 4, w, Mat.Plain); Bx(0, .97f, -.01f, .33f, .045f, .36f, dark); Bx(0, .90f, .33f, .27f, .03f, .06f, dark); foreach (int i in new[] { -1, 1 }) b.Cylinder(new(i * .20f, .11f, .25f), new(i * .28f, .11f, .25f), .11f, .11f, 10, dark, Mat.Solid); break;
            case 2: Bx(0, .03f, 0, .23f, .03f, .23f, M.Hex(0xff6a14)); b.Cylinder(new(0, .06f, 0), new(0, .28f, 0), .17f, .115f, 12, M.Hex(0xff6a14), Mat.Solid, false); b.Cylinder(new(0, .28f, 0), new(0, .46f, 0), .115f, .072f, 12, M.Hex(0xffffff), Mat.Solid, false); b.Cylinder(new(0, .46f, 0), new(0, .66f, 0), .072f, .025f, 12, M.Hex(0xff6a14), Mat.Solid); break;
            case 3: b.Cylinder(new(0, 0, -.025f), new(0, 0, .025f), .15f, .15f, 14, M.Hex(0xffc81f), Mat.Solid); b.Cylinder(new(0, 0, -.035f), new(0, 0, .035f), .095f, .095f, 14, M.Hex(0xffe680), Mat.Solid); break;
            case 4: b.Blob(default, new(.72f, .11f, .13f), 2, M.Hex(0xcfd4da), Mat.Solid); break;
            case 5: b.Box(default, Vector2.UnitX, .42f, .035f, .34f, w, Mat.Paint, true); break;
            case 7: // a garden gnome
                b.Cylinder(new(0, 0, 0), new(0, .34f, 0), .20f, .15f, 12, M.Hex(0x2a62c8), Mat.Solid); b.Cylinder(new(0, .10f, 0), new(0, .14f, 0), .205f, .20f, 12, dark, Mat.Solid, false); b.Blob(new(0, .42f, 0), new(.12f, .11f, .12f), 2, M.Hex(0xf0b090), Mat.Solid); b.Blob(new(0, .33f, -.09f), new(.11f, .15f, .08f), 2, M.Hex(0xfaf6ec), Mat.Solid); b.Blob(new(0, .42f, -.12f), new(.035f, .03f, .035f), 1, M.Hex(0xe88a70), Mat.Solid); b.Cylinder(new(0, .47f, 0), new(0, .86f, .03f), .145f, .004f, 12, M.Hex(0xe0281c), Mat.Solid); foreach (int i in new[] { -1, 1 }) { b.Blob(new(i * .045f, .455f, -.108f), new(.016f, .02f, .01f), 1, dark, Mat.Solid); b.Blob(new(i * .09f, .02f, -.08f), new(.07f, .05f, .11f), 1, dark, Mat.Solid); b.Blob(new(i * .19f, .22f, -.04f), new(.05f, .09f, .05f), 1, M.Hex(0x2a62c8), Mat.Solid); } break;
            case 8: // a doorstep of milk
                Bx(0, .10f, 0, .26f, .10f, .20f, M.Hex(0x2f6fd0)); for (int i = 0; i < 6; i++) { var q = new Vector3((i % 3 - 1) * .16f, .18f, (i / 3 - .5f) * .18f); b.Cylinder(q, q + new Vector3(0, .24f, 0), .07f, .045f, 8, M.Hex(0xffffff), Mat.Solid, false); b.Cylinder(q + new Vector3(0, .24f, 0), q + new Vector3(0, .28f, 0), .052f, .052f, 8, M.Hex(0xe8462c), Mat.Solid); } break;
            default:
                Bx(0, .06f, 0, .48f, .06f, .48f, dark); Bx(0, .22f, 0, .45f, .10f, .45f, red); foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) Bx(i * .41f, 1.15f, j * .41f, .05f, .95f, .05f, red); Bx(0, 1.18f, 0, .39f, .88f, .39f, glass); Bx(0, 2.13f, 0, .47f, .13f, .47f, red); b.Blob(new(0, 2.26f, 0), new(.44f, .15f, .44f), 3, red, Mat.Solid);
                for (int s = 0; s < 4; s++) { var u = s % 2 == 0 ? Vector2.UnitX : Vector2.UnitY; var o = s switch { 0 => new Vector3(0, 0, -1), 1 => new(1, 0, 0), 2 => new(0, 0, 1), _ => new(-1, 0, 0) }; for (int i = 1; i < 6; i++) b.Box(o * .40f + new Vector3(0, .38f + i * .28f, 0), u, .38f, .014f, .012f, red, Mat.Solid, true); foreach (float q in new[] { -.13f, .13f }) b.Box(o * .40f + new Vector3(u.X * q, 1.18f, u.Y * q), u, .013f, .86f, .012f, red, Mat.Solid, true); b.Box(o * .475f + new Vector3(0, 2.13f, 0), u, .34f, .065f, .006f, M.Hex(0xfffbe6), Mat.Solid, true); for (int i = 0; i < 9; i++) b.Box(o * .484f + new Vector3(u.X, 0, u.Y) * (-.27f + i * .0675f) + new Vector3(0, 2.13f, 0), u, .018f, .034f, .004f, dark, Mat.Solid, true); } break;
        }
        return b;
    }
    void JunkFx(float dt)
    {
        if (junkM.Length == 0) junkM = Enumerable.Range(0, 10).Select(k => new InstancedMesh(JunkMesh(k))).ToArray(); foreach (var m in junkM) m.Items.Clear(); var s = sim; var fe = new Vector2(eye.X, eye.Z); static Vector4 Bin(float yaw) => ((int)MathF.Abs(yaw * 100) % 3) switch { 0 => new(.10f, .42f, .20f, 0), 1 => new(.20f, .22f, .26f, 0), _ => new(.45f, .26f, .12f, 0) };
        if (s.Playing) { foreach (var j in s.Junks) if (j.Gone <= 0 && Near(j.At, 100)) junkM[j.Kind].Add(Matrix4x4.CreateRotationY(-j.Yaw) * Matrix4x4.CreateTranslation(s.On(j.At, 0)), Bin(j.Yaw)); foreach (var b in s.Booths) if (Near(b.At, 220)) junkM[6].Add(Matrix4x4.CreateRotationY(-M.Yaw(b.Out)) * Matrix4x4.CreateTranslation(s.On(b.At, 0)), new(1, 1, 1, 0)); }
        foreach (var q in s.Bits) if (tumbles.Count < 90) tumbles.Add(new() { At = q.At, Vel = q.Vel, Col = q.Col, Kind = q.Kind, Yaw = tumbles.Count * 1.7f }); s.Bits.Clear(); var me = new Vector3(s.Focus.X, s.Y + 1, s.Focus.Y);
        for (int i = tumbles.Count - 1; i >= 0; i--)
        { // everything spins, bounces twice or so and shrinks away; coins fly to whoever earned them
            var q = tumbles[i]; q.Age += dt; bool coin = q.Kind == 3; if (q.Age > (coin ? 1.1f : 3.2f) || coin && q.Age > .4f && Vector3.DistanceSquared(q.At, me) < 1) { tumbles.RemoveAt(i); continue; } if (coin && q.Age > .35f) q.Vel = Vector3.Lerp(q.Vel, Vector3.Normalize(me - q.At + new Vector3(.001f)) * (14 + (s.Car?.Speed ?? 0) * 1.4f), M.Damp(12, dt)); else q.Vel.Y -= 14 * dt; q.At += q.Vel * dt;
            float g = s.Map.Ground(new(q.At.X, q.At.Z)) + (coin ? .15f : .22f); if (q.At.Y < g) { q.At.Y = g; q.Vel = new(q.Vel.X * .55f, MathF.Abs(q.Vel.Y) > 1.2f ? MathF.Abs(q.Vel.Y) * .42f : 0, q.Vel.Z * .55f); } tumbles[i] = q; float turn = q.Yaw + q.Age * 9 * MathF.Exp(-q.Age * .55f), size = M.Smooth(coin ? 1.1f : 3.2f, coin ? 1.0f : 2.6f, q.Age); var mid = q.Kind < 3 ? new Vector3(0, -.40f, 0) : default;
            junkM[q.Kind].Add(Matrix4x4.CreateTranslation(mid) * Matrix4x4.CreateScale(size) * Matrix4x4.CreateFromYawPitchRoll(turn, coin ? 0 : turn * 1.3f, coin ? 0 : turn * .6f) * Matrix4x4.CreateTranslation(q.At + (q.Kind < 3 ? new Vector3(0, .15f, 0) : default)), q.Kind == 1 ? Bin(q.Col.X) : new(q.Col, 0));
        }
    }

    // ---- on the phone
    void Preview()
    {
        var b = sim.Calling!; var d = Sim.Deals[pick]; preview = new Vehicle(Models.Spec(d.Kind), b.Drop, b.DropYaw, sim.PaintOf(d.Kind)); if (sim.Owned.Contains(d.Kind)) sim.Refit(preview); preview.Snap(sim.Map); preview.Squash = -.10f; phoneN++; phoneT = 0; if (sim.Broken.Contains(d.Kind)) preview.Hp = 20;
    }
    void Phone(int side, int spray, bool go, bool back, bool swap = false)
    {
        if (sim.Calling is not { } b) return; if (phoneAt != b || preview == null) { phoneAt = b; pick = Math.Max(0, Array.FindIndex(Sim.Deals, d => d.Kind == sim.Mine?.S.Kind)); Preview(); return; } int n = Sim.Deals.Length;
        if (side != 0) { pick = (pick + side + n) % n; Preview(); sim.Audio.Click(); } var deal = Sim.Deals[pick]; bool mine = sim.Owned.Contains(deal.Kind) && !sim.Broken.Contains(deal.Kind); if (swap) { if (mine) { if (tuning) { tuning = false; styling = true; } else if (styling) styling = false; else tuning = true; } else sim.Say(sim.Owned.Contains(deal.Kind) ? "Fix it before you upgrade it" : "Buy it before you upgrade it"); sim.Audio.Click(); } if (!mine) tuning = styling = false; if (styling) { if (back) HangUp(); else StyleKeys(spray, go); return; } if (tuning) { if (back) HangUp(); else PartsKeys(spray, go); return; } if (spray != 0) { sim.Spray[deal.Kind] = (sim.Spray.GetValueOrDefault(deal.Kind) + spray + Sim.Sprays.Length) % Sim.Sprays.Length; preview!.Colour = sim.PaintOf(deal.Kind); sim.Audio.Click(); }
        if (go && sim.Call(deal, b) == Sim.Ring.Ok) { HangUp(); Keep(); } else if (back) HangUp();
    }
    void HangUp() { tuning = styling = false; sim.Calling = null; phoneAt = null; preview = null; camDist = 0; sim.LookYaw = sim.Mine is { } v && Vector2.Distance(v.Pos, sim.Pos) < 30 ? M.Yaw(v.Pos - sim.Pos) : sim.LookYaw; }
    void PhoneCamera(Booth b, float dt)
    {
        if (preview == null) Phone(0, 0, false, false); phoneT += dt; var v = preview!; v.Squash = -.10f * MathF.Exp(-phoneT * 4) * MathF.Cos(phoneT * 16); float a = -.62f + .42f * MathF.Sin(time * .45f), l = v.S.Len, dist = l * .92f + 2.3f + MathF.Max(0, v.S.Tall - 1.6f); var f = v.F; var r = v.R; var o = f * MathF.Cos(a) - r * MathF.Sin(a) * 1.15f; if (Vector2.Dot(o, -b.Out) > 0) o -= b.Out * (Vector2.Dot(o, b.Out) - .35f); o = M.Norm(o);
        var at = new Vector3(v.Pos.X, v.Y + v.S.Tall * .42f, v.Pos.Y); eye = at + new Vector3(o.X * dist, 1.0f + v.S.Tall * .25f, o.Y * dist); eye.Y = MathF.Max(eye.Y, sim.Map.Ground(new(eye.X, eye.Z)) + .7f); var look = at - eye; var side = Vector3.Normalize(Vector3.Cross(look, Vector3.UnitY)); rend.SetCamera(eye, Matrix4x4.CreateLookAt(eye, at - side * l * .30f, Vector3.UnitY), .95f);
    }
    void PhoneHud(float W, float H)
    {
        if (preview == null) return; var d = Sim.Deals[pick]; var s = sim; var k = s.Owned.Contains(d.Kind) ? s.Tuned(d.Kind) : Models.Spec(d.Kind); var (what, cost) = s.Quote(d); bool own = s.Owned.Contains(d.Kind); float x = 60, y = H / 2 - 220; ui.Brush(x - 26, y - 24, 470, 452, Panel); ui.BrushText(d.Name, x, y - 14, 58, Gold); if (tuning) PartsHud(d, x, y); else if (styling) StyleHud(d, x, y); else { ui.Text(k.Name + (own ? s.Broken.Contains(d.Kind) ? "   Wrecked" : "   Yours" : ""), x + 2, y + 56, 19, Dim); ui.Text(d.Blurb, x + 2, y + 84, 17, Ink);
        float acc = MathF.Min(k.MaxForce * 1.9f, k.Power * 1.9f / 14) / k.Mass; (string, float)[] stats = [("Speed", (k.Top - 15) / 63), ("Pull", (acc - 1.0f) / 14), ("Grip", (k.Grip - .55f) / .65f), ("Tough", MathF.Min(1, k.Tough * MathF.Pow(k.Mass / 1200, .6f) / 3.0f)), ("Off road", .15f + .85f * k.Dirt)]; for (int i = 0; i < stats.Length; i++) { ui.BrushText(stats[i].Item1, x + 2, y + 122 + i * 38, 26, Ink); Bar(x + 130, y + 132 + i * 38, 270, 14, MathF.Max(.04f, stats[i].Item2), i % 2 == 0 ? M.Hex(0x22c7e8) : M.Hex(0xffb81f)); }
        string act = what switch { "Buy" => $"Buy it for £{cost}", "Repair" => cost > 0 ? $"Fix it for £{cost}" : "Fix it, no charge", "Win it" => $"Win every race   {s.Won.Count} of {Sim.Races.Length}", _ => "Bring it round" }; bool can = what != "Win it" && s.Cash >= cost; ui.Brush(x - 8, y + 326, 430, 56, can ? Gold : M.Hex(0x8a7c70)); ui.BrushText(act, x + 206, y + 331, 34, M.Hex(0xfdf6e3), .5f); ui.Text(own && !s.Broken.Contains(d.Kind) ? Prompt.Or("Enter to choose    Tab for upgrades    E to hang up", "A to choose    X for upgrades    B to hang up") : Prompt.Or("Enter to choose    E to hang up", "A to choose    B to hang up"), x + 206, y + 392, 16, Dim, .5f); }
        Outline($"£{s.Cash}", W - 26, 22, 40, M.Hex(0x8cf07a), 1); Outline($"<   {pick + 1} of {Sim.Deals.Length}   >", W * .66f, H - 96, 36, M.Hex(0xffffff)); ui.Text("", 0, 0, 1, Ink); Outline(tuning || styling ? "Left and right for cars, up and down for parts" : "Left and right for cars, up and down for paint", W * .66f, H - 52, 22, M.Hex(0xffd21f)); float cw = 34, cx = W * .66f - Sim.Sprays.Length * cw / 2; int cur = s.Spray.GetValueOrDefault(d.Kind); for (int i = 0; i < Sim.Sprays.Length; i++) { var c = i == 0 ? d.Paint : Sim.Sprays[i]; ui.Enso(cx + i * cw + cw / 2, H - 124, i == cur ? 15 : 11, 1, i == cur ? M.Hex(0xffffff) : M.Hex(0x15101a), true); ui.Enso(cx + i * cw + cw / 2, H - 124, i == cur ? 11 : 8.5f, 1, M.Rgba(c.X, c.Y, c.Z), true); }
        if (s.ToastT > 0) { float a = M.Clamp(s.ToastT * 2, 0, 1), w = ui.BrushWidth(s.Toast, 27) + 60; ui.Brush(W * .66f - w / 2, 34, w, 52, M.Hex(0xf4e8cc, .95f * a)); ui.BrushText(s.Toast, W * .66f, 38, 27, M.Hex(0x2b1a1c, a), .5f); }
    }
}

using System.Numerics;
using Bostin;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace ColleyGate.Game;

/// What the action looks like: tracers, smoke, explosions, comic words, race gates, and the parts of the HUD that go with them.
public sealed partial class App
{
    struct Puff { public Vector3 At, Vel, Col; public float Age, Life, Size, Grow, Drag; public bool Glow; } struct Word { public Vector3 At; public string S; public float Age, Size; public uint Col; } struct Line { public Vector3 A, B; public float Age; }
    readonly List<Puff> puffs = new(); readonly List<Word> words = new(); readonly List<Line> tracers = new(); InstancedMesh puffM = null!, glowM = null!, tracerM = null!, archM = null!, padM = null!, crateM = null!; InstancedMesh[] gunM = null!; float tyreT, engineT, nitroT; int puffN;
    void ActionMeshes()
    {
        uint w = ~0u, dark = M.Hex(0x23262c), steel = M.Hex(0x565c66), wood = M.Hex(0x8a5128); InstancedMesh Make(Action<MeshBuilder> f) { var b = new MeshBuilder(); f(b); return new(b); }
        puffM = Make(b => b.Blob(default, new(1), 3, M.Rgba(1, 1, 1, .3f), Mat.Plain, .07f, 3)); glowM = Make(b => b.Blob(default, new(1), 3, w, Mat.Glow, .08f, 5)); tracerM = Make(b => b.Box(new(0, 0, -.5f), Vector2.UnitX, .5f, .5f, .5f, w, Mat.Glow, true));
        archM = Make(b => { foreach (int s in new[] { -1, 1 }) { b.Box(new(s, 2.2f, 0), Vector2.UnitX, .028f, 2.2f, .16f, w, Mat.Plain, true); b.Box(new(s, .2f, 0), Vector2.UnitX, .06f, .2f, .36f, dark, Mat.Plain, true); } for (int i = 0; i < 12; i++) for (int j = 0; j < 2; j++) b.Box(new(-1 + (i + .5f) / 6, 4.25f + j * .42f, 0), Vector2.UnitX, 1 / 12f, .21f, .12f, (i + j) % 2 == 0 ? w : dark, Mat.Plain, true); });
        padM = Make(b => { const int n = 40; for (int i = 0; i < n; i++) { float a = i * M.Tau / n, c = a + M.Tau / n * .72f; Vector3 P(float t, float r, float y) => new(MathF.Cos(t) * r, y, MathF.Sin(t) * r); b.Quad(P(c, .86f, 0), P(c, 1, 0), P(a, 1, 0), P(a, .86f, 0), w, Mat.Glow); if (i % 2 == 0) { b.Quad(P(a, 1, 0), P(c, 1, 0), P(c, 1, .30f), P(a, 1, .30f), w, Mat.Glow); b.Quad(P(c, 1, 0), P(a, 1, 0), P(a, 1, .30f), P(c, 1, .30f), w, Mat.Glow); } } });
        crateM = Make(b => { b.Box(default, Vector2.UnitX, .27f, .20f, .27f, w, Mat.Plain, true); foreach (float y in new[] { -.17f, .17f }) b.Box(new(0, y, 0), Vector2.UnitX, .29f, .035f, .29f, dark, Mat.Plain, true); b.Box(new(0, 0, 0), Vector2.UnitX, .075f, .11f, .285f, M.Hex(0xfdf6e3), Mat.Plain, true); });
        // guns lie along the arm: barrel down -y, grip towards +z
        void G(MeshBuilder b, float y0, float y1, float x, float z0, float z1, uint c) => b.Box(new(0, (y0 + y1) / 2, (z0 + z1) / 2), Vector2.UnitX, x, MathF.Abs(y1 - y0) / 2, MathF.Abs(z1 - z0) / 2, c, Mat.Plain, true);
        gunM = [Make(b => { G(b, .02f, -.20f, .022f, -.075f, -.02f, steel); G(b, .04f, -.02f, .02f, -.03f, .10f, dark); G(b, -.20f, -.215f, .012f, -.06f, -.035f, dark); }),
            Make(b => { G(b, .02f, -.62f, .020f, -.075f, -.035f, steel); G(b, -.12f, -.50f, .024f, -.04f, .005f, wood); G(b, .34f, .0f, .024f, -.06f, .04f, wood); G(b, .05f, -.03f, .018f, 0, .10f, dark); }),
            Make(b => { G(b, .16f, -.24f, .028f, -.085f, -.005f, dark); G(b, -.24f, -.38f, .014f, -.06f, -.03f, steel); G(b, .05f, -.01f, .02f, 0, .10f, dark); G(b, -.08f, -.13f, .018f, 0, .20f, steel); G(b, .34f, .16f, .012f, -.05f, -.02f, steel); }),
            Make(b => { b.Cylinder(new(0, -.02f, .14f), new(0, -.02f, -.12f), .018f, .020f, 8, wood, Mat.Solid); b.Cylinder(new(0, -.02f, -.12f), new(0, -.02f, -.62f), .022f, .048f, 8, M.Hex(0xc89a5c), Mat.Solid); })];
    }
    IEnumerable<InstancedMesh> ActionMovers() => gunM == null ? [] : gunM.Append(archM).Append(crateM).Concat(junkM); IEnumerable<InstancedMesh> ActionGlow() => gunM == null ? [] : [puffM, glowM, tracerM, padM];
    void Smoke(Vector3 at, Vector3 vel, float size, float life, Vector3 col, float grow = 2.2f, bool glow = false) { if (puffs.Count > 420) puffs.RemoveAt(0); puffN++; puffs.Add(new() { At = at, Vel = vel, Size = size * (.75f + puffN * 37 % 11 / 20f), Life = life * (.8f + puffN * 53 % 13 / 30f), Col = col, Grow = grow, Glow = glow, Drag = 1.6f }); }
    float J(int k) => (puffN * k % 23) / 11.5f - 1;
    void ActionFx(float dt)
    {
        if (gunM == null) ActionMeshes(); foreach (var m in ActionMovers().Concat(ActionGlow())) m.Items.Clear(); var s = sim; s.Eye = Free == null ? eye : default; if (paused) dt = 0;
        foreach (var f in s.Fxs) switch (f.Kind)
            {
                case FxKind.Tracer: tracers.Add(new() { A = f.At, B = f.To }); break;
                case FxKind.Flash: Smoke(f.At, default, .13f * f.Size, .06f, new(1.6f, 1.25f, .5f), 1.4f, true); break;
                case FxKind.Spark: for (int i = 0; i < 6; i++) { shardN++; float a = shardN * 2.4f; shards.Add(new() { At = f.At, Vel = f.To * 2.4f + new Vector3(MathF.Cos(a), 1.2f, MathF.Sin(a)) * 2 * f.Size, Life = .22f + .1f * (shardN % 3), Kind = shardN }); } Smoke(f.At, f.To * .6f + Vector3.UnitY * .3f, .06f, .35f, new(.72f, .68f, .62f)); break;
                case FxKind.Pow: words.Add(new() { At = f.At, S = f.Text, Size = f.Size, Col = f.Size > 1.5f ? M.Hex(0xff5a1c) : words.Count % 2 == 0 ? M.Hex(0xffd21f) : M.Hex(0x27d3e6) }); break;
                case FxKind.Cash: words.Add(new() { At = f.At, S = f.Text, Size = .7f, Col = M.Hex(0x8cf07a) }); break;
                case FxKind.Boom: for (int i = 0; i < 12; i++) { puffN += 3; var d = Vector3.Normalize(new Vector3(J(7), .5f + .5f * J(5), J(11)) + new Vector3(.01f)); Smoke(f.At + d * .5f, d * 9 * f.Size, .75f * f.Size, .42f, i % 3 == 0 ? new(1.2f, .75f, .10f) : new(1.1f, .22f, .02f), 1.9f, true); Smoke(f.At + d * .9f, d * 5 + Vector3.UnitY * 2.5f, .9f * f.Size, 1.9f, new Vector3(.20f, .17f, .17f) * (1 + .3f * J(3)), 1.8f); } for (int i = 0; i < 30; i++) { shardN++; float a = shardN * 2.4f; shards.Add(new() { At = f.At, Vel = new Vector3(MathF.Cos(a), 1.1f, MathF.Sin(a)) * (4 + shardN * 7 % 6), Life = .9f, Kind = shardN * 3 }); } break;
            }
        s.Fxs.Clear();
        void Tyres(Vehicle v, bool mine) { if (v.Slip < .5f || v.Speed < 4 || v.Air) return; var surf = s.Map.SurfaceAt(v.Pos); var c = surf is Surf.Grass or Surf.Wood or Surf.Field ? new Vector3(.52f, .40f, .24f) : new Vector3(.93f, .94f, .98f); foreach (int q in new[] { -1, 1 }) { var p = v.Pos - v.F * v.S.Base / 2 + v.R * q * (v.S.Wid / 2 - .1f); Smoke(new(p.X, v.Y + .16f, p.Y), new Vector3(v.Vel.X, 0, v.Vel.Y) * .16f + new Vector3(J(7) * .7f, .7f, J(5) * .7f), mine ? .21f : .18f, .7f, c, 2.0f); } }
        if (dt > 0 && (tyreT -= dt) <= 0) { tyreT = .038f; if (s.Car != null) Tyres(s.Car, true); if (s.Race != null) foreach (var q in s.Race.Rivals) Tyres(q.V, false); foreach (var q in s.Police.Cars) Tyres(q.V, false); }
        if (dt > 0 && (engineT -= dt) <= 0)
        {
            engineT = .09f; void Sick(Vehicle v) { if (v.Hp > 45 && !v.Wreck || Vector3.DistanceSquared(new(v.Pos.X, v.Y, v.Pos.Y), eye) > 120 * 120) return; var p = v.Pos + v.F * v.S.Len * .36f; float bad = v.Wreck ? 0 : v.Hp; Smoke(new(p.X, v.Y + .95f, p.Y), new(J(7) * .3f, 1.5f, J(5) * .3f), .22f, 1.3f, bad < 22 ? new(.13f, .12f, .12f) : new(.62f, .62f, .64f), 2.6f); if (bad < 10) Smoke(new(p.X, v.Y + .9f, p.Y), new(J(3) * .4f, 1.8f, J(11) * .4f), .22f, .35f, new(1.2f, .35f, .03f), .5f, true); }
            if (s.Car != null) Sick(s.Car); foreach (var (v, t) in s.Wrecks) if (t > 6) Sick(v); foreach (var t in s.Traffic.Cars) Sick(t.V); foreach (var q in s.Police.Cars) Sick(q.V);
        }
        if (dt > 0 && (nitroT -= dt) <= 0) { nitroT = .02f; void Flame(Vehicle v) { if (!v.Boosting) return; foreach (int q in new[] { -1, 1 }) { var p = v.Pos - v.F * (v.S.Len / 2 + .1f) + v.R * q * v.S.Wid * .25f; Smoke(new(p.X, v.Y + .32f, p.Y), new Vector3(v.Vel.X, 0, v.Vel.Y) * .72f, .15f, .12f, new(.08f, .55f, 1.5f), .3f, true); } } if (s.Car != null) Flame(s.Car); if (s.Race != null) foreach (var q in s.Race.Rivals) Flame(q.V); }
        for (int i = puffs.Count - 1; i >= 0; i--) { var p = puffs[i]; p.Age += dt; if (p.Age >= p.Life) { puffs.RemoveAt(i); continue; } p.At += p.Vel * dt; p.Vel *= MathF.Exp(-p.Drag * dt); puffs[i] = p; float t = p.Age / p.Life, k = p.Size * (1 + p.Grow * MathF.Sqrt(t)) * M.Smooth(1, .55f, t); k *= M.Smooth(1.6f, 5.5f, Vector3.Distance(p.At, eye)); if (k < .01f) continue; (p.Glow ? glowM : puffM).Add(Matrix4x4.CreateScale(k) * Matrix4x4.CreateFromYawPitchRoll(i * 1.7f, i * .9f + p.Age, 0) * Matrix4x4.CreateTranslation(p.At), new(p.Col, 0)); }
        for (int i = tracers.Count - 1; i >= 0; i--) { var q = tracers[i]; q.Age += dt; if (q.Age > .07f) { tracers.RemoveAt(i); continue; } tracers[i] = q; var d = q.B - q.A; float l = d.Length(); if (l < .5f) continue; float a = MathF.Min(1, q.Age / .07f), len = MathF.Min(l * .6f, 14); var z = -d / l; var x = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, z) + new Vector3(1e-5f)); var y = Vector3.Cross(z, x); var o = q.A + d * a * MathF.Max(0, 1 - len / l); tracerM.Add(new(x.X * .022f, x.Y * .022f, x.Z * .022f, 0, y.X * .022f, y.Y * .022f, y.Z * .022f, 0, z.X * len, z.Y * len, z.Z * len, 0, o.X, o.Y, o.Z, 1), new(1.4f, 1.1f, .45f, 0)); }
        for (int i = words.Count - 1; i >= 0; i--) { var q = words[i]; q.Age += dt; q.At.Y += dt * .5f; if (q.Age > .95f) words.RemoveAt(i); else words[i] = q; }
        JunkFx(dt);
        // race starts, gates and things to pick up
        if (s.Playing && s.Race == null) foreach (var q in s.Hosts) if (!s.Duty && Vector2.DistanceSquared(q.L.At, s.Focus) < 200 * 200) { float k = 1.5f + .15f * MathF.Sin(time * 3); padM.Add(Matrix4x4.CreateScale(k, 2.4f, k) * Matrix4x4.CreateRotationY(time * .5f) * Matrix4x4.CreateTranslation(s.Map.On(q.L.At, .12f)), new(1.1f, .55f, .03f, 0)); }
        if (s.Playing && !s.Filming) JobMarks();
        if (s.Race is { } r) for (int i = r.Next; i < Math.Min(r.Next + 2, r.Gates.Count); i++) { var p = r.P.Pos(r.Gates[i], out var d); bool last = i == r.Gates.Count - 1; Arch(p, d, last ? new(1, .25f, .2f) : i == r.Next ? new(1, .82f, .15f) : new(.55f, .75f, .85f)); }
        if (s.Playing) foreach (var q in s.Pickups) if (q.Gone <= 0 && Vector2.DistanceSquared(q.At, s.Focus) < 120 * 120) crateM.Add(Matrix4x4.CreateRotationY(time * 1.6f) * Matrix4x4.CreateTranslation(s.On(q.At, .62f + .09f * MathF.Sin(time * 2.4f + q.At.X))), q.Kind switch { 0 => new(.95f, .20f, .20f, 0), 1 => new(.95f, .62f, .12f, 0), 2 => new(.20f, .55f, .95f, 0), _ => new(.28f, .80f, .32f, 0) });
        void Arch(Vector2 p, Vector2 d, Vector3 c) => ArchAt(p, d, c); }
    void ArchAt(Vector2 p, Vector2 d, Vector3 c) { var s = sim; archM.Add(Matrix4x4.CreateScale(5.2f, 1.15f, 1.15f) * Matrix4x4.CreateRotationY(-M.Yaw(d)) * Matrix4x4.CreateTranslation(s.Map.On(p)), new(c, 0));
    }
    /// Blue lights, and the glow they throw.
    void Blues(Vehicle v, bool on)
    {
        bool left = (time * 3.2f + v.Pos.X * .01f) % 1 < .5f; var m = v.Matrix; foreach (int q in new[] { -1, 1 }) { bool lit = on && left == (q < 0); if (lit) glowM.Add(Matrix4x4.CreateScale(.20f, .09f, .13f) * Matrix4x4.CreateTranslation(q * .36f, 1.55f, .16f) * m, new(.05f, .20f, 2.6f, 0)); }
        if (on && Vector2.DistanceSquared(v.Pos, new(eye.X, eye.Z)) < 80 * 80) rend.Lights.Add(new() { Pos = Vector3.Transform(new(left ? -.4f : .4f, 2.0f, .16f), m), Range = 13, Color = new Vector3(.15f, .35f, 1.6f) * (.5f + .6f * sim.Sky.Night), Dir = -Vector3.UnitY, Cone = -1 });
    }

    // ---- HUD
    Vector2? Project(Vector3 p, float W, float H) { var c = Vector4.Transform(new Vector4(p, 1), rend.ViewProj); if (c.W < .3f) return null; return new((c.X / c.W * .5f + .5f) * W, (.5f - c.Y / c.W * .5f) * H); }
    void Words(float W, float H)
    { foreach (var q in words) { if (Project(q.At, W, H) is not { } p) continue; float d = Vector3.Distance(q.At, eye); if (d > 90) continue; float pop = q.Age < .10f ? q.Age / .10f * 1.25f : 1.25f - .25f * M.Smooth(.10f, .2f, q.Age), z = q.Size * M.Lerp(58, 26, M.Smooth(4, 45, d)) * pop, a = M.Smooth(.95f, .7f, q.Age); foreach (var (ox, oy) in new[] { (-2.5f, 0f), (2.5f, 0f), (0f, -2.5f), (0f, 3.5f), (3f, 4f) }) ui.BrushText(q.S, p.X + ox, p.Y - z / 2 + oy, z, M.Hex(0x15101a, a), .5f); ui.BrushText(q.S, p.X, p.Y - z / 2, z, q.Col & 0xffffff | (uint)(a * 255) << 24, .5f); } }
    void Outline(string t, float x, float y, float size, uint col, float align = .5f) { uint k = M.Hex(0x15101a, (col >> 24) / 255f); foreach (var (ox, oy) in new[] { (-2f, 0f), (2f, 0f), (0f, -2f), (0f, 3f), (2.5f, 3f) }) ui.BrushText(t, x + ox, y + oy, size, k, align); ui.BrushText(t, x, y, size, col, align); }
    static string Clock(float t) => $"{(int)t / 60}:{t % 60:00.00}";
    void Bar(float x, float y, float w, float h, float f, uint col) { ui.Rect(x - 3, y - 3, w + 6, h + 6, M.Hex(0x15101a), 5); ui.Rect(x, y, w, h, M.Hex(0x4a4048), 3); if (f > .01f) ui.Rect(x, y, MathF.Max(3, w * M.Clamp(f, 0, 1)), h, col, 3); }
    /// Round the minimap: blips, the way to go, and the heat meter.
    void Radar(float cx, float cy, float R, float zoom)
    {
        var s = sim; if (!s.Playing) return; var fw = M.Fwd(s.LookYaw); var rt = M.Right(s.LookYaw); var o = s.Focus; void Blip(Vector2 p, float size, uint col, bool edge) { var d = p - o; var q = new Vector2(Vector2.Dot(d, rt), -Vector2.Dot(d, fw)) / zoom * R; float l = q.Length(); if (l > R - 7) { if (!edge) return; q *= (R - 7) / l; } ui.Rect(cx + q.X - size / 2 - 1.5f, cy + q.Y - size / 2 - 1.5f, size + 3, size + 3, M.Hex(0x15101a), (size + 3) / 2); ui.Rect(cx + q.X - size / 2, cy + q.Y - size / 2, size, size, col, size / 2); }
        if (s.Race is { } r) { for (float k = r.D + 8; k < MathF.Min(r.End, r.D + 420); k += 9) Blip(r.P.Pos(k, out _), 3.5f, M.Hex(0xffd21f), false); foreach (var q in r.Rivals) if (!q.Out) Blip(q.V.Pos, 7, M.Rgba(q.V.Colour.X, q.V.Colour.Y, q.V.Colour.Z), false); if (r.Next < r.Gates.Count) Blip(r.P.Pos(r.Gates[r.Next], out _), 9, M.Hex(0xffffff), true); }
        else if (s.Job is { } jb) { if (jb.Way is { } jw) for (float k = 8; k < MathF.Min(jw.Len, 420); k += 9) Blip(jw.Pos(k, out _), 3.5f, M.Hex(0xff9fcc), false); foreach (var q in jb.Things) Blip(q, 7, M.Hex(0xff4fa0), false); if (s.Aim() is { } am) Blip(am, 11, M.Hex(0xff4fa0), true); }
        else { if (!s.Duty && !s.Opening) Blip(s.Giver.At, 12, M.Hex(0xff4fa0), true); foreach (var q in s.Places) Blip(q.At, q.Mine || q.Sort == Sort.Nick ? 10 : 7, PlaceColour(q), q.Mine && q.Stock < .12f && q.Sort == Sort.Shop || q.Sort == Sort.Nick && s.Duty); foreach (var q in s.Booths) Blip(q.At, 7, M.Hex(0x22c7e8), false); foreach (var q in s.Hosts) Blip(q.L.At, 11, M.Hex(0xffb81f), Vector2.Distance(q.L.At, o) < 400); } foreach (var q in s.Pickups) if (q.Gone <= 0) Blip(q.At, 5, q.Kind switch { 0 => M.Hex(0xf03c3c), 1 => M.Hex(0xf09a20), 2 => M.Hex(0x3c90f0), _ => M.Hex(0x4cd050) }, false);
        if (s.Race == null && s.Job == null && s.Pin is { } pin) { if (s.PinWay is { } pw) for (float k = 8; k < MathF.Min(pw.Len, 420); k += 9) Blip(pw.Pos(k, out _), 3.5f, M.Hex(0x1f9fe0), false); Blip(pin, 11, M.Hex(0x1f9fe0), true); }
        if (s.Race == null) foreach (var f in s.Features) foreach (var (q, col, _) in f.Marks) Blip(q, 7, M.Hex(col), false);
        foreach (var h in s.Heavies) if (!h.Out) Blip(h.P.Pos, h.Cross ? 8 : 5, h.Cross ? M.Hex(0xff3030) : M.Hex(0x9a4be0), false); bool fl = time * 4 % 1 < .5f; foreach (var c in s.Police.Cars) if (s.Wanted) Blip(c.V.Pos, 9, fl ? M.Hex(0x2a66ff) : M.Hex(0xff3030), true); foreach (var q in s.Police.Officers) Blip(q.P.Pos, 6, M.Hex(0x2a66ff), false);
        if (s.Heat > .01f) { ui.Enso(cx, cy, R + 9, 1, M.Hex(0x15101a)); ui.Enso(cx, cy, R + 9, M.Clamp(s.Heat, .02f, 1), s.Wanted ? fl ? M.Hex(0xff2a2a) : M.Hex(0x2a66ff) : s.Heat > .7f ? M.Hex(0xff7a1c) : M.Hex(0xffc21f)); }
    }
    void ActionHud(float W, float H)
    {
        var s = sim; Words(W, H); if (s.Playing) JobHud(W, H); if (s.Hurt > 4.4f) ui.Rect(0, 0, W, H, M.Hex(0xd01818, (s.Hurt - 4.4f) * .5f)); if (!s.Playing) return; float y = 22; Outline($"£{s.Cash}", W - 26, y, 40, M.Hex(0x8cf07a), 1); y += 50;
        if (s.Duty) { Outline(s.RankName, W - 26, y, 26, M.Hex(0x7be8ff), 1); y += 32; if (s.Blame > .3f) { Bar(W - 196, y + 4, 170, 9, s.Blame, M.Hex(0xff5a3a)); y += 22; } }
        if (s.Wanted) { for (int i = 0; i < 3; i++) { bool on = i < s.Level; ui.Enso(W - 40 - i * 36, y + 16, 13, 1, on ? time * 4 % 1 < .5f ? M.Hex(0xff2a2a) : M.Hex(0x2a66ff) : M.Hex(0x4a4048), true); } Outline(s.Police.Unseen > 1.5f && s.Police.Spotted ? "HIDE!" : "WANTED", W - 150, y - 2, 34, M.Hex(0xffffff), 1); y += 44; }
        if (s.Car == null || s.Hp < 99) { Bar(24 + 92 * 2 + 28, H - 118, 170, 13, s.Hp / 100, s.Hp < 30 ? M.Hex(0xff3a2a) : M.Hex(0x4cd66a)); }
        if (s.Car is { } c)
        {
            float x = W - 24 - 176, by = H - 24 - 176 - 46; Outline("BOOST", x, by - 24, 20, M.Hex(0x7be8ff), 0); Bar(x, by, 176, 13, c.Boost, c.Boosting ? M.Hex(0xffffff) : M.Hex(0x22c7e8)); if (c.Hp < 99) { Bar(x, by - 42, 176, 9, c.Hp / 100, c.Hp < 30 ? M.Hex(0xff3a2a) : M.Hex(0xffa52a)); }
            if (s.DriftShown > 25) Outline($"DRIFT {s.DriftShown:0}", W / 2, H * .70f, 40 + MathF.Min(s.DriftShown / 40, 22), M.Hex(0xffd21f)); else if (s.LastDriftT > 0 && s.LastDrift > 60) Outline($"{(s.LastDrift > 900 ? "BOSTIN'!" : s.LastDrift > 450 ? "TIDY!" : "NICE!")}  +{s.LastDrift:0}", W / 2, H * .70f - (2.2f - s.LastDriftT) * 14, 46, M.Hex(0xffffff, M.Clamp(s.LastDriftT * 2, 0, 1)));
            if (s.Car.Speed < 6 && s.HostHere() is { } st)
            {
                float w = 620, py = H - 262; int wins = st.League ? s.League : s.Wins(st.Race), lv = Math.Min(2, wins); ui.Brush(W / 2 - w / 2, py, w, 146, Panel); float nw = ui.BrushWidth(st.Name, 30) + 44; ui.Brush(W / 2 - w / 2 + 22, py - 26, nw, 44, Gold); ui.BrushText(st.Name, W / 2 - w / 2 + 22 + nw / 2, py - 23, 30, M.Hex(0xfdf6e3), .5f); string q = $"\"{(wins > 0 && !st.League ? st.Beaten : st.Boast)}\""; float sz = MathF.Min(25, 25 * (w - 50) / ui.BrushWidth(q, 25)); ui.BrushText(q, W / 2, py + 22, sz, Ink, .5f);
                if (st.League) ui.Text($"Street League, round {s.League}.  First prize £{Math.Min(1500, 120 + 35 * s.League)}.", W / 2, py + 66, 17, Ink, .5f); else if (st.Start is { } sr) ui.Text($"{sr.def.Name}.  {sr.def.Where}.  {Sim.Grades[lv]}.  First prize £{Sim.Purse(sr.def, lv)}." + (s.Best.TryGetValue(sr.def.Name, out float b) ? $"  Best {Clock(b)}" : ""), W / 2, py + 66, 16, Ink, .5f);
                if (!st.League) for (int i = 0; i < 3; i++) ui.Enso(W / 2 - 26 + i * 26, py + 101, 8, 1, i < wins ? M.Hex(0xffb81f) : M.Hex(0xb8a890), true); ui.Text(Prompt.Or("Press E to race.  Drive off to leave it.", "Press X to race.  Drive off to leave it."), W / 2, py + 116, 16, Dim, .5f);
            }
            if (s.Held != Gun.Fists && !s.Frozen) Cross(W, H);
        }
        else { if (s.Held != Gun.Fists && !s.Inside && !s.Frozen) Cross(W, H); if (s.HostHere() is { } st2) Hint(W, H - 60, "!", $"{st2.Name}: \"Come back in a car.\""); }
        if (!s.Inside && (s.Held != Gun.Fists || s.Car == null)) { var g = Sim.Guns[(int)s.Held]; string am = s.Held is Gun.Fists or Gun.Pistol ? "" : s.Ammo[(int)s.Held].ToString(); float gx = s.Car != null ? W - 224 : W - 26; Outline(g.Name, gx, H - 66, 34, M.Hex(0xffffff), 1); if (am != "") Outline(am, gx, H - 104, 38, M.Hex(0xffd21f), 1); }
        if (s.Race is { } r) RaceHud(r, W, H);
        if (s.BustedT > 0 || s.OutT > 0) { ui.Rect(0, 0, W, H, M.Hex(0x15101a, .45f)); bool b = s.BustedT > 0; Outline(b ? "NICKED!" : "KNOCKED OUT", W / 2, H * .36f, 130, b ? M.Hex(0x5a94ff) : M.Hex(0xff4a3a)); Outline(s.Fine > 0 ? b ? $"Fined £{s.Fine}" : $"It cost you £{s.Fine}" : b ? "Let off with a warning" : "You'll be all right", W / 2, H * .36f + 140, 44, M.Hex(0xffffff)); }
    }
    void Cross(float W, float H)
    { if (sim.Car == null && !sim.Aiming && sim.Recoil < .02f) { ui.Rect(W / 2 - 3.5f, H / 2 - 3.5f, 7, 7, M.Hex(0x15101a), 3.5f); ui.Rect(W / 2 - 2, H / 2 - 2, 4, 4, M.Hex(0xffffff), 2); return; } float g = 9 + sim.Recoil * 14 + (sim.Held == Gun.Shotgun ? 12 : 0); foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { var a = new Vector2(W / 2 + dx * g, H / 2 + dy * g); var b = a + new Vector2(dx, dy) * 11; ui.Line(a - new Vector2(dx, dy) * 1.5f, b + new Vector2(dx, dy) * 1.5f, 6, M.Hex(0x15101a)); ui.Line(a, b, 2.6f, M.Hex(0xffffff)); } }
    void RaceHud(Race r, float W, float H)
    {
        if (r.Count > 0) { int n = (int)MathF.Ceiling(r.Count); if (n <= 3) Outline(n.ToString(), W / 2, H * .22f, 150 + 60 * (r.Count % 1), M.Hex(0xffd21f)); } else if (r.Time < 1.1f && r.Finished < 0) Outline("GO!", W / 2, H * .22f, 190, M.Hex(0x8cf07a));
        if (r.Finished >= 0) { float w = 560, x = W / 2 - w / 2, y = 120; ui.Brush(x, y, w, 330, Panel); ui.BrushText(r.Place == 1 ? "YOU WON!" : $"{Sim.Ordinal(r.Place)} place", W / 2, y + 12, 72, Gold, .5f); ui.BrushText(r.Def.Name, W / 2, y + 96, 30, Ink, .5f); ui.Text($"Time {Clock(r.Time)}" + (r.Record ? "   New best!" : ""), W / 2, y + 144, 22, Ink, .5f); ui.Text(r.Won > 0 ? $"Winnings £{r.Won}" : "No prize money this time", W / 2, y + 178, 22, Ink, .5f); var l = r.Rivals.OrderBy(q => q.Out ? 1e9f : q.Done >= 0 ? q.Done : 1e6f - q.Dr.D).Select(q => q.Name).ToList(); l.Insert(Math.Min(r.Place - 1, l.Count), "You"); ui.Text(string.Join("   ", l.Select((n, i) => $"{i + 1} {n}")), W / 2, y + 226, 17, Dim, .5f); ui.Text("Prize money goes to the first three", W / 2, y + 270, 15, Dim, .5f); return; }
        Outline(Sim.Ordinal(r.Place), 30, 18, 84, r.Place == 1 ? M.Hex(0xffd21f) : M.Hex(0xffffff), 0); Outline($"of {r.Rivals.Count + 1}", 34, 104, 28, M.Hex(0xffffff), 0); Outline(Clock(r.Time), 30, 140, 34, M.Hex(0xffffff), 0); if (r.Def.Laps > 1) Outline($"Lap {r.LapNo} of {r.Def.Laps}", 30, 180, 30, M.Hex(0x7be8ff), 0); else Outline($"{M.Clamp((r.D - Race.Grid) / (r.End - Race.Grid), 0, 1) * 100:0}%", 30, 180, 30, M.Hex(0x7be8ff), 0); ui.Text(Prompt.Or("Backspace to give up", "Hold D-pad down to give up"), 34, 222, 14, M.Hex(0xffffff, .8f)); if (r.Wrong > .8f) Outline("WRONG WAY", W / 2, H * .24f, 80, M.Hex(0xff3a2a));
    }
}

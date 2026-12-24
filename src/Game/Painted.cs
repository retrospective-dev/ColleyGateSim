using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// The small moving things: flowers where you run on grass, a few petals on the wind, sparks and tyre marks from a sliding car.
public sealed partial class App
{
    struct Bloom { public Vector3 At; public float Yaw, Age, Size; public int Kind; }
    struct Stroke { public Vector3 At; public Vector2 Dir; public float Len, Wid, Age; }
    readonly List<Bloom> blooms = new(); readonly List<Stroke> strokes = new(); InstancedMesh[]? flowers; InstancedMesh petal = null!, stroke = null!; Vector2 lastBloom, lastStroke; int bloomN, shardN; float shardT, shakeWas; struct Shard { public Vector3 At, Vel; public float Life; public int Kind; } readonly List<Shard> shards = new(); const float BloomLife = 5.5f, StrokeLife = 14;
    static readonly Vector4[] PetalTints = [new(.95f, .42f, .50f, 0), new(1f, .84f, .80f, 0), new(.85f, .10f, .07f, 0), new(.98f, .72f, .20f, 0), new(.42f, .36f, .72f, 0)];
    void PaintedMeshes()
    {
        flowers = Enumerable.Range(0, 3).Select(k => new InstancedMesh(Flower(k))).ToArray(); var p = new MeshBuilder(); Vector3 a = new(-.05f, 0, 0), b = new(0, .012f, -.032f), c = new(.055f, 0, 0), d = new(0, .012f, .032f); uint w = 0x40ffffff; p.Quad(a, d, c, b, w, Mat.Plain); petal = new(p);
        var s = new MeshBuilder(); uint k = M.Hex(0x15120f, .3f); float[] at = [-.5f, -.34f, -.27f, -.08f, 0, .16f, .22f, .37f, .43f, .5f]; for (int i = 0; i + 1 < at.Length; i++) { if (i is 1 or 3 or 7) continue; float e = i % 2 == 0 ? .5f : .44f; s.Quad(new(-e, 0, at[i + 1]), new(e, 0, at[i + 1]), new(e, 0, at[i]), new(-e, 0, at[i]), k, Mat.Plain); } stroke = new(s);
    }
    /// A tuft of grass with one flower: 0 five round petals, 1 a daisy, 2 grass alone. White parts take the tint.
    static MeshBuilder Flower(int kind)
    {
        var m = new MeshBuilder(); uint green = M.Hex(0x6fa050, .3f), w = 0x40ffffff; for (int i = 0; i < 6; i++) { float a = i * 1.05f + kind; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var r = new Vector3(-o.Z, 0, o.X) * .026f; float h = .16f + .10f * ((i * 7 + kind) % 4) / 3f; m.Tri(o * .03f - r, o * .03f + r, o * .14f + Vector3.UnitY * h, green, Mat.Render); }
        if (kind == 2) return m; float top = .30f + .06f * kind; m.Cylinder(default, new(.02f, top, 0), .010f, .008f, 5, green, Mat.Render, false); int n = kind == 0 ? 5 : 9; float R = kind == 0 ? .095f : .10f, wd = kind == 0 ? .055f : .022f; var c = new Vector3(.02f, top, 0);
        for (int i = 0; i < n; i++) { float a = i * M.Tau / n; var o = new Vector3(MathF.Cos(a), .28f, MathF.Sin(a)); var r = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)) * wd; m.Quad(c, c + o * R * .55f + r, c + o * R, c + o * R * .55f - r, w, Mat.Plain); }
        m.Blob(c + Vector3.UnitY * .015f, new(.024f, .018f, .024f), 1, M.Hex(0xe0a020, .3f), Mat.Render); return m;
    }
    void Painted(float dt)
    {
        ActionFx(dt);
        if (flowers == null) PaintedMeshes(); foreach (var f in flowers!) f.Items.Clear(); petal.Items.Clear(); stroke.Items.Clear(); var s = sim; var map = s.Map; if (dt > .1f) dt = .1f; if (paused) dt = 0;
        // flowers spring up at a runner's heels
        if (dt > 0 && s.Car == null && !s.Inside && s.Grounded && s.Vel.Length() > 3.2f && map.SurfaceAt(s.Pos) is Surf.Grass or Surf.Wood or Surf.Field && Vector2.Distance(s.Pos, lastBloom) > .5f)
        { lastBloom = s.Pos; var side = M.RightOf(M.Norm(s.Vel)); for (int i = 0; i < 2; i++) { bloomN++; float r = (bloomN * 37 % 17) / 17f, q = (bloomN * 53 % 23) / 23f; var p = s.Pos + side * ((i == 0 ? -1 : 1) * (.16f + .55f * r)) - M.Norm(s.Vel) * (.25f + .3f * q); if (map.Push(p, .1f) == Vector2.Zero) blooms.Add(new() { At = new(p.X, map.Ground(p) - .01f, p.Y), Yaw = q * M.Tau, Size = 1.0f + .8f * r, Kind = bloomN }); } }
        for (int i = blooms.Count - 1; i >= 0; i--)
        {
            var b = blooms[i]; b.Age += dt; if (b.Age > BloomLife) { blooms.RemoveAt(i); continue; } blooms[i] = b; float t = b.Age / .32f, up = t >= 1 ? 1 + .10f * MathF.Exp(-(t - 1) * 2.2f) * MathF.Cos((t - 1) * 6) : t * t * (3 - 2 * t) * 1.10f, k = b.Size * up * M.Smooth(BloomLife, BloomLife - .9f, b.Age); if (k < .02f) continue;
            flowers[b.Kind % 5 == 4 ? 2 : b.Kind % 2].Add(Matrix4x4.CreateScale(k) * Matrix4x4.CreateRotationX(.10f * MathF.Sin(time * 2 + b.Yaw)) * Matrix4x4.CreateRotationY(b.Yaw) * Matrix4x4.CreateTranslation(b.At), PetalTints[b.Kind * 7 % PetalTints.Length]);
        }
        // a sliding or hard-braking car drags wet ink across the road
        if (dt > 0 && s.Car is { } v && v.Speed > 3 && v.Slip > .42f)
        { float gap = Vector2.Distance(v.Pos, lastStroke); if (gap > .55f) { bool join = gap < 2; float len = join ? gap * 1.25f : .8f; lastStroke = v.Pos; foreach (int q in new[] { -1, 1 }) { var p = v.Pos - v.F * v.S.Base / 2 + v.R * q * (v.S.Wid / 2 - .16f); strokes.Add(new() { At = new(p.X, map.Ground(p) + .022f, p.Y), Dir = M.Norm(v.Vel), Len = len, Wid = .15f + .13f * M.Clamp(v.Slip, 0, 1) }); } if (strokes.Count > 1400) strokes.RemoveRange(0, 100); } }
        for (int i = strokes.Count - 1; i >= 0; i--) { var b = strokes[i]; b.Age += dt; if (b.Age > StrokeLife) { strokes.RemoveAt(i); continue; } strokes[i] = b; float w = b.Wid * M.Smooth(StrokeLife, StrokeLife - 5, b.Age); var p = new Vector2(b.At.X, b.At.Z); float rise = Vector2.Dot(map.Gradient(p), b.Dir); stroke.Add(Matrix4x4.CreateScale(b.Len, 1, w) * Matrix4x4.CreateRotationZ(MathF.Atan(rise)) * Matrix4x4.CreateRotationY(-MathF.Atan2(b.Dir.Y, b.Dir.X)) * Matrix4x4.CreateTranslation(b.At), new(1, 1, .999f, 0)); }
        // hot shards fly from the back tyres in a slide, and from the nose in a crash
        if (dt > 0 && s.Car is { } w0) { void Burst(Vector2 at, Vector2 dir, int n, float sp) { for (int i = 0; i < n; i++) { shardN++; float a = shardN * 2.4f, r = (shardN * 37 % 19) / 19f; shards.Add(new() { At = new(at.X, map.Ground(at) + .12f, at.Y), Vel = new Vector3(dir.X, 0, dir.Y) * sp * (.3f + r) + new Vector3(MathF.Cos(a), 1.2f + 1.6f * r, MathF.Sin(a)) * 1.7f, Life = .28f + .30f * r, Kind = shardN }); } } if (w0.Speed > 6 && w0.Slip > .55f && (shardT -= dt) <= 0) { shardT = .022f; foreach (int q in new[] { -1, 1 }) Burst(w0.Pos - w0.F * w0.S.Base / 2 + w0.R * q * (w0.S.Wid / 2 - .1f), -M.Norm(w0.Vel), 1, 5); } if (s.Shake > shakeWas + .03f) Burst(w0.Pos + w0.F * w0.S.Len / 2, -w0.F, 14, 3); shakeWas = s.Shake; }
        for (int i = shards.Count - 1; i >= 0; i--) { var b = shards[i]; b.Life -= dt; if (b.Life <= 0) { shards.RemoveAt(i); continue; } b.Vel.Y -= 9 * dt; b.At += b.Vel * dt; shards[i] = b; var d = Vector3.Normalize(b.Vel); petal.Add(Matrix4x4.CreateScale(2.4f * M.Smooth(0, .2f, b.Life), 1, 1.1f) * Matrix4x4.CreateRotationX(b.Kind) * Matrix4x4.CreateRotationZ(MathF.Asin(M.Clamp(d.Y, -1, 1))) * Matrix4x4.CreateRotationY(-MathF.Atan2(d.Z, d.X)) * Matrix4x4.CreateTranslation(b.At), b.Kind % 3 == 0 ? new(.25f, 2.6f, 3.0f, 0) : new(3.2f, 2.0f, .25f, 0)); }
        // petals drift through a box that follows the camera; more of them, and faster, behind a quick car
        if (s.Inside || s.Sky.Rain > .5f) return; const float B = 26, Hh = 9; float gy = map.Ground(new(eye.X, eye.Z)); for (int i = 0; i < 26; i++)
        {
            float h1 = (i * 73 % 101) / 101f, h2 = (i * 37 % 89) / 89f, h3 = (i * 19 % 67) / 67f; float x = h1 * B + time * (1.1f + h3 * .8f) + MathF.Sin(time * .9f + i) * .5f, z = h2 * B + time * .45f + MathF.Cos(time * .7f + i * 2) * .5f, y = h3 * Hh - time * (.42f + h2 * .35f); float W(float q, float c, float b) => c + ((q - c) % b + b * 1.5f) % b - b / 2; var p = new Vector3(W(x, eye.X, B), gy + ((y % Hh) + Hh) % Hh, W(z, eye.Z, B)); if (Vector3.DistanceSquared(p, eye) < 2.2f) continue;
            petal.Add(Matrix4x4.CreateScale(.9f + h2 * .7f) * Matrix4x4.CreateFromYawPitchRoll(time * (1 + h1) + i, time * (1.7f + h2) + i, i) * Matrix4x4.CreateTranslation(p), i % 4 == 0 ? new(1f, .88f, .86f, 0) : new(.98f, .55f, .60f, 0));
        }
    }
    IEnumerable<InstancedMesh> Brushwork() => flowers == null ? [] : flowers.Append(petal).Append(stroke);
}

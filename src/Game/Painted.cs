using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// The small moving things: tyre marks and sparks from a sliding car.
public sealed partial class App
{
    struct Stroke { public Vector3 At; public Vector2 Dir; public float Len, Wid, Age; }
    readonly List<Stroke> strokes = new(); InstancedMesh? spark; InstancedMesh stroke = null!; Vector2 lastStroke; int shardN; float shardT, shakeWas; struct Shard { public Vector3 At, Vel; public float Life; public int Kind; } readonly List<Shard> shards = new(); const float StrokeLife = 14;
    void PaintedMeshes()
    {
        var p = new MeshBuilder(); Vector3 a = new(-.05f, 0, 0), b = new(0, .012f, -.032f), c = new(.055f, 0, 0), d = new(0, .012f, .032f); uint w = 0x40ffffff; p.Quad(a, d, c, b, w, Mat.Plain); spark = new(p);
        var s = new MeshBuilder(); uint k = M.Hex(0x15120f, .3f); float[] at = [-.5f, -.34f, -.27f, -.08f, 0, .16f, .22f, .37f, .43f, .5f]; for (int i = 0; i + 1 < at.Length; i++) { float e = .5f; s.Quad(new(-e, 0, at[i + 1]), new(e, 0, at[i + 1]), new(e, 0, at[i]), new(-e, 0, at[i]), k, Mat.Plain); } stroke = new(s);
    }
    void Painted(float dt)
    {
        if (spark == null) PaintedMeshes(); spark!.Items.Clear(); stroke.Items.Clear(); var s = sim; var map = s.Map; if (dt > .1f) dt = .1f; if (paused) dt = 0;
        // a sliding or hard-braking car leaves rubber on the road
        if (dt > 0 && s.Car is { } v && v.Speed > 3 && v.Slip > .42f)
        { float gap = Vector2.Distance(v.Pos, lastStroke); if (gap > .55f) { bool join = gap < 2; float len = join ? gap * 1.25f : .8f; lastStroke = v.Pos; foreach (int q in new[] { -1, 1 }) { var p = v.Pos - v.F * v.S.Base / 2 + v.R * q * (v.S.Wid / 2 - .16f); strokes.Add(new() { At = new(p.X, map.Ground(p) + .022f, p.Y), Dir = M.Norm(v.Vel), Len = len, Wid = .15f + .13f * M.Clamp(v.Slip, 0, 1) }); } if (strokes.Count > 700) strokes.RemoveRange(0, 100); } }
        for (int i = strokes.Count - 1; i >= 0; i--) { var b = strokes[i]; b.Age += dt; if (b.Age > StrokeLife) { strokes.RemoveAt(i); continue; } strokes[i] = b; float w = b.Wid * M.Smooth(StrokeLife, StrokeLife - 5, b.Age); var p = new Vector2(b.At.X, b.At.Z); float rise = Vector2.Dot(map.Gradient(p), b.Dir); stroke.Add(Matrix4x4.CreateScale(b.Len, 1, w) * Matrix4x4.CreateRotationZ(MathF.Atan(rise)) * Matrix4x4.CreateRotationY(-MathF.Atan2(b.Dir.Y, b.Dir.X)) * Matrix4x4.CreateTranslation(b.At), new(1, 1, .999f, 0)); }
        // hot shards fly from the back tyres in a slide, and from the nose in a crash
        if (dt > 0 && s.Car is { } w0) { void Burst(Vector2 at, Vector2 dir, int n, float sp) { for (int i = 0; i < n; i++) { shardN++; float a = shardN * 2.4f, r = (shardN * 37 % 19) / 19f; shards.Add(new() { At = new(at.X, map.Ground(at) + .12f, at.Y), Vel = new Vector3(dir.X, 0, dir.Y) * sp * (.3f + r) + new Vector3(MathF.Cos(a), 1.2f + 1.6f * r, MathF.Sin(a)) * 1.7f, Life = .28f + .30f * r, Kind = shardN }); } } if (w0.Speed > 6 && w0.Slip > .55f && (shardT -= dt) <= 0) { shardT = .022f; foreach (int q in new[] { -1, 1 }) Burst(w0.Pos - w0.F * w0.S.Base / 2 + w0.R * q * (w0.S.Wid / 2 - .1f), -M.Norm(w0.Vel), 1, 5); } if (s.Shake > shakeWas + .03f) Burst(w0.Pos + w0.F * w0.S.Len / 2, -w0.F, 14, 3); shakeWas = s.Shake; }
        for (int i = shards.Count - 1; i >= 0; i--) { var b = shards[i]; b.Life -= dt; if (b.Life <= 0) { shards.RemoveAt(i); continue; } b.Vel.Y -= 9 * dt; b.At += b.Vel * dt; shards[i] = b; var d = Vector3.Normalize(b.Vel); spark.Add(Matrix4x4.CreateScale(1.3f * M.Smooth(0, .2f, b.Life), 1, .30f) * Matrix4x4.CreateRotationX(b.Kind) * Matrix4x4.CreateRotationZ(MathF.Asin(M.Clamp(d.Y, -1, 1))) * Matrix4x4.CreateRotationY(-MathF.Atan2(d.Z, d.X)) * Matrix4x4.CreateTranslation(b.At), new(6f, 2.6f, .7f, 0)); }
    }
    IEnumerable<InstancedMesh> Brushwork() => spark == null ? [] : [spark, stroke];
}

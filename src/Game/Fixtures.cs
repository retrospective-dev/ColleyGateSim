using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

public enum Fixed { Lamp, Nameplate, BusStop, Shelter, PostBox, Signal, Wall, Hedge, Fence }
/// Something bolted to the street: solid at walking pace, but it gives way to a car doing more than 30 mph.
public sealed class Fixture
{
    public Fixed Kind; public Vector2 At, Push; public float R, Height, Gone; public Seg? Wall; public bool Down => Gone > 0;
    /// Where its shape is in the town's mesh.
    public int Chunk; public (int v, int nv, int i, int ni) Solid, Detail;
    /// Share of its speed a one-tonne car keeps, and how hard the knock is.
    public (float keep, float knock) Hit => Kind switch { Fixed.Lamp => (.90f, 5), Fixed.Nameplate => (.99f, 1.5f), Fixed.BusStop => (.95f, 3), Fixed.Shelter => (.84f, 6), Fixed.PostBox => (.80f, 6), Fixed.Signal => (.92f, 4.5f), Fixed.Wall => (.84f, 6), Fixed.Hedge => (.93f, 2), _ => (.95f, 3) };
}

public sealed partial class Map
{
    public const float BreakSpeed = 13.41f; // 30 mph
    public readonly List<Fixture> Fixtures = new(); readonly Dictionary<int, List<Fixture>> fixtureGrid = new(); public readonly List<Fixture> Broken = new(); public bool Breakable = true;
    public Fixture Fix(Fixed k, Vector2 at, float r, float height, Seg? wall = null)
    {
        var f = new Fixture { Kind = k, At = at, R = r, Height = height, Wall = wall }; Fixtures.Add(f); int key = KeyOf(at); if (!fixtureGrid.TryGetValue(key, out var l)) fixtureGrid[key] = l = new(); l.Add(f); Stand(f); return f;
    }
    static int KeyOf(Vector2 p) => Key((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));
    void Stand(Fixture f) { if (f.Wall is { } w) AddSeg(w); else if (f.Kind != Fixed.Nameplate) AddPost(f.At, f.R); }
    /// Knocks it down, or puts it back.
    public void Fell(Fixture f, Vector2 push)
    {
        if (f.Down) return; f.Gone = 120; f.Push = push; Broken.Add(f); if (f.Wall is { } w) { for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (segs.TryGetValue(Key((int)MathF.Floor(f.At.X / Cell) + x, (int)MathF.Floor(f.At.Y / Cell) + z), out var l)) { int i = l.FindIndex(q => q.A == w.A && q.B == w.B && q.Top == w.Top); if (i >= 0) l.RemoveAt(i); } } else if (f.Kind != Fixed.Nameplate && posts.TryGetValue(KeyOf(f.At), out var p)) p.Remove(new(f.At, f.R));
    }
    public void MendAllQuietly() { foreach (var f in Broken) Mend(f); Broken.Clear(); }
    /// False close to a tree, which would get in the way of a test.
    public bool Trees(Vector2 p) => !J.trees.Any(t => MathF.Abs(t[0] - p.X) < 7 && MathF.Abs(t[1] - p.Y) < 7);
    public void Mend(Fixture f) { if (!f.Down) return; f.Gone = 0; Stand(f); }
    public IEnumerable<Fixture> FixturesNear(Vector2 p) { int x = (int)MathF.Floor(p.X / Cell), z = (int)MathF.Floor(p.Y / Cell); for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (fixtureGrid.TryGetValue(Key(x + i, z + k), out var l)) foreach (var f in l) yield return f; }
    /// A car going fast enough takes out whatever it touches and carries on, a bit slower.
    public void Crash(Vehicle v)
    {
        if (!Breakable || v.Vel.LengthSquared() < 25) return; bool fast = v.Vel.LengthSquared() > BreakSpeed * BreakSpeed; List<Fixture>? hit = null; float reach = v.Rad + .12f;
        foreach (var f in FixturesNear(v.Pos)) { if (f.Down || !fast && f.Kind != Fixed.Nameplate || v.Air && v.Y > Ground(f.At) + f.Height) continue; for (int i = 0; i < v.Circles; i++) { var c = v.Circle(i); float d; if (f.Wall is { } w) { var ab = w.B - w.A; d = Vector2.Distance(c, w.A + ab * M.Clamp(Vector2.Dot(c - w.A, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0, 1)); } else d = Vector2.Distance(c, f.At) - f.R; if (d < reach && Vector2.Dot(f.At - v.Pos, v.Vel) > -v.S.Len * v.Vel.Length() * .5f) { (hit ??= new()).Add(f); break; } } }
        if (hit == null) return; float keep = 1; foreach (var f in hit) { var (k, knock) = f.Hit; keep = MathF.Min(keep, k); v.ImpactOut = MathF.Max(v.ImpactOut, knock); Fell(f, v.Vel); } v.Vel *= MathF.Pow(keep, 1080 / v.S.Mass);
    }
}

public sealed partial class Sim
{
    public int Wrecked; float boxed; readonly Queue<Fixture> felled = new(); public readonly List<Fixture> Mended = new();
    /// Noise, sparks and trouble for what has just been flattened, and putting it back once nobody is looking.
    void Street(float dt)
    {
        if (Car is { } sc && MathF.Abs(now.Move.Y) > .5f && sc.Speed < 1.2f && !Frozen && Race is not { Count: > 0 }) { if ((boxed += dt) > 3) { boxed = -12; Say(Prompt.Or("Boxed in? R puts you back on the road", "Boxed in? Click the right stick to get back on the road")); } } else boxed = MathF.Min(boxed + dt, 0); Map.Breakable = Playing; for (; seenBroken < Map.Broken.Count; seenBroken++)
        {
            var f = Map.Broken[seenBroken]; Felled?.Invoke(f); if (Vector2.DistanceSquared(f.At, Focus) > 120 * 120) continue; Audio.Thud(f.Kind is Fixed.Hedge or Fixed.Nameplate ? .15f : .45f); var at = On(f.At, .6f); var push = new Vector3(f.Push.X, 2, f.Push.Y) * .1f;
            bool mine = Car != null && Vector2.DistanceSquared(f.At, Car.Pos) < 36; if (f.Kind is Fixed.Lamp or Fixed.Signal) Show(FxKind.Spark, On(f.At, 1.2f), push, 1.6f); else Show(FxKind.Smoke, at, push * .5f, f.Kind == Fixed.Wall ? 1 : .6f); if (f.Kind == Fixed.PostBox) for (int i = 0; i < 8 && Bits.Count < 60; i++) Bits.Add(new() { At = at, Vel = new(f.Push.X * .4f + 3 * MathF.Cos(i * 2.4f), 5 + i * .4f, f.Push.Y * .4f + 3 * MathF.Sin(i * 2.4f)), Kind = 4, Col = new(.95f, .93f, .86f) });
            if (f.Kind is Fixed.Wall or Fixed.Hedge) for (int i = 0; i < 6 && Bits.Count < 60; i++) Bits.Add(new() { At = On(f.At + new Vector2(Rand() - .5f, Rand() - .5f) * 1.6f, .5f), Vel = new(f.Push.X * (.3f + .4f * Rand()), 3 + 3 * Rand(), f.Push.Y * (.3f + .4f * Rand())), Kind = 4 + i % 2, Col = f.Kind == Fixed.Hedge ? new(.25f, .42f, .16f) : new(.58f, .27f, .18f) });
            if (mine) { Wrecked++; if (f.Kind != Fixed.Nameplate) Offend(f.Kind is Fixed.Lamp or Fixed.Signal or Fixed.PostBox or Fixed.Shelter ? .035f : .015f); }
        }
        for (int i = Map.Broken.Count - 1; i >= 0; i--) { var f = Map.Broken[i]; f.Gone = MathF.Max(.01f, f.Gone - dt); if (f.Gone > .02f || Vector2.DistanceSquared(f.At, Focus) < 110 * 110 || ParkedNear(f.At, 6).Any(v => Vector2.Distance(v.Pos, f.At) < v.S.Len / 2 + 2)) continue; Map.Mend(f); Map.Broken.RemoveAt(i); seenBroken--; Restored?.Invoke(f); }
    }
    int seenBroken; public Action<Fixture>? Felled, Restored;
    public void MendAll() { foreach (var f in Map.Broken) { Map.Mend(f); Restored?.Invoke(f); } Map.Broken.Clear(); seenBroken = 0; }
}

public sealed partial class World
{
    (int, int, int, int) Open(Vector2 q) { var c = At(q); return (c.Solid.V.Count, c.Solid.I.Count, c.Detail.V.Count, c.Detail.I.Count); }
    void Close(Fixture f, Vector2 q, (int, int, int, int) m) { var c = At(q); f.Chunk = Array.IndexOf(chunks, c); f.Solid = (m.Item1, c.Solid.V.Count - m.Item1, m.Item2, c.Solid.I.Count - m.Item2); f.Detail = (m.Item3, c.Detail.V.Count - m.Item3, m.Item4, c.Detail.I.Count - m.Item4); }
    readonly Dictionary<Fixture, (int at, Vertex[] was)[]> cut = new();
    /// Takes a fixture's shape out of the town and hands it over as a mesh of its own, standing at the origin.
    public MeshBuilder? Cut(Fixture f)
    {
        var c = chunks[f.Chunk]; if (c.Mesh == null || cut.ContainsKey(f)) return null; var b = new MeshBuilder(); var home = new Vector3(f.At.X, map.Ground(f.At), f.At.Y); var kept = new List<(int, Vertex[])>();
        foreach (var (r, v0, i0) in new[] { (f.Solid, c.VS, c.NG), (f.Detail, c.VD, c.NG + c.NS) })
        {
            if (r.nv == 0) continue; var vs = c.Mesh.Vertices(v0 + r.v, r.nv); var ix = c.Mesh.Indices(i0 + r.i, r.ni); kept.Add((v0 + r.v, vs)); uint k = (uint)b.V.Count, low = (uint)(v0 + r.v); foreach (var v in vs) { var q = v; q.P -= home; b.V.Add(q); } foreach (uint i in ix) b.I.Add(i - low + k); var flat = (Vertex[])vs.Clone(); for (int i = 0; i < flat.Length; i++) flat[i].P = home; c.Mesh.Replace(v0 + r.v, flat);
        }
        cut[f] = [.. kept]; return b;
    }
    public void Restore(Fixture f) { if (cut.Remove(f, out var l)) foreach (var (at, was) in l) chunks[f.Chunk].Mesh!.Replace(at, was); }
}

public sealed partial class App
{
    sealed class Falling { public InstancedMesh M = null!; public Fixture F = null!; public Vector3 At, Vel; public float Lean, Spin, Yaw, Turn, Age, Half; public Vector2 Dir; } readonly List<Falling> falling = new();
    void WatchStreet() { sim.Felled = f => { if (sim.World.Cut(f) is not { } b || f.Kind is Fixed.Wall or Fixed.Hedge || falling.Count > 40 || !Near(f.At, 160)) return; float s = f.Push.Length(); falling.Add(new() { M = new(b), F = f, At = sim.On(f.At, 0), Vel = new(f.Push.X * .75f, 2.2f + s * .12f, f.Push.Y * .75f), Dir = M.Norm(f.Push), Spin = 2.5f + s * .09f, Turn = (falling.Count % 2 == 0 ? 1 : -1) * (.6f + s * .05f), Half = f.Height }); }; sim.Restored = f => sim.World.Restore(f); }
    void StreetFx(float dt)
    {
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            var q = falling[i]; q.Age += dt; if (q.Age > 14) { q.M.Dispose(); falling.RemoveAt(i); continue; } q.Vel.Y -= 13 * dt; q.At += q.Vel * dt; q.Lean += q.Spin * dt; q.Yaw += q.Turn * dt; float g = sim.Map.Ground(new(q.At.X, q.At.Z)) + (q.Lean > 1.2f ? .12f : 0); bool down = q.At.Y <= g;
            if (down) { q.At.Y = g; if (q.Vel.Y < -2) q.Vel.Y *= -.32f; else q.Vel.Y = 0; float k = MathF.Exp(-3.2f * dt); q.Vel.X *= k; q.Vel.Z *= k; q.Turn *= k; } if (q.Lean > M.Pi / 2) { q.Lean = M.Pi / 2; q.Spin = q.Spin > .8f ? -q.Spin * .28f : 0; } else if (q.Lean < M.Pi / 2) q.Spin += MathF.Sin(MathF.Max(.15f, q.Lean)) * 7 * dt;
            float size = M.Smooth(14, 12.5f, q.Age); var axis = new Vector3(q.Dir.Y, 0, -q.Dir.X); q.M.Items.Clear(); q.M.Add(Matrix4x4.CreateScale(size) * Matrix4x4.CreateFromAxisAngle(axis, q.Lean) * Matrix4x4.CreateRotationY(q.Yaw) * Matrix4x4.CreateTranslation(q.At), new(1, 1, 1, 0));
        }
    }
    IEnumerable<InstancedMesh> StreetMovers() => falling.Select(q => q.M);
}

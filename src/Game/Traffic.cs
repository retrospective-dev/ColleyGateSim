using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Cars that drive on the left, give way, obey signals, follow each other and recover from shunts.
public sealed class Traffic
{
    public sealed class Car(Vehicle v) { public Vehicle V = v; public Path Cur = null!; public Path Lane = null!, Next = null!; public Path? Conn; public float D, Speed, Stun, Wait, YawOff; public Vector2 Off; public int Holding = -1; public float Sw, SwT, SwLeft; public bool Blocked, Gone; }
    readonly Map map; readonly World world; readonly Dictionary<int, Path> lanes = new(); readonly Dictionary<(Path, Path), Path> conns = new(); readonly bool[] usable; public readonly List<Car> Cars = new(); readonly Dictionary<int, List<Car>> busy = new(); readonly Random r = new(11); public int Target = 45; public float Time; public int Completed;
    public static readonly Vector3[] Colours = [new(.78f, .79f, .8f), new(.12f, .12f, .13f), new(.42f, .44f, .47f), new(.9f, .9f, .88f), new(.12f, .2f, .42f), new(.55f, .07f, .08f), new(.25f, .27f, .3f), new(.15f, .33f, .5f), new(.1f, .24f, .17f), new(.75f, .32f, .08f), new(.6f, .55f, .42f)];
    public Traffic(Map m, World w)
    {
        map = m; world = w; usable = m.Edges.Select(e => e.Drivable && e.Len > .5f).ToArray(); bool Outer(int n) => MathF.Abs(m.Nodes[n].X) > m.HX - 40 || MathF.Abs(m.Nodes[n].Y) > m.HZ - 40;
        for (bool ch = true; ch;) { ch = false; for (int i = 0; i < usable.Length; i++) { if (!usable[i]) continue; var e = m.Edges[i]; foreach (int n in new[] { e.a, e.b }) if (!Outer(n) && m.At[n].Count(x => usable[x]) < 2) { usable[i] = false; ch = true; } } } // drop dead ends
    }
    Path Lane(int e, bool fwd)
    {
        int k = e * 2 + (fwd ? 1 : 0); if (lanes.TryGetValue(k, out var p)) return p; var E = map.Edges[e]; var pts = fwd ? E.Pts : E.Pts.Reverse().ToArray(); int A = fwd ? E.a : E.b, B = fwd ? E.b : E.a; float ra = MathF.Min(world.NodeR(A), E.Len * .42f), rb = MathF.Min(world.NodeR(B), E.Len * .42f);
        p = Path.Offset(pts, E.o == 1 ? 0 : E.w / 4, ra, E.Len - rb); p.Edge = e; p.Fwd = fwd; p.To = B; p.Limit = MathF.Min(E.s, E.Rank >= 4 ? 24 : 40) * .447f; return lanes[k] = p;
    }
    Path Connect(Path a, Path b)
    {
        if (conns.TryGetValue((a, b), out var p)) return p; var p0 = a.Pos(a.Len, out var d0); var p1 = b.Pos(0, out var d1); float k = Vector2.Distance(p0, p1) * .42f; var pts = new Vector2[9]; for (int i = 0; i < 9; i++) { float t = i / 8f, u = 1 - t; pts[i] = u * u * u * p0 + 3 * u * u * t * (p0 + d0 * k) + 3 * u * t * t * (p1 - d1 * k) + t * t * t * p1; }
        p = new Path(pts) { Node = a.To }; float turn = MathF.Acos(M.Clamp(Vector2.Dot(d0, d1), -1, 1)); p.Limit = turn > 1.0f ? 5.2f : turn > .4f ? 8 : a.Limit; return conns[(a, b)] = p;
    }
    Path? Choose(Path l)
    {
        var from = map.Edges[l.Edge]; float tot = 0; Path? pick = null;
        foreach (int i in map.At[l.To]) { if (i == l.Edge || !usable[i]) continue; var e = map.Edges[i]; bool f = e.a == l.To; if (!f && e.o == 1) continue; float w = e.n == from.n && e.n != "" ? 5 : e.Rank <= 3 ? 2.2f : .8f; tot += w; if (r.NextDouble() * tot < w) pick = Lane(i, f); }
        return pick;
    }
    bool Assign(Car c, Path lane) { c.Lane = lane; c.Cur = lane; var n = Choose(lane); c.Next = n!; c.Conn = n != null ? Connect(lane, n) : null; return n != null; }
    public Car? Spawn(Vector2 near, float min, float max, Func<Vector2, bool>? hidden = null)
    {
        for (int t = 0; t < 24; t++)
        {
            int i = r.Next(map.Edges.Length); if (!usable[i]) continue; var e = map.Edges[i]; if (e.Rank > 3 && r.NextDouble() < .55) continue; var l = Lane(i, e.o == 1 || r.Next(2) == 0); if (l.Len < 6) continue; float d = (float)r.NextDouble() * (l.Len - 4) + 1; var p = l.Pos(d, out var dir); float q = Vector2.Distance(p, near); if (q < min || q > max || MathF.Abs(p.X) > map.HX - 20 || MathF.Abs(p.Y) > map.HZ - 20) continue;
            if (q < 170 && hidden != null && !hidden(p)) continue; if (Cars.Any(c => Vector2.DistanceSquared(c.V.Pos, p) < 260)) continue; double k = r.NextDouble(); var kind = e.Rank <= 3 && k < .07 ? CarKind.Bus : k < .5 ? CarKind.Hatch : k < .7 ? CarKind.Saloon : k < .87 ? CarKind.Estate : CarKind.Van;
            var v = new Vehicle(Models.Specs[(int)kind], p, M.Yaw(dir), kind == CarKind.Bus ? new(.62f, .06f, .1f) : kind == CarKind.Van && r.Next(3) > 0 ? new(.9f, .9f, .9f) : Colours[r.Next(Colours.Length)]); var c = new Car(v) { D = d, Speed = l.Limit * .7f }; if (!Assign(c, l) && d > l.Len * .5f) continue; v.Snap(map); Cars.Add(c); return c;
        }
        return null;
    }
    public enum Lamp { Red, RedAmber, Green, Amber }
    public Lamp SignalFor(int node, Vector2 heading)
    {
        int m = map.At[node].OrderBy(i => map.Edges[i].Rank).First(); var e = map.Edges[m]; var ax = M.Norm(e.a == node ? e.Pts[1] - e.Pts[0] : e.Pts[^1] - e.Pts[^2]); bool main = MathF.Abs(Vector2.Dot(ax, heading)) > .72f; float t = Time % 36; if (!main) t = (t + 18) % 36; return t < 13 ? Lamp.Green : t < 16 ? Lamp.Amber : t > 34.5f ? Lamp.RedAmber : Lamp.Red;
    }
    void Release(Car c) { if (c.Holding >= 0 && busy.TryGetValue(c.Holding, out var l)) l.Remove(c); c.Holding = -1; }
    bool MayEnter(Car c, float dist)
    {
        int n = c.Lane.To; if (map.At[n].Count(i => map.Edges[i].Drivable) < 3 || c.Holding == n) return true; c.Lane.Pos(c.Lane.Len, out var dir);
        if (world.SignalNodes.Contains(n) && !world.Internal(map.Edges[c.Lane.Edge])) { var s = SignalFor(n, dir); if (s is Lamp.Red or Lamp.RedAmber || s == Lamp.Amber && dist > c.Speed * c.Speed / 9) return false; }
        if (!busy.TryGetValue(n, out var b)) busy[n] = b = new(); if (b.Any(o => o != c && !o.Gone && o.Lane.Edge != c.Lane.Edge && !(o.Cur == o.Lane && o.Next != null && o.Lane.To != n && o.D > o.V.S.Len))) return false;
        if (dist > 9 && c.Speed > 3) return true; int rank = map.Edges[c.Lane.Edge].Rank;
        if (c.Wait < 9 && !world.SignalNodes.Contains(n)) foreach (var o in Cars) if (o != c && o.Cur == o.Lane && o.Lane.To == n && o.Lane.Edge != c.Lane.Edge && map.Edges[o.Lane.Edge].Rank < rank && o.Speed > 1.5f && o.Lane.Len - o.D < 6 + o.Speed * 3.2f) return false;
        Release(c); b.Add(c); c.Holding = n; return true;
    }
    /// Bumper gap to the car that will be ahead of us in the lane we are on or merging into. A strict order, so two cars can't settle side by side.
    float Leader(Car c)
    {
        float best = 999; bool onLane = c.Cur == c.Lane; for (int i = 0; i < Cars.Count; i++)
        {
            var o = Cars[i]; if (o == c || o.Gone || o.Stun > 0) continue; float a, b;
            if (onLane && o.Cur == o.Lane && o.Lane == c.Lane) { a = c.D; b = o.D; } else if (!onLane && o.Next != null && o.Cur != o.Lane && o.Next == c.Next) { a = c.D - c.Cur.Len; b = o.D - o.Cur.Len; } else if (!onLane && o.Cur == o.Lane && o.Lane == c.Next) { a = c.D - c.Cur.Len; b = o.D; } else continue;
            if (b < a || b == a && i > Cars.IndexOf(c)) continue; best = MathF.Min(best, b - a - (c.V.S.Len + o.V.S.Len) / 2);
        }
        return best;
    }
    static bool Oncoming(Vehicle a, Vehicle b, float range) { var d = b.Pos - a.Pos; float f = Vector2.Dot(d, a.F); return f > -4 && f < range && MathF.Abs(Vector2.Dot(d, a.R)) < 8 && Vector2.Dot(a.F, b.F) < -.3f; }
    /// Distance along this car's path to the first thing in the way.
    float Clear(Car c, float look, List<(Vector2 a, Vector2 b, float r, object o)> obs, float side, out object? what)
    {
        what = null;
        float h = c.V.S.Len / 2; int step = 0; Span<int> nearIdx = stackalloc int[48]; int nn = 0; float rad = look + h + 8; for (int i = 0; i < obs.Count && nn < 48; i++) if (!ReferenceEquals(obs[i].o, c.V) && Vector2.DistanceSquared((obs[i].a + obs[i].b) / 2, c.V.Pos) < rad * rad) nearIdx[nn++] = i; if (nn == 0) return 999;
        for (float d = h + .4f; d < h + look; d += 1.1f, step++)
        {
            float s = c.D + d; Path p = c.Cur; if (s > p.Len) { s -= p.Len; if (p == c.Lane && c.Conn != null) { p = c.Conn; if (s > p.Len) { s -= p.Len; p = c.Next; } } else if (p == c.Conn) p = c.Next; else return 999; if (s > p.Len) return 999; } var q = p.Pos(s, out var qd); q += M.RightOf(qd) * side;
            for (int k = 0; k < nn; k++) { var o = obs[nearIdx[k]]; var ab = o.b - o.a; float t = M.Clamp(Vector2.Dot(q - o.a, ab) / MathF.Max(ab.LengthSquared(), 1e-5f), 0, 1); float w = o.r + c.V.S.Wid / 2 - .42f; if (Vector2.DistanceSquared(q, o.a + ab * t) < w * w) { what = o.o; return d - h; } }
        }
        return 999;
    }
    public static (Vector2, Vector2, float, object) Obs(Vehicle v) => (v.Pos - v.F * (v.S.Len / 2 - .5f), v.Pos + v.F * (v.S.Len / 2 - .5f), .9f, v);
    public void Update(float dt, Vector2 focus, List<(Vector2 a, Vector2 b, float r, object o)> extra, Func<Vector2, bool>? hidden)
    {
        Time += dt; for (int i = Cars.Count - 1; i >= 0; i--) { var c = Cars[i]; if (c.Gone || Vector2.Distance(c.V.Pos, focus) > 430) { c.Gone = true; Release(c); Cars.RemoveAt(i); } } if (Cars.Count < Target) Spawn(focus, 60, 380, hidden);
        var obs = new List<(Vector2 a, Vector2 b, float r, object o)>(extra); foreach (var c in Cars) obs.Add(Obs(c.V));
        foreach (var c in Cars)
        {
            if (c.Stun > 0) { c.Stun -= dt; c.V.Slide(map, dt); c.V.Braking = true; if (c.Stun <= 0) { c.Sw = c.SwT = 0; var q = c.Cur.Pos(c.D, out var qd); c.Off = c.V.Pos - q; c.YawOff = M.Wrap(c.V.Yaw - M.Yaw(qd)); c.Speed = 0; if (c.Off.Length() > 9) c.Gone = true; } continue; }
            float want = c.Cur.Limit * (.86f + .14f * ((c.GetHashCode() & 15) / 15f)); if (c.V.S.Kind == CarKind.Bus) want *= .8f; float left = c.Cur.Len - c.D; void Slow(float v, float d) => want = MathF.Min(want, MathF.Sqrt(v * v + 2 * 2.4f * MathF.Max(d, 0)));
            if (c.Cur == c.Lane) { if (c.Conn != null) { Slow(c.Conn.Limit, left); float hl = c.V.S.Len / 2; if (left < 8 + c.Speed * c.Speed / 5 && !MayEnter(c, left)) { Slow(0, left - hl - .8f); if (left - hl < .9f) want = 0; } } } else { Slow(c.Next.Limit, left); Slow(MathF.Sqrt(5 * MathF.Max(c.Next.Len - c.V.S.Len / 2 - 1, .5f)), left); } // able to stop within a short link
            if (c.Conn != null && c.Cur == c.Lane) Slow(MathF.Sqrt(5 * MathF.Max(c.Next.Len - c.V.S.Len / 2 - 1, .5f)), left + c.Conn.Len);
            float look = 5 + c.Speed * c.Speed / 5.5f + c.Speed * .5f, gap = Clear(c, look, obs, c.SwT, out var what); // pull out around anything left standing in the lane, once nothing is coming
            if (c.SwT == 0 && gap < 7 && c.Wait > 1.5f && what is Vehicle st && st.Speed < .2f && !Cars.Any(o => o.V == st) && c.Cur == c.Lane && map.Edges[c.Lane.Edge].o == 0 && !Cars.Any(o => o != c && Oncoming(c.V, o.V, 75)) && Clear(c, 45, obs, 2.9f, out _) > 30) { c.SwT = 2.9f; c.SwLeft = gap + st.S.Len + c.V.S.Len + 3; gap = 999; }
            if (c.SwT > 0 && c.SwLeft <= 0) c.SwT = 0; if (c.SwT > 0 && c.Wait > 6 && what is Vehicle w2 && Cars.Any(o => o.V == w2)) { gap = 999; if (Vector2.Distance(c.V.Pos, focus) > 60) c.Gone = true; } // last resort for a nose-to-nose standoff
            if (gap < 900) { Slow(0, gap - 2.2f); if (gap < 2.2f) want = 0; } float lead = Leader(c); if (lead < 900) { Slow(0, lead - 2); if (lead < 1.8f) want = 0; } c.Blocked = MathF.Min(gap, lead) < 4;
            float acc = M.Clamp((want - c.Speed) / MathF.Max(dt, 1e-3f), -7.5f, c.V.S.Kind == CarKind.Bus ? 1.3f : 2.3f); c.V.Braking = acc < -.6f || c.Speed < .2f; c.Speed = MathF.Max(0, c.Speed + acc * dt); c.Wait = c.Speed < .5f ? c.Wait + dt : 0; if (c.Wait > 45 && Vector2.Distance(c.V.Pos, focus) > 110) c.Gone = true;
            c.D += c.Speed * dt; while (c.D > c.Cur.Len) { c.D -= c.Cur.Len; if (c.Cur == c.Lane) { if (c.Conn == null) { c.Gone = true; break; } c.Cur = c.Conn; } else { Completed++; if (!Assign(c, c.Next)) { } } }
            if (c.Gone) continue; c.SwLeft -= c.Speed * dt; c.Sw += M.Clamp(c.SwT - c.Sw, -c.Speed * .4f * dt, c.Speed * .4f * dt); if (c.SwT > 0) c.Speed = MathF.Min(c.Speed, 5); if (c.Holding >= 0 && c.Cur == c.Lane && c.Lane.To != c.Holding && c.D > c.V.S.Len * .8f) Release(c); float dec = MathF.Exp(-c.Speed * .3f * dt); c.Off *= dec; c.YawOff *= dec;
            var p = c.Cur.Pos(c.D, out var dir); c.V.Vel = dir * c.Speed; c.V.Pos = p + c.Off + M.RightOf(dir) * c.Sw; float yaw = M.Yaw(dir) + c.YawOff + (MathF.Abs(c.SwT - c.Sw) > .1f ? MathF.Sign(c.SwT - c.Sw) * .32f : 0), dy = M.Wrap(yaw - c.V.Yaw), turn = dy * M.Damp(c.Speed * 1.5f / c.V.S.Base * 2.2f + .01f, dt); c.V.Yaw = M.Wrap(c.V.Yaw + turn); c.V.W = 0; c.V.Steer = M.Clamp(dy * 1.4f, -.55f, .55f); c.V.Spin += c.Speed * dt / c.V.S.WheelR; c.V.Body(map, dt);
        }
    }
}

/// Pedestrians walk the pavements, always turning left, so they circle blocks without stepping into the road.
/// What one passer-by is wearing.
public sealed class Kit { public FigureData look; public int outfit, hair; public float seed, wide; }
public sealed class People
{
    public sealed class Ped { public Vector2 Pos, Dir, Push; public float D, Speed, Phase, Scale, Pause, Fall; public Path P = null!; public int Edge, Style; public bool Fwd; public Vector3 Skin, Top, Legs, Hair; public Kit? Kit; }
    readonly Map map; readonly World world; readonly Random r = new(3); public readonly List<Ped> All = new(); public int Target = 60; static readonly Vector3[] Skins = [new(.86f, .66f, .54f), new(.93f, .75f, .64f), new(.55f, .36f, .25f), new(.38f, .24f, .17f), new(.74f, .54f, .4f)];
    public People(Map m, World w) { map = m; world = w; }
    Path Walk(int i, bool f) { var e = map.Edges[i]; var pts = f ? e.Pts : e.Pts.Reverse().ToArray(); int A = f ? e.a : e.b, B = f ? e.b : e.a; float o = e.w / 2 + e.v * .5f, ra = map.At[A].Count > 2 ? MathF.Min(world.NodeR(A) + 1, e.Len * .4f) : 0, rb = map.At[B].Count > 2 ? MathF.Min(world.NodeR(B) + 1, e.Len * .4f) : 0; var raw = new Path(pts); var l = new List<Vector2>(); float end = e.Len - rb; int n = Math.Max(1, (int)((end - ra) / 4)); // hug the kerb where buildings pinch the pavement
        for (int k = 0; k <= n; k++) { var c = raw.Pos(ra + (end - ra) * k / n, out var d); var left = -M.RightOf(d); float q = o; while (q > e.w / 2 + .3f && map.Blocked(c, c + left * (q + .35f))) q -= .25f; l.Add(c + left * q); } return new Path(l); }
    Vector3 C() { var c = Traffic.Colours[r.Next(Traffic.Colours.Length)]; return c * (.5f + (float)r.NextDouble() * .5f); }
    public void Spawn(Vector2 near, float min, float max, Func<Vector2, bool>? hidden)
    {
        for (int t = 0; t < 30; t++)
        { int i = r.Next(map.Edges.Length); var e = map.Edges[i]; if (e.v <= 0 || e.Len < 12) continue; if (Vector2.Distance(e.Pts[0], near) > max + e.Len) continue; bool f = r.Next(2) == 0; var p = Walk(i, f); float d = (float)r.NextDouble() * p.Len; var q = p.Pos(d, out var dir); float s = Vector2.Distance(q, near); if (s < min || s > max || hidden != null && s < 60 && !hidden(q)) continue; if (MathF.Abs(q.X) > map.HX - 20 || MathF.Abs(q.Y) > map.HZ - 20) continue;
            All.Add(new() { P = p, D = d, Edge = i, Fwd = f, Pos = q, Dir = dir, Speed = 1.05f + (float)r.NextDouble() * .6f, Scale = .92f + (float)r.NextDouble() * .15f, Skin = Skins[r.Next(Skins.Length)], Top = C(), Legs = C() * .6f, Style = r.Next(9), Hair = new Vector3(.25f, .17f, .1f) * (float)(r.NextDouble() * 1.6) }); return; }
    }
    public void Update(float dt, Vector2 focus, Func<Vector2, bool>? hidden, IEnumerable<Vehicle> cars)
    {
        All.RemoveAll(p => Vector2.Distance(p.Pos, focus) > 190); if (All.Count < Target) Spawn(focus, 25, 150, hidden); var near = cars.Where(v => v.Speed > 1.2f).ToList();
        foreach (var p in All)
        {
            foreach (var v in near) { var rel = p.Pos - v.Pos; if (rel.LengthSquared() > 200) continue; float a = Vector2.Dot(rel, M.Norm(v.Vel)), l = M.Cross(M.Norm(v.Vel), rel); if (a > -2 && a < 2 + v.S.Len / 2 + v.Speed * .8f && MathF.Abs(l) < v.S.Wid / 2 + .75f && map.SurfaceAt(v.Pos + v.F * 2) != Surf.Road | MathF.Abs(l) < v.S.Wid / 2 + .3f) { p.Push += M.RightOf(M.Norm(v.Vel)) * (l >= 0 ? 1 : -1) * 16 * dt; p.Pause = 1.2f; } } // leap clear
            p.Push *= MathF.Exp(-1.2f * dt); if (p.Push.Length() > 3) p.Push = M.Norm(p.Push) * 3; if (p.Pause > 0) { p.Pause -= dt; } else { p.D += p.Speed * dt; p.Phase += p.Speed * dt * Motion.Rate(0) / p.Scale; }
            if (p.D >= p.P.Len) Turn(p); var q = p.P.Pos(MathF.Min(p.D, p.P.Len), out var dir); var to = q + p.Push; var d = to - p.Pos; float mv = d.Length(); p.Pos += mv > 6 * dt ? d / mv * 6 * dt : d; p.Dir = M.Norm(Vector2.Lerp(p.Dir, dir, M.Damp(6, dt)));
        }
    }
    void Turn(Ped p)
    {
        var e = map.Edges[p.Edge]; int n = p.Fwd ? e.b : e.a; var back = -Dir(p.Edge, p.Fwd, true); float best = 99; int pick = p.Edge; bool pf = !p.Fwd; // sharpest left = first pavement clockwise from where we came
        foreach (int i in map.At[n]) { var q = map.Edges[i]; if (q.v <= 0) continue; foreach (bool f in new[] { true, false }) { if ((f ? q.a : q.b) != n || i == p.Edge && f == !p.Fwd) continue; float a = M.Yaw(Dir(i, f, false)) - M.Yaw(back); while (a <= .001f) a += M.Tau; if (a < best) { best = a; pick = i; pf = f; } } }
        p.Edge = pick; p.Fwd = pf; p.P = Walk(pick, pf); p.D = 0;
    }
    Vector2 Dir(int i, bool f, bool end) { var P = map.Edges[i].Pts; return f ? end ? M.Norm(P[^1] - P[^2]) : M.Norm(P[1] - P[0]) : end ? M.Norm(P[0] - P[1]) : M.Norm(P[^2] - P[^1]); }
}

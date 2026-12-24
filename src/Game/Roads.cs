using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Finds the way through the real road network, for racers and the police.
public sealed class Roads
{
    readonly Map map; readonly float[] cost; readonly int[] from; readonly PriorityQueue<int, float> open = new();
    public Roads(Map m) { map = m; cost = new float[m.Nodes.Length]; from = new int[m.Nodes.Length]; }
    /// The nearest road, how far along it and how far away.
    public (int edge, float s, float d) Nearest(Vector2 p, int rank = 99)
    {
        int best = -1; float bd = 1e18f, bs = 0; for (int i = 0; i < map.Edges.Length; i++)
        { var e = map.Edges[i]; if (!e.Drivable || e.Rank > rank) continue; float at = 0; for (int k = 1; k < e.Pts.Length; k++) { var a = e.Pts[k - 1]; var ab = e.Pts[k] - a; float l = ab.Length(), t = M.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(l * l, 1e-6f), 0, 1), d = Vector2.DistanceSquared(p, a + ab * t); if (d < bd) { bd = d; best = i; bs = at + t * l; } at += l; } }
        return (best, bs, MathF.Sqrt(bd));
    }
    float Weight(Edge e, bool fwd) => e.Len * (e.Rank <= 3 ? 1 : e.Rank == 4 ? 1.1f : 1.3f) * (e.o == 1 && !fwd ? 4 : 1) + 4;
    static IEnumerable<Vector2> Part(Edge e, float a, float b) { var p = new Path(e.Pts); yield return p.Pos(a, out _); float at = 0; var l = new List<Vector2>(); for (int k = 1; k < e.Pts.Length - 1; k++) { at += Vector2.Distance(e.Pts[k - 1], e.Pts[k]); if (at > MathF.Min(a, b) + .1f && at < MathF.Max(a, b) - .1f) l.Add(e.Pts[k]); } if (b < a) l.Reverse(); foreach (var q in l) yield return q; yield return p.Pos(b, out _); }
    /// Points from a to b along the roads. `heading` makes turning round on the spot expensive.
    /// `used` holds the roads already driven, to be avoided, and takes the new ones.
    public List<Vector2>? Points(Vector2 a, Vector2 b, Vector2 heading = default, HashSet<int>? used = null)
    {
        float turn = used != null ? 5000 : 400; int rank = used != null ? 5 : 99; var A = Nearest(a, rank); var B = Nearest(b, rank); if (A.edge < 0) return null; var ea = map.Edges[A.edge]; var eb = map.Edges[B.edge]; new Path(ea.Pts).Pos(A.s, out var dir); float back = heading == default ? 0 : Vector2.Dot(dir, heading);
        if (A.edge == B.edge && (back == 0 || (B.s - A.s) * back >= 0)) return Part(ea, A.s, B.s).ToList();
        Array.Fill(cost, 1e9f); Array.Fill(from, -1); open.Clear(); void Put(int n, float c, int via) { if (c >= cost[n]) return; cost[n] = c; from[n] = via; open.Enqueue(n, c); } Put(ea.a, A.s + (back > .2f ? turn : 0), -2); Put(ea.b, ea.Len - A.s + (back < -.2f ? turn : 0), -2); float ta = B.s, tb = eb.Len - B.s, end = 1e9f;
        while (open.TryDequeue(out int n, out float c)) { if (c > cost[n]) continue; if (c > end) break; if (n == eb.a) end = MathF.Min(end, c + ta); if (n == eb.b) end = MathF.Min(end, c + tb); foreach (int i in map.At[n]) { var e = map.Edges[i]; if (!e.Drivable) continue; bool f = e.a == n; Put(f ? e.b : e.a, c + Weight(e, f) * (used != null && used.Contains(i) ? 8 : 1), i); } }
        bool atA = cost[eb.a] + ta < cost[eb.b] + tb; int cur = atA ? eb.a : eb.b; if (cost[cur] > 9e8f) return null; var legs = new List<(int e, bool f)>(); while (from[cur] >= 0) { var e = map.Edges[from[cur]]; bool f = e.b == cur; legs.Add((from[cur], f)); used?.Add(from[cur]); cur = f ? e.a : e.b; } legs.Reverse();
        var l = new List<Vector2>(); l.AddRange(Part(ea, A.s, cur == ea.a && !(ea.a == ea.b) ? 0 : ea.Len)); foreach (var (i, f) in legs) l.AddRange(f ? map.Edges[i].Pts : map.Edges[i].Pts.Reverse()); l.AddRange(Part(eb, atA ? 0 : eb.Len, B.s)); return l;
    }
    /// Rounds off the corners so that they can be driven.
    public static Path Smooth(List<Vector2> src, float cut = 7)
    {
        var p = new List<Vector2>(); foreach (var q in src) if (p.Count == 0 || Vector2.DistanceSquared(p[^1], q) > .25f) p.Add(q); if (p.Count < 3) return new Path(p); var o = new List<Vector2> { p[0] };
        for (int i = 1; i < p.Count - 1; i++) { Vector2 a = p[i - 1] - p[i], b = p[i + 1] - p[i]; float la = a.Length(), lb = b.Length(), c = MathF.Min(cut, MathF.Min(la, lb) * .48f); var p0 = p[i] + a / la * c; var p2 = p[i] + b / lb * c; for (int k = 0; k <= 4; k++) { float t = k / 4f; o.Add(p0 * (1 - t) * (1 - t) + p[i] * 2 * t * (1 - t) + p2 * t * t); } } o.Add(p[^1]); return new Path(o);
    }
    public Path? Go(Vector2 a, Vector2 b, Vector2 heading = default) => Points(a, b, heading) is { Count: > 1 } l ? Smooth(l) : null;
}

/// Hands on the wheel for a car that isn't the player's: follows a path flat out, brakes for bends, goes round what's in the way and backs out when stuck.
public sealed class Driver(Vehicle v)
{
    public readonly Vehicle V = v; public Path? P; public float D, Lane, Side, Stuck, Back, Top = 30, Skill = 1; public bool Boost; float shift, mark, since; /// Seconds without getting anywhere.
    public float Idle => since;
    public void Follow(Path p) { P = p; D = 0; mark = -1; float bd = 1e9f; for (float s = 0; s < MathF.Min(p.Len, 60); s += 2) { float d = Vector2.DistanceSquared(p.Pos(s, out _), V.Pos); if (d < bd) { bd = d; D = s; } } }
    public void Track() { if (P == null) return; float bd = 1e9f, b = D; for (float s = MathF.Max(0, D - 4); s <= MathF.Min(P.Len, D + 14); s += 1) { float d = Vector2.DistanceSquared(P.Pos(s, out _), V.Pos); if (d < bd) { bd = d; b = s; } } D = b; }
    /// How fast the road ahead allows.
    float Limit(float v)
    {
        float lim = Top; if (P == null) return lim; float reach = 14 + v * v / 16; P.Pos(MathF.Max(0, D), out var d0); for (float s = 4; s < reach && D + s < P.Len; s += 5) { P.Pos(D + s + 5, out var d1); P.Pos(MathF.Max(0, D + s - 5), out d0); float th = MathF.Acos(M.Clamp(Vector2.Dot(d0, d1), -1, 1)); if (th < .06f) continue; float vm = MathF.Max(6.5f, MathF.Sqrt(13.5f * Skill * 10 / th)); lim = MathF.Min(lim, MathF.Sqrt(vm * vm + 2 * 8.5f * MathF.Max(0, s - 4))); }
        return lim;
    }
    public (float throttle, float steer) Think(float dt, Vector2? straightAt, IEnumerable<Vehicle> others, float halfRoad = 3)
    {
        float v = V.Forward, av = MathF.Abs(v); Track(); if (mark < 0 || D > mark + 5) { mark = D; since = 0; } else since += dt; Vector2 aim; float lim = Top; if (straightAt is { } q) aim = q; else if (P != null) { aim = P.Pos(MathF.Min(P.Len, D + 5.5f + av * .42f), out var dir) + M.RightOf(dir) * (Lane + shift); lim = Limit(av); } else return (0, 0);
        // whatever is ahead: pick a side and go round
        float want = 0; foreach (var o in others) { if (o == V) continue; var rel = o.Pos - V.Pos; float ah = Vector2.Dot(rel, V.F), la = Vector2.Dot(rel, V.R); if (ah < 0 || ah > 9 + av * 1.2f || MathF.Abs(la) > 2.6f) continue; float close = av - Vector2.Dot(o.Vel, V.F); if (close < 1) continue; float s = la + Lane > 0 ? -1 : 1; want = s * MathF.Max(2.5f, halfRoad * .7f) - Lane; if (ah < 6 + close * .5f && MathF.Abs(la) < 1.6f) lim = MathF.Min(lim, MathF.Max(5, av - close * .55f)); if (straightAt != null) aim += V.R * s * 2.4f; }
        shift += M.Clamp(want - shift, -5 * dt, 5 * dt); float off = M.Wrap(M.Yaw(aim - V.Pos) - V.Yaw), steer = M.Clamp(off * 2.3f, -1, 1); if (straightAt != null && MathF.Abs(off) > .7f) lim = MathF.Min(lim, 9);
        if (Back > 0) { Back -= dt; return (-1, -steer); } Stuck = av < 1.3f && lim > 3 ? Stuck + dt : 0; if (Stuck > 1.1f) { Stuck = 0; Back = 1.3f; }
        return (av > lim + 1.2f ? -M.Clamp((av - lim) * .4f, .2f, 1) : av > lim ? 0 : 1, steer);
    }
}

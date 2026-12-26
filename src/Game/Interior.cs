using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// The inside of one building, or of one shop in a row: rooms, stairs, furniture and what you can walk on.
/// Made up from the real footprint, always the same way for the same building, so everyone in a shared game sees the same rooms.
public sealed partial class Interior
{
    public const float Radius = .24f; const float OuterT = .1f, PartT = .05f, StairW = .9f;
    /// One side of a room. Src is the outside wall it lies on, -1 for a wall shared with next door, and -2 or less for an inside wall.
    public readonly record struct Side(Vector2 A, Vector2 B, int Src, float S0) { public Vector2 D => M.Norm(B - A); public float Len => Vector2.Distance(A, B); public Vector2 In { get { var d = D; return new(d.Y, -d.X); } } public float T => Src <= -2 ? PartT : OuterT; }
    public sealed class Gap { public Vector2 At, D; public float W, Top; public int Part; }
    public sealed class Room { public List<Side> S = new(); public int Level; public string Use = ""; public Vector2[] In = []; public float Area; public bool Front, Stairs, Corridor; public Vector2 Mid { get { var c = Vector2.Zero; foreach (var p in In) c += p; return c / In.Length; } } }
    /// Oriented rectangle on the floor.
    public readonly record struct Rect(Vector2 C, Vector2 U, float Hu, float Hv)
    {
        public Vector2 V => new(-U.Y, U.X); public Vector2 Corner(int i) => C + U * ((i & 1) == 0 ? -Hu : Hu) + V * ((i & 2) == 0 ? -Hv : Hv);
        public bool Hits(Rect o, float pad = 0) { return !Apart(this, o) && !Apart(o, this); bool Apart(Rect a, Rect b) { foreach (var (ax, h) in new[] { (a.U, a.Hu), (a.V, a.Hv) }) { float c = Vector2.Dot(b.C - a.C, ax), e = MathF.Abs(Vector2.Dot(b.U, ax)) * b.Hu + MathF.Abs(Vector2.Dot(b.V, ax)) * b.Hv; if (MathF.Abs(c) >= h + e + pad) return true; } return false; } }
        public bool Has(Vector2 p) => MathF.Abs(Vector2.Dot(p - C, U)) <= Hu && MathF.Abs(Vector2.Dot(p - C, V)) <= Hv;
    }
    public readonly struct Wall(Vector2 a, Vector2 b, float lo, float hi) { public readonly Vector2 A = a, B = b; public readonly float Lo = lo, Hi = hi; }
    public sealed class Item { public float Tall; public Rect R; public int Level; public float Lo, Hi; public Room Room = null!; public Action<MeshBuilder> Draw = _ => { }; }
    public sealed class Leaf { public DoorRef Ref; public float Open; public bool Want, Locked; }

    public readonly Shell Shell; public readonly Vector2[] P; public readonly List<Room> Rooms = new(); public readonly List<float> Floors = new(), Tops = new(); public readonly List<Leaf> Doors = new(); public readonly List<Item> Items = new(); public readonly List<Gap> Gaps = new(); readonly List<Side> outline;
    public Vector2 StairAt, StairU, StairV; public float Run; public readonly string Kind; readonly Random r; readonly List<Wall> walls = new(); readonly List<(Room room, Wall w, int leaf)> doorWalls = new(); int parts = -2; Vector2 axis; public string Name = "";
    readonly bool open; public readonly int Attempt;
    Interior(Shell s, List<Side> outline, IEnumerable<DoorRef> doors, int attempt)
    {
        Shell = s; Attempt = attempt; open = attempt >= 10; this.outline = outline; P = outline.Select(e => e.A).ToArray(); var c = Vector2.Zero; foreach (var p in P) c += p; c /= P.Length; r = new((int)(c.X * 173 + c.Y * 811) ^ s.Id * 7919 ^ attempt * 104729);
        foreach (var d in doors) if (outline.Any(e => On(e, d.Door))) Doors.Add(new() { Ref = d }); Kind = Theme();
        var main = Doors.OrderBy(d => d.Ref.Door.Kind).FirstOrDefault(); axis = main != null ? s.Dir(main.Ref.Door.Edge) : outline.MaxBy(e => e.Len).D; Plan(); Furnish(); Check(); Dress();
    }
    static bool On(Side e, Opening h) => e.Src == h.Edge && h.Mid > e.S0 && h.Mid < e.S0 + e.Len;

    // ---- dividing a row of shops
    public static Interior For(World w, DoorRef door)
    {
        var s = door.Shell; int n = s.P.Length; var units = new List<List<Side>> { Enumerable.Range(0, n).Where(i => s.Len(i) > .01f).Select(i => new Side(s.P[i], s.P[(i + 1) % n], i, 0)).ToList() }; var doors = s.Holes.Where(h => h.IsDoor).Select(h => new DoorRef(s, h, s.At(h.Edge, h.Mid), s.Out(h.Edge))).ToList();
        foreach (var (edge, at) in s.Cuts) for (int u = 0; u < units.Count; u++)
        {
            if (!units[u].Any(e => e.Src == edge && at > e.S0 + .5f && at < e.S0 + e.Len - .5f)) continue; if (Cut(units[u], s.At(edge, at), s.Out(edge), -1) is not { } c) break;
            bool Has(List<Side> q) => MathF.Abs(AreaOf(q)) > 10 && doors.Any(d => q.Any(e => On(e, d.Door))); if (Has(c.a) && Has(c.b) && !Slices(s, units[u], s.At(edge, at), s.Out(edge), true)) { units[u] = c.a; units.Add(c.b); } break;
        }
        var unit = units.First(u => u.Any(e => On(e, door.Door))); Interior? q = null; for (int k = 0; k < 14; k++) { q = new(s, unit, doors, k); if (q.Stuck == 0 && q.Sound) break; } if (!q!.Sound && s.Cuts.Count > 0 && s.B.k == "house") { var all = Enumerable.Range(0, n).Where(i => s.Len(i) > .01f).Select(i => new Side(s.P[i], s.P[(i + 1) % n], i, 0)).ToList(); for (int k = 0; k < 14; k++) { q = new(s, all, doors, k); if (q.Stuck == 0) break; } } /* too awkward a corner to share out */ if (q!.Stuck > 0) foreach (var d in q.Doors) d.Locked = q.lostDoors.Contains(d); return q;
    }
    static float AreaOf(List<Side> q) { float a = 0; foreach (var e in q) a += M.Cross(e.A, e.B); return a / 2; }
    /// Would a line pass through a door or window?
    static bool Slices(Shell s, List<Side> q, Vector2 c, Vector2 u, bool doorsOnly) { foreach (var h in s.Holes) { if (doorsOnly && !h.IsDoor || !q.Any(e => On(e, h))) continue; Vector2 a = s.At(h.Edge, h.S0 - .14f), b = s.At(h.Edge, h.S1 + .14f); if (M.Cross(u, a - c) * M.Cross(u, b - c) < 0) return true; } return false; }
    /// Splits a room along a line. Null unless the line crosses it exactly once.
    static (List<Side> a, List<Side> b, Vector2 p, Vector2 q)? Cut(List<Side> s, Vector2 c, Vector2 u, int tag)
    {
        List<Side> a = new(), b = new(); var x = new List<Vector2>(); foreach (var e in s) if (MathF.Abs(M.Cross(u, e.A - c)) < .04f) return null;
        foreach (var e in s)
        {
            float da = M.Cross(u, e.A - c), db = M.Cross(u, e.B - c); if (da * db > 0) { (da > 0 ? a : b).Add(e); continue; } float t = da / (da - db); var p = Vector2.Lerp(e.A, e.B, t); x.Add(p); if (x.Count > 2) return null; var first = new Side(e.A, p, e.Src, e.S0); var second = new Side(p, e.B, e.Src, e.S0 + e.Len * t);
            // the new wall joins the two crossings
            if (da > 0) { a.Add(first); a.Add(default); b.Add(second); } else { b.Add(first); b.Add(default); a.Add(second); }
        }
        if (x.Count != 2) return null; void Close(List<Side> l) { int i = l.FindIndex(e => e.A == default && e.B == default && e.S0 == 0 && e.Src == 0); l[i] = new(l[(i - 1 + l.Count) % l.Count].B, l[(i + 1) % l.Count].A, tag, 0); } Close(a); Close(b); return (a, b, x[0], x[1]);
    }
    /// Room outline moved in by the thickness of each wall.
    static Vector2[] Inset(List<Side> s)
    {
        var o = new Vector2[s.Count]; for (int i = 0; i < o.Length; i++)
        { var e = s[i]; var q = s[(i - 1 + o.Length) % o.Length]; Vector2 p0 = e.A + e.In * e.T, p1 = e.A + q.In * q.T; float k = M.Cross(q.D, e.D); o[i] = MathF.Abs(k) < .08f ? (p0 + p1) / 2 : p1 + q.D * (M.Cross(p0 - p1, e.D) / k); if (Vector2.Distance(o[i], e.A) > .5f) o[i] = e.A + M.Norm(e.In + q.In) * .12f; }
        return o;
    }

    // ---- what kind of place it is
    string Theme()
    {
        var on = Doors.SelectMany(d => Shell.B.Signs.Where(g => g.edge == d.Ref.Door.Edge)).Select(g => g.name).ToList(); if (Shell.Cuts.Count > 0) foreach (var d in Doors) { var g = Shell.B.Signs.Where(x => x.edge == d.Ref.Door.Edge).ToList(); int units = Shell.Cuts.Count(c => c.edge == d.Ref.Door.Edge) + 1, u = (int)(d.Ref.Door.Mid / Shell.Len(d.Ref.Door.Edge) * units); if (g.Count > 0) { on = u < g.Count ? [g[u].name] : []; break; } }
        if (Shell.Names is { } names) { var d = Doors.FirstOrDefault(d => d.Ref.Door.Edge == Shell.Cuts[0].edge); on = [names[d == null ? ^1 : Math.Min(names.Length - 1, Shell.Cuts.Count(c => c.s < d.Ref.Door.Mid))]]; }
        Name = on.FirstOrDefault() ?? (Shell.Cuts.Count == 0 ? Shell.B.Signs.FirstOrDefault().name : null) ?? ""; if (Shell.B.Signs.Any(g => g.name == "The Merry Puddler") && Doors.Any(d => d.Ref.Door.S0 > 6 && d.Ref.Door.Floor == Shell.Floor)) { Name = "The Merry Puddler"; return "pub"; } string t = " " + Name.ToLowerInvariant() + " "; bool Has(params string[] w) => w.Any(t.Contains);
        if (Has("church", "chapel", "gospel", "mosque", "temple")) return "church"; if (Has("cradley nick")) return "office"; if (Has("batter", "cob father")) return "takeaway"; if (Has("legless")) return "pub"; if (Has("cut above")) return "salon"; if (Has("insert coin")) return "games"; if (Has("school", "academy", "college", "nursery", "pre-school")) return "school"; if (Shell.B.k == "civic") return "hall"; if (Shell.B.k is "flats") return "flats"; if (Shell.B.k == "garage") return "garage";
        if (Has(" inn ", " arms ", " pub ", "side of bacon", "merry puddler", "tavern", "ale ", " bar ", "witch", "social club", "working men")) return "pub"; if (Has("groom", "barber", "hair", "beauty", "nail", "salon", "tan")) return "salon"; if (Has("nan's kettle", "ices", "pizza", "grill", "balti", "chop", "fish", "kebab", "chicken", "chinese", "cafe", "sandwich", "bak", "tandoori", "curry", "kitchen", "burger")) return "takeaway";
        if (Has("pixel", "geek", "repair", "comput", "phone", "game", "tech")) return "games"; if (Has("supermarket", "tesco", "co-op", "greengrocer", "butcher", "wines", "florist", "sweets", "lidl", "aldi", "spar", "asda", "convenience", "news", "store", "off licen", "market", "pharmacy", "chemist")) return "market"; if (Shell.B.k == "shop") return "shop"; if (Shell.B.k == "shed") return Name != "" && Has("gym", "fitness") ? "hall" : "works"; return "home";
    }
    bool Homely => Kind is "home" or "flats"; bool Trade => Kind is "shop" or "market" or "games" or "salon" or "takeaway" or "pub";

    // ---- walls and stairs
    public Rect StairRect(float extra = 0) => new(StairAt + StairU * Run / 2 + StairV * StairW / 2, StairU, Run / 2 + extra, StairW / 2);
    Rect Mat(DoorRef d, float deep) => new(d.At - d.Out * deep / 2, new(d.Out.Y, -d.Out.X), d.Door.Width / 2 + .05f, deep / 2);
    void Plan()
    {
        float y0 = Doors.Count > 0 ? Doors.OrderBy(d => d.Ref.Door.Kind).First().Ref.Door.Floor : Shell.Floor, eave = Shell.Eave - .05f; Floors.Add(y0); int want = Kind is "works" or "garage" or "church" ? 1 : Math.Max(1, Shell.B.f); if (Shell.B.Signs.Any(g => g.name == "The Merry Puddler")) want = 2;
        for (int k = 1; k < want; k++) { float y = MathF.Max(Shell.Floor + k * Shell.Storey, Floors[^1] + 2.4f); if (y + 2.0f > eave) break; Floors.Add(y); }
        // a middle corridor for the big blocks, the same on every floor
        float area = MathF.Abs(AreaOf(outline)); (Vector2 c, Vector2 u)? hallA = null, hallB = null; Rect hall = default; if (!open && area > 170 && (Kind is "flats" or "school" or "hall" || Kind == "home" && area > 230)) FindHall(ref hallA, ref hallB, ref hall);
        if (Floors.Count > 1 && (Attempt >= 12 || !FindStairs(hall))) Floors.RemoveRange(1, Floors.Count - 1);
        for (int k = 0; k < Floors.Count; k++) Tops.Add(k + 1 < Floors.Count ? Floors[k + 1] - .22f : Math.Clamp(eave, Floors[k] + 1.98f, Floors[k] + (Kind is "works" or "church" ? 9 : Trade && k == 0 ? 2.9f : 2.45f)));
        for (int k = 0; k < Floors.Count; k++)
        {
            var todo = new Stack<Room>(); if (hallA is { } h1 && hallB is { } h2 && Cut(outline, h1.c, h1.u, --parts) is { } c1) { int t1 = parts; var rest = Whichever(c1, hall.C, out var side1); if (Cut(rest, h2.c, h2.u, --parts) is { } c2) { int t2 = parts; var mid = Whichever(c2, hall.C, out var side2); Rooms.Add(new() { S = mid, Level = k, Corridor = true }); Row(side1, k, t1, hall.U); Row(side2, k, t2, hall.U); } else todo.Push(new() { S = outline, Level = k }); }
            else todo.Push(new() { S = outline, Level = k });
            while (todo.Count > 0) { var q = todo.Pop(); if (Divide(q, k) is { } two) { todo.Push(two.Item1); todo.Push(two.Item2); } else Rooms.Add(q); }
        }
        foreach (var q in Rooms) { q.In = Inset(q.S); q.Area = MathF.Abs(AreaOf(q.S)); q.Stairs = Floors.Count > 1 && World.Within(q.S.Select(e => e.A).ToArray(), StairRect().C); q.Front = q.Level == 0 && Doors.Any(d => q.S.Any(e => On(e, d.Ref.Door))); }
        Uses(); foreach (var q in Rooms) Walls(q); StairWalls();
    }
    static List<Side> Whichever((List<Side> a, List<Side> b, Vector2, Vector2) c, Vector2 p, out List<Side> other) { bool a = World.Within(c.a.Select(e => e.A).ToArray(), p); other = a ? c.b : c.a; return a ? c.a : c.b; }
    void FindHall(ref (Vector2, Vector2)? a, ref (Vector2, Vector2)? b, ref Rect hall)
    {
        var u = outline.MaxBy(e => e.Len).D; var v = new Vector2(-u.Y, u.X); float lo = P.Min(p => Vector2.Dot(p, v)), hi = P.Max(p => Vector2.Dot(p, v)), l0 = P.Min(p => Vector2.Dot(p, u)), l1 = P.Max(p => Vector2.Dot(p, u)); const float w = 2.1f;
        foreach (float f in new[] { .5f, .42f, .58f, .35f, .65f }) { float m = M.Lerp(lo, hi, f); if (m - w / 2 - lo < 2.6f || hi - m - w / 2 < 2.6f) continue; Vector2 ca = v * (m - w / 2) + u * l0, cb = v * (m + w / 2) + u * l0; if (Cut(outline, ca, u, -99) is not { } c1 || Cut(outline, cb, u, -99) is not { } c2 || Slices(Shell, outline, ca, u, false) || Slices(Shell, outline, cb, u, false)) continue; float s0 = MathF.Max(MathF.Min(Vector2.Dot(c1.p, u), Vector2.Dot(c1.q, u)), MathF.Min(Vector2.Dot(c2.p, u), Vector2.Dot(c2.q, u))), s1 = MathF.Min(MathF.Max(Vector2.Dot(c1.p, u), Vector2.Dot(c1.q, u)), MathF.Max(Vector2.Dot(c2.p, u), Vector2.Dot(c2.q, u))); if (s1 - s0 < 8) continue; a = (ca, u); b = (cb, u); hall = new(u * (s0 + s1) / 2 + v * m, u, (s1 - s0) / 2, w / 2); return; }
    }
    bool Fits(Vector2[] poly, Rect q) { for (int i = 0; i < 4; i++) if (!World.Within(poly, q.Corner(i))) return false; for (int i = 0; i < poly.Length; i++) { Vector2 a = poly[i], b = poly[(i + 1) % poly.Length]; if (q.Has(a)) return false; for (int k = 0; k < 4; k++) { var c = q.Corner(new[] { 0, 1, 3, 2 }[k]); var d = q.Corner(new[] { 1, 3, 2, 0 }[k]); if (M.Cross(b - a, c - a) * M.Cross(b - a, d - a) < 0 && M.Cross(d - c, a - c) * M.Cross(d - c, b - c) < 0) return false; } } return true; }
    bool FindStairs(Rect hall)
    {
        var inner = Inset(outline); float rise = Floors.Zip(Floors.Skip(1), (a, b) => b - a).Max(), best = -1e9f; (Vector2, Vector2, Vector2, float) pick = default; bool wide = Floors.Count > 2;
        foreach (float run in new[] { 3.1f, 2.6f, 2.15f })
        {
            void Try(Vector2 a, Vector2 d, Vector2 n, float len, float bonus)
            {
                for (float s = .85f; s + run + .85f <= len; s += .35f) foreach (bool back in new[] { false, true })
                { var u = back ? -d : d; var at = a + d * (back ? s + run : s); var zone = new Rect(at + u * run / 2 + n * (wide ? .85f : StairW / 2), u, run / 2 + .82f, (wide ? .85f : StairW / 2) - .015f); if (!Fits(inner, zone) || Doors.Any(q => new Rect(at + u * run / 2 + n * StairW / 2, u, run / 2 + .1f, StairW / 2).Hits(Mat(q.Ref, 1.0f)))) continue; float sc = bonus + run + (float)r.NextDouble() * 1.5f - (Doors.Count > 0 ? Vector2.Distance(at, Doors[0].Ref.At) * (Trade ? -.25f : .12f) : 0); foreach (var h in Shell.Holes) if (!h.IsDoor && zone.Hits(new(Shell.At(h.Edge, h.Mid), Shell.Dir(h.Edge), h.Width / 2, .15f))) sc -= 1.2f; if (sc > best) { best = sc; pick = (at, u, n, run); } }
            }
            if (hall.Hu > 0) { foreach (int k in new[] { -1, 1 }) Try(hall.C - hall.U * hall.Hu + hall.V * k * (hall.Hv - PartT), hall.U, -hall.V * k, hall.Hu * 2, 5); } else for (int i = 0; i < inner.Length; i++) { Vector2 a = inner[i], b = inner[(i + 1) % inner.Length]; float l = Vector2.Distance(a, b); if (l > run + 1.7f) Try(a + outline[i].In * .005f, M.Norm(b - a), outline[i].In, l, 0); }
            if (best > -1e8f) { (StairAt, StairU, StairV, Run) = pick; return true; }
        }
        return false;
    }
    /// Floor that must stay in one room so the stairs can be used.
    Rect StairZone => Floors.Count > 2 ? new(StairAt + StairU * Run / 2 + StairV * .85f, StairU, Run / 2 + .82f, .85f) : StairRect(.82f);
    float Biggest(int level) => Homely || level > 0 && Trade ? 17 : Kind switch { "school" => 60, "hall" => 70, "works" => 1e9f, "garage" => 1e9f, "church" => 1e9f, _ => 1e9f };
    (Room, Room)? Divide(Room q, int level)
    {
        if (open) return null; float area = MathF.Abs(AreaOf(q.S)); bool shopFront = level == 0 && (Trade || Kind is "hall" or "works") && q.S == outline && area > (Kind == "works" ? 180 : 32); if (!shopFront && area < Biggest(level)) return null; if (Kind == "works" && !shopFront) return null; if (area < 11) return null;
        var v = new Vector2(-axis.Y, axis.X); var poly = q.S.Select(e => e.A).ToArray(); float best = -1e9f; (List<Side> a, List<Side> b, Vector2 p, Vector2 q)? pick = null; Gap? gap = null;
        foreach (var u in shopFront ? [axis] : new[] { axis, v })
        {
            var n = new Vector2(-u.Y, u.X); float lo = poly.Min(p => Vector2.Dot(p, n)), hi = poly.Max(p => Vector2.Dot(p, n)); if (hi - lo < 3.4f) continue; float front = Doors.Count > 0 ? Vector2.Dot(Doors[0].Ref.At, n) : lo; bool flip = front - lo > hi - front; float goal = shopFront ? Kind == "works" ? .16f : .68f : .5f; if (shopFront && (Kind == "works" ? !flip : flip)) goal = 1 - goal;
            for (int i = 0; i < 13; i++)
            {
                float f = .14f + i * .06f, at = M.Lerp(lo, hi, f); var c = n * at; if (Floors.Count > 1) { var z = StairZone; float d = MathF.Abs(Vector2.Dot(z.C, n) - at), e = MathF.Abs(Vector2.Dot(z.U, n)) * z.Hu + MathF.Abs(Vector2.Dot(z.V, n)) * z.Hv; if (d < e + .06f) continue; }
                if (Cut(q.S, c, u, parts - 1) is not { } t || Slices(Shell, q.S, c, u, false)) continue; if (level == 0 && Doors.Any(d => new Rect((t.p + t.q) / 2, M.Norm(t.q - t.p), Vector2.Distance(t.p, t.q) / 2, .05f).Hits(Mat(d.Ref, .95f)))) continue; float aa = MathF.Abs(AreaOf(t.a)), ab = MathF.Abs(AreaOf(t.b)); if (MathF.Min(aa, ab) < 4 || MathF.Min(at - lo, hi - at) < 1.6f) continue; if (Gaps.Any(g => q.S.Any(e => e.Src == g.Part && MathF.Abs(M.Cross(e.D, g.At - e.A)) < .1f) && MathF.Abs(Vector2.Dot(g.At, n) - at) < MathF.Abs(Vector2.Dot(g.D, n)) * g.W / 2 + .25f + MathF.Abs(M.Cross(g.D, n)) * .75f)) continue;
                float sc = -MathF.Abs(f - goal) * 6 - Skinny(t.a) - Skinny(t.b) + (float)r.NextDouble() * 1.2f; if (sc <= best) continue; if (Opening(t.p, t.q, level, parts - 1, t.a, t.b) is not { } g2) continue; best = sc; pick = t; gap = g2;
            }
        }
        if (pick is not { } w) return null; parts--; Gaps.Add(gap!); return (new() { S = w.a, Level = level }, new() { S = w.b, Level = level });
    }
    static float Skinny(List<Side> s) { float a = MathF.Abs(AreaOf(s)), l = s.Sum(e => e.Len); return MathF.Max(0, l * l / (16 * a) - 1) * 3; }
    /// Finds a place for a doorway in a new inside wall, clear of the stairs and other doors.
    Gap? Opening(Vector2 a, Vector2 b, int level, int part, List<Side> one, List<Side> two)
    {
        float l = Vector2.Distance(a, b), w = Kind is "works" or "hall" or "school" ? 1.1f : .86f; if (l < w + .5f) return null; var d = M.Norm(b - a); int n = Math.Max(1, (int)((l - w - .5f) / .25f)), from = r.Next(n);
        for (int i = 0; i < n; i++) { var at = a + d * (.25f + w / 2 + (from + i) % n * .25f); if (Usable(at, d, w) && (Roomy(one, at, d, w) && Roomy(two, at, d, w))) return new() { At = at, D = d, W = w, Part = part, Top = MathF.Min(Floors[level] + 2.02f, Floors[level] + 1.96f) }; } return null;
    }
    /// Room to stand on this side of a doorway.
    bool Roomy(List<Side> q, Vector2 at, Vector2 d, float w) { var poly = Inset(q); var n = new Vector2(-d.Y, d.X); return Fits(poly, new(at + n * .47f, d, w / 2 - .04f, .38f)) || Fits(poly, new(at - n * .47f, d, w / 2 - .04f, .38f)); }
    bool Usable(Vector2 at, Vector2 d, float w) { var mat = new Rect(at, d, w / 2, .62f); return (Floors.Count < 2 || !mat.Hits(StairRect(.05f))) && !Gaps.Any(g => g.Part != -1 && Vector2.Distance(g.At, at) < .01f); }
    /// Rooms along one side of a corridor, each with its own door to it.
    void Row(List<Side> s, int level, int tag, Vector2 u)
    {
        var done = new List<List<Side>>(); var todo = new Stack<List<Side>>(); todo.Push(s); while (todo.Count > 0)
        {
            var q = todo.Pop(); float lo = q.Min(e => Vector2.Dot(e.A, u)), hi = q.Max(e => Vector2.Dot(e.A, u)), goal = Kind is "school" or "hall" ? 8.5f : 4.6f; (List<Side> a, List<Side> b, Vector2, Vector2)? cut = null; float best = 1e9f; if (hi - lo > goal * 1.35f) for (float x = lo + 2.4f; x < hi - 2.4f; x += .3f) { float n = MathF.Round((x - lo) / goal), sc = n < 1 ? 9 : MathF.Abs(x - lo - n * goal); if (sc >= best || Cut(q, u * x, new(-u.Y, u.X), parts - 1) is not { } c || Slices(Shell, q, u * x, new(-u.Y, u.X), false) || !Door(c.a) || !Door(c.b)) continue; best = sc; cut = c; }
            if (cut is { } k) { parts--; todo.Push(k.a); todo.Push(k.b); } else done.Add(q);
        }
        bool Door(List<Side> q) => q.Any(e => e.Src == tag && e.Len > 1.4f && Spot(q, e) != null); Vector2? Spot(List<Side> q, Side e) { for (float x = .7f; x <= e.Len - .7f; x += .2f) { var p = e.A + e.D * x; if (Usable(p, e.D, .9f) && Roomy(q, p, e.D, .9f)) return p; } return null; }
        foreach (var q in done) { foreach (var e in q.Where(e => e.Src == tag).OrderByDescending(e => e.Len)) if (Spot(q, e) is { } p) { Gaps.Add(new() { At = p, D = e.D, W = .9f, Part = tag, Top = Floors[level] + 1.98f }); break; } Rooms.Add(new() { S = q, Level = level }); }
    }
    void Uses()
    {
        for (int k = 0; k < Floors.Count; k++)
        {
            var on = Rooms.Where(q => q.Level == k).OrderByDescending(q => q.Area).ToList(); bool home = Homely || Trade && k > 0; foreach (var q in on.Where(q => q.Corridor)) q.Use = "corridor"; on.RemoveAll(q => q.Corridor);
            if (!home) { var main = on.FirstOrDefault(q => q.Front) ?? on.FirstOrDefault(); int n = 0; foreach (var q in on) q.Use = q == main && k == 0 ? Kind : Kind switch { "school" => q.Area > 22 ? "class" : "office", "hall" => q.Area > 45 ? "hall" : "office", "office" => "cell", "works" => q.Area > 60 ? "works" : "office", "takeaway" or "pub" => n++ == 0 ? "kitchen" : "store", _ => "store" }; if (Kind == "school" && main != null && main.Area > 22) main.Use = "class"; continue; }
            if (Kind == "flats") { string[] cycle = ["living", "kitchen", "bed", "bath", "bed"]; int i = 0; foreach (var q in on) q.Use = q.Area < 7 ? "bath" : cycle[i++ % 5]; continue; }
            bool alone = Floors.Count == 1 || Trade; var left = new List<Room>(on); void Give(string use, Room? q) { if (q == null) return; q.Use = use; left.Remove(q); }
            if (on.Count == 1) { on[0].Use = k == 0 ? alone ? "studio" : "openplan" : "bed"; continue; }
            foreach (var q in on) if (q.Stairs && q.Area < 13 || k == 0 && q.Front && q.Area < 7) Give("landing", q); if (k == 0 || alone) { Give("living", left.FirstOrDefault(q => q.Front) ?? left.FirstOrDefault()); Give("kitchen", left.LastOrDefault(q => q.Area > 6) ?? left.FirstOrDefault()); } if (k > 0 || alone) Give("bath", left.LastOrDefault());
            string[] more = k == 0 && !alone ? ["dining", "office", "living", "bed", "bath", "games", "bed", "kitchen"] : ["bed", "bed", "bed", "office", "bed", "bath", "bed", "living"]; int m = 0; foreach (var q in left.ToArray()) q.Use = q.Area < 5.5f ? "store" : more[m++ % more.Length];
        }
    }
    /// Openings along one side of a room, as distances from where its inner face starts.
    public List<(float a, float b, float y0, float y1, Opening? hole, Gap? gap)> Openings(Room q, int i)
    {
        var e = q.S[i]; var a = q.In[i]; var d = e.D; float off = Vector2.Dot(a - e.A, d); float lo = Floors[q.Level], hi = Tops[q.Level]; var l = new List<(float, float, float, float, Opening?, Gap?)>(); float len = Vector2.Dot(q.In[(i + 1) % q.In.Length] - a, d);
        if (e.Src >= 0) foreach (var h in Shell.Holes) { if (h.Edge != e.Src || h.Y1 < lo + .3f || h.Y0 > hi - .2f || h.IsDoor && q.Level > 0) continue; float s0 = MathF.Max(.02f, h.S0 - e.S0 - off), s1 = MathF.Min(len - .02f, h.S1 - e.S0 - off); if (s1 - s0 > .15f) l.Add((s0, s1, h.IsDoor ? lo : MathF.Max(h.Y0, lo + .05f), MathF.Min(h.Y1, hi - .02f), h, null)); }
        if (e.Src <= -2) foreach (var g in Gaps) if (g.Part == e.Src) { float s = Vector2.Dot(g.At - e.A, d); if (s > 0 && s < e.Len && MathF.Abs(Vector2.Dot(g.At - e.A, e.In)) < .1f) l.Add((MathF.Max(0, s - g.W / 2 - off), MathF.Min(len, s + g.W / 2 - off), lo, MathF.Min(g.Top, hi - .02f), null, g)); }
        l.Sort((x, y) => x.Item1.CompareTo(y.Item1)); return l;
    }
    void Walls(Room q)
    {
        float lo = Floors[q.Level] - .35f, hi = q.Level + 1 < Floors.Count ? Floors[q.Level + 1] - .35f : 1e6f; if (q.Level == 0) lo = -1e6f; int n = q.S.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = q.In[i], b = q.In[(i + 1) % n], d = q.S[i].D, o = -q.S[i].In * q.S[i].T; float at = 0, len = Vector2.Dot(b - a, d); foreach (var h in Openings(q, i))
            {
                if (h.hole is { IsDoor: false }) continue; if (h.a > at) walls.Add(new(a + d * at, a + d * h.a, lo, hi)); foreach (float s in new[] { h.a, h.b }) walls.Add(new(a + d * s, a + d * s + o, lo, hi)); at = h.b; if (h.hole is { } x) doorWalls.Add((q, new(a + d * h.a, a + d * h.b, lo, hi), Doors.FindIndex(z => z.Ref.Door == x)));
            }
            if (len > at) walls.Add(new(a + d * at, b, lo, hi));
        }
    }
    void StairWalls()
    {
        for (int j = 0; j + 1 < Floors.Count; j++) { float lo = Floors[j] - .35f, hi = Floors[j + 1] - .35f; Vector2 a = StairAt + StairV * StairW, b = a + StairU * Run; walls.Add(new(a, b, j == 0 ? -1e6f : lo, hi)); if (j == 0) walls.Add(new(StairAt + StairU * Run, b, -1e6f, hi - .3f)); if (j + 2 == Floors.Count) { walls.Add(new(a, b, hi, 1e6f)); walls.Add(new(StairAt, a, hi, 1e6f)); } }
    }

    // ---- standing and moving
    public bool Contains(Vector2 p) => World.Within(P, p);
    /// No room folds back over itself.
    bool Sound { get { float got = 0, tri = 0; foreach (var q in Rooms) if (q.Level == 0) { float a = 0; for (int i = 0; i < q.In.Length; i++) a += M.Cross(q.In[i], q.In[(i + 1) % q.In.Length]); got += MathF.Abs(a / 2); foreach (var z in Ears(q.In)) tri += MathF.Abs(M.Cross(z[1] - z[0], z[2] - z[0]) / 2); } return MathF.Abs(tri - got) <= .05f * got + .04f; } }
    /// How far a camera can sit back from somebody's shoulder before a wall, a tall cupboard or a shut door is in the way.
    public float Room4Camera(Vector3 from, Vector3 dir, float want, float feet)
    {
        int lv = LevelAt(feet); const float r = .20f; for (float q = .1f; q <= want; q += .08f)
        {
            var p = from + dir * q; var f = new Vector2(p.X, p.Z); bool hit = !Contains(f) || p.Y > Tops[lv] - .10f && !StairRect(.3f).Has(f) || p.Y < Floors[lv] + .15f && !StairRect(.3f).Has(f); if (!hit) foreach (var w in walls) if (feet >= w.Lo && feet < w.Hi && Out(f, w.A, w.B, r) != default) { hit = true; break; }
            if (!hit) foreach (var (_, w, k) in doorWalls) if (feet < w.Hi && Out(f, w.A, w.B, r) != default) { hit = true; break; } if (!hit) foreach (var i in Items) if (i.Level == lv && Floors[lv] + i.Tall > p.Y - .1f) { var d = f - i.R.C; if (MathF.Abs(Vector2.Dot(d, i.R.U)) < i.R.Hu + r * .8f && MathF.Abs(Vector2.Dot(d, i.R.V)) < i.R.Hv + r * .8f) { hit = true; break; } }
            if (hit) return MathF.Max(0, q - .12f);
        }
        return want;
    }
    /// Height of whatever is underfoot for someone at height y.
    public float FloorAt(Vector2 p, float y)
    {
        float s = Vector2.Dot(p - StairAt, StairU), t = Vector2.Dot(p - StairAt, StairV); bool on = Floors.Count > 1 && s >= 0 && s <= Run && t >= -.05f && t <= StairW, any = false; float best = Floors[0]; void Offer(float h) { if (h <= y + .5f && (!any || h > best)) { best = h; any = true; } }
        for (int k = 0; k < Floors.Count; k++) { if (k == 0 || !on) Offer(Floors[k]); if (on && k + 1 < Floors.Count) Offer(M.Lerp(Floors[k], Floors[k + 1], s / Run)); } return best;
    }
    public int LevelAt(float y) { int k = 0; while (k + 1 < Floors.Count && y > Floors[k + 1] - .35f) k++; return k; }
    static Vector2 Out(Vector2 c, Vector2 a, Vector2 b, float rad) { var ab = b - a; float t = M.Clamp(Vector2.Dot(c - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0, 1); var d = c - (a + ab * t); float q = d.LengthSquared(); if (q >= rad * rad || q < 1e-9f) return default; q = MathF.Sqrt(q); return d / q * (rad - q); }
    public Vector2 Push(Vector2 c, float y, float rad = Radius)
    {
        var from = c; for (int pass = 0; pass < 2; pass++)
        {
            foreach (var w in walls) if (y >= w.Lo && y < w.Hi) c += Out(c, w.A, w.B, rad); foreach (var (_, w, k) in doorWalls) if (y < w.Hi && (k < 0 || Doors[k].Open < .6f)) c += Out(c, w.A, w.B, rad);
            foreach (var i in Items) { if (y < i.Lo || y > i.Hi) continue; var d = c - i.R.C; float u = Vector2.Dot(d, i.R.U), v = Vector2.Dot(d, i.R.V); if (MathF.Abs(u) > i.R.Hu + rad || MathF.Abs(v) > i.R.Hv + rad) continue; if (MathF.Abs(u) < i.R.Hu && MathF.Abs(v) < i.R.Hv) { float pu = i.R.Hu + rad - MathF.Abs(u), pv = i.R.Hv + rad - MathF.Abs(v); c += pu < pv ? i.R.U * pu * (u < 0 ? -1 : 1) : i.R.V * pv * (v < 0 ? -1 : 1); } else for (int k = 0; k < 4; k++) c += Out(c, i.R.Corner(new[] { 0, 1, 3, 2 }[k]), i.R.Corner(new[] { 1, 3, 2, 0 }[k]), rad); }
        }
        return c - from;
    }
    /// The outside of the whole building, with a way through where a door stands open.
    public Vector2 PushOutside(Vector2 c, float rad)
    {
        var from = c; for (int e = 0; e < Shell.P.Length; e++)
        {
            float L = Shell.Len(e), at = 0; if (L < .01f) continue; var d = Shell.Dir(e); var a = Shell.P[e]; var into = -Shell.Out(e) * OuterT; foreach (var l in Doors.Where(l => l.Ref.Door.Edge == e && l.Open >= .6f).OrderBy(l => l.Ref.Door.S0)) { var h = l.Ref.Door; c += Out(c, a + d * at, a + d * h.S0, rad); c += Out(c, a + d * h.S0, a + d * h.S0 + into, rad); c += Out(c, a + d * h.S1, a + d * h.S1 + into, rad); at = h.S1; }
            c += Out(c, a + d * at, a + d * L, rad);
        }
        return c - from;
    }
    public Leaf? NearDoor(Vector2 p, float y) => MathF.Abs(y - Floors[0]) > 1.6f ? null : Doors.Where(d => Vector2.Distance(p, d.Ref.At) < d.Ref.Door.Width / 2 + 1.2f).MinBy(d => Vector2.Distance(p, d.Ref.At));

    // ---- can you get everywhere?
    readonly HashSet<Leaf> lostDoors = new(); public int Stuck; public int Cleared; public static Action<string>? Dump;
    /// Walks every floor on a fine grid. If furniture cuts something off, that furniture goes.
    void Check()
    {
        for (int k = 0; k < Floors.Count; k++)
        {
            for (int round = 0; ; round++)
            {
                lost.Clear(); lostDoors.Clear(); var bad = Unreached(k); if (bad.Count == 0) break; if (round >= 24) { int was = Items.Count; Items.RemoveAll(i => i.Level == k); Cleared += was - Items.Count; if (was == Items.Count) { Stuck += bad.Count; break; } continue; }
                // take away whatever stands nearest to each place that can't be reached
                var near = lost.SelectMany(p => Items.Where(i => i.Level == k && Away(i.R, p) < 5).OrderBy(i => Away(i.R, p)).Take(1 + round / 5)).ToHashSet(); if (near.Count == 0) round = 23; else Cleared += Items.RemoveAll(i => near.Contains(i));
            }
        }
    }
    readonly List<Vector2> lost = new(); static float Away(Rect r, Vector2 p) { var d = p - r.C; return new Vector2(MathF.Max(0, MathF.Abs(Vector2.Dot(d, r.U)) - r.Hu), MathF.Max(0, MathF.Abs(Vector2.Dot(d, r.V)) - r.Hv)).Length(); }
    public List<Room> Unreached(int k)
    {
        var rooms = Rooms.Where(q => q.Level == k).ToList(); float x0 = P.Min(p => p.X), z0 = P.Min(p => p.Y), x1 = P.Max(p => p.X), z1 = P.Max(p => p.Y), cell = MathF.Max(.12f, MathF.Sqrt((x1 - x0) * (z1 - z0)) / 330); int nx = (int)((x1 - x0) / cell) + 2, nz = (int)((z1 - z0) / cell) + 2; var g = new byte[nx * nz]; float y = Floors[k] + .02f;
        void Block(Vector2 a, Vector2 b, float rad) { int ax = Math.Max(0, (int)((MathF.Min(a.X, b.X) - rad - x0) / cell)), bx = Math.Min(nx - 1, (int)((MathF.Max(a.X, b.X) + rad - x0) / cell) + 1), az = Math.Max(0, (int)((MathF.Min(a.Y, b.Y) - rad - z0) / cell)), bz = Math.Min(nz - 1, (int)((MathF.Max(a.Y, b.Y) + rad - z0) / cell) + 1); for (int x = ax; x <= bx; x++) for (int z = az; z <= bz; z++) if (Out(new(x0 + x * cell, z0 + z * cell), a, b, rad) != default) g[x * nz + z] = 1; }
        foreach (var w in walls) if (y >= w.Lo && y < w.Hi) Block(w.A, w.B, Radius); foreach (var (_, w, _) in doorWalls) if (y < w.Hi) Block(w.A, w.B, Radius); foreach (var i in Items) if (i.Level == k) { for (int c = 0; c < 4; c++) Block(i.R.Corner(new[] { 0, 1, 3, 2 }[c]), i.R.Corner(new[] { 1, 3, 2, 0 }[c]), Radius); Block(i.R.C - i.R.U * i.R.Hu, i.R.C + i.R.U * i.R.Hu, MathF.Min(i.R.Hv, Radius)); }
        var todo = new Queue<int>(); void Seed(Vector2 p) { int bx = (int)MathF.Round((p.X - x0) / cell), bz = (int)MathF.Round((p.Y - z0) / cell); for (int x = bx - 1; x <= bx + 1; x++) for (int z = bz - 1; z <= bz + 1; z++) if (x >= 0 && z >= 0 && x < nx && z < nz && g[x * nz + z] == 0) { g[x * nz + z] = 2; todo.Enqueue(x * nz + z); } }
        if (k > 0) Seed(StairAt + StairU * (Run + .4f) + StairV * StairW / 2); else if (Doors.Count > 0) { var d = Doors.OrderBy(q => q.Ref.Door.Kind).First().Ref; Seed(d.At - d.Out * (OuterT + Radius + .1f)); }
        while (todo.Count > 0) { int i = todo.Dequeue(), x = i / nz, z = i % nz; if (x > 0) Go(i - nz); if (x < nx - 1) Go(i + nz); if (z > 0) Go(i - 1); if (z < nz - 1) Go(i + 1); } void Go(int i) { if (g[i] == 0) { g[i] = 2; todo.Enqueue(i); } }
        if (Dump is { } dump) { for (int z = 0; z < nz; z += 2) { var sb = new System.Text.StringBuilder(); for (int x = 0; x < nx; x++) { var p = new Vector2(x0 + x * cell, z0 + z * cell); char c = !World.Within(P, p) ? ' ' : g[x * nz + z] == 2 ? '.' : g[x * nz + z] == 1 ? '#' : 'o'; foreach (var gp in Gaps) if (rooms.Any(q => q.S.Any(e => e.Src == gp.Part)) && Vector2.Distance(gp.At, p) < cell) c = 'G'; if (Floors.Count > 1 && StairRect().Has(p)) c = c == '.' ? 's' : 'S'; sb.Append(c); } dump(sb.ToString().TrimEnd()); } dump($"level {k} gaps {Gaps.Count} rooms {string.Join(" ", rooms.Select(q => q.Use + ":" + q.Area.ToString("0")))}"); }
        bool Got(Vector2 p) { int bx = (int)MathF.Round((p.X - x0) / cell), bz = (int)MathF.Round((p.Y - z0) / cell); for (int x = bx - 2; x <= bx + 2; x++) for (int z = bz - 2; z <= bz + 2; z++) if (x >= 0 && z >= 0 && x < nx && z < nz && g[x * nz + z] == 2) return true; lost.Add(p); return false; }
        var bad = new List<Room>(); foreach (var q in rooms) { bool ok = true; foreach (var gp in Gaps) if (q.S.Any(e => e.Src == gp.Part && Vector2.Dot(gp.At - e.A, e.D) is var s && s > 0 && s < e.Len && MathF.Abs(Vector2.Dot(gp.At - e.A, e.In)) < .1f)) { var e = q.S.First(z => z.Src == gp.Part); ok &= Got(gp.At + e.In * (PartT + Radius + .08f)); } foreach (var d in Doors) if (k == 0 && q.S.Any(e => On(e, d.Ref.Door))) if (!Got(d.Ref.At - d.Ref.Out * (OuterT + Radius + .1f))) { ok = false; lostDoors.Add(d); } if (q.Stairs) { if (k > 0) ok &= Got(StairAt + StairU * (Run + .4f) + StairV * StairW / 2); if (k + 1 < Floors.Count) ok &= Got(StairAt - StairU * .4f + StairV * StairW / 2); } if (!ok) bad.Add(q); } return bad;
    }
}

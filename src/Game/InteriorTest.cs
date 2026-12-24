using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Goes inside every building in the map. Run by --selftest.
public static class InteriorTest
{
    public static void Run(Action<string, bool, string> check, World w)
    {
        if (Environment.GetEnvironmentVariable("PLAN") is { } plan) { Interior.Dump = Console.WriteLine; foreach (var x in plan.Split(',')) { var q = Interior.For(w, w.AllDoors.First(d => d.Shell.Id == int.Parse(x))); Console.WriteLine($"stuck {q.Stuck} cleared {q.Cleared} attempt {q.Attempt} doors {q.Doors.Count}"); foreach (var z in q.Rooms.Where(z => z.Level == 0)) Console.WriteLine($"room {z.Use} {z.Area:0} items {q.Items.Count(i => i.Room == z)}"); Interior.Dump = null; for (int k = 0; k < q.Floors.Count; k++) foreach (var z in q.Unreached(k)) { Console.WriteLine($"bad {k} {z.Use}"); for (int i = 0; i < z.S.Count; i++) Console.WriteLine($"  {z.S[i]} in {z.In[i]} : " + string.Join(" ", q.Openings(z, i).Select(o => $"{o.a:0.00}-{o.b:0.00}{(o.gap != null ? " gap " + o.gap.At : "")}"))); } } return; }
        var doors = w.AllDoors.ToList(); int stuck = 0, cleared = 0, items = 0, rooms = 0, bare = 0, badFloor = 0, noStairs = 0, upstairs = 0, same = 0, again = 0, locked = 0, opened = 0; var fail = new ConcurrentBag<string>(); var kinds = new ConcurrentDictionary<string, int>(); long worst = 0, total = 0; var slow = ""; object gate = new();
        check("every building has a door", w.Doorless.Count == 0 && doors.Select(d => d.Shell).Distinct().Count() == w.Shells.Count, $"{doors.Count} doors on {w.Shells.Count} buildings, {w.AddedDoors} added");
        Parallel.ForEach(doors, d =>
        {
            try
            {
                var t = Stopwatch.StartNew(); var q = Interior.For(w, d); var ms = q.Floors.Select((_, k) => q.Build(k)).ToList(); long el = t.ElapsedMilliseconds; float want = MathF.Abs(Area(q.P)), got = q.Rooms.Where(r => r.Level == 0).Sum(r => MathF.Abs(Area(r.In))), tri = q.Rooms.Where(r => r.Level == 0).Sum(r => Interior.Ears(r.In).Sum(z => MathF.Abs(Area(z)))); bool finite = ms.All(m => m.V.All(v => float.IsFinite(v.P.X + v.P.Y + v.P.Z + v.N.X + v.N.Y + v.N.Z)));
                bool inside = q.Doors.Any(l => l.Ref.Door == d.Door) && q.Contains(d.At - d.Out * .4f); lock (gate) { int shut = q.Doors.Count(z => z.Locked); locked += shut; if (shut >= q.Doors.Count || shut == 0) stuck += q.Stuck; cleared += q.Cleared; items += q.Items.Count; rooms += q.Rooms.Count; if (q.Items.Count == 0) bare++; if (q.Attempt > 0) again++; if (q.Attempt >= 10) opened++; if (MathF.Abs(tri - got) > .06f * got + .05f || got < want * .72f || !finite || !inside) { badFloor++; if (badFloor < 9) fail.Add($"{d.Shell.Id} {q.Kind} floor {got:0}/{want:0} tris {tri:0} finite {finite} inside {inside}"); } if (q.Floors.Count == 1 && q.Kind is not ("works" or "garage" or "church") && d.Shell.B.f > 1) { noStairs++; } if (q.Floors.Count > 1) upstairs++; total += el; if (el > worst) { worst = el; slow = $"{d.Shell.Id} {q.Kind} {want:0} m2"; } if (q.Stuck > 0 && shut == 0 && fail.Count < 20) fail.Add($"{d.Shell.Id} {q.Kind} stuck {q.Stuck} area {want:0}"); } kinds.AddOrUpdate(q.Kind, 1, (_, n) => n + 1);
            }
            catch (Exception e) { fail.Add($"{d.Shell.Id} {d.Shell.B.k}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); }
        });
        int steep = w.Shells.Count(s => w.AllDoorsOf(s).Where(d => w.Clear(s, d.Door.Edge, d.Door.Mid)).Select(d => d.Door.Floor - w.GroundAt(d.At + d.Out * .6f)).DefaultIfEmpty(99).All(h => h is < -1.1f or > 1.7f)); Console.WriteLine($"     {steep} buildings whose only doors are far above or below the ground outside");
        // the camera behind your shoulder, all over a few hundred homes
        int views = 0, back = 0; var bad = new ConcurrentBag<string>(); Parallel.For(0, 500, k =>
        {
            var q = Interior.For(w, doors[k * 7919 % doors.Count]); var r = new Random(k); foreach (var room in q.Rooms) for (int v = 0; v < 6; v++)
            {
                float y = q.Floors[room.Level]; var p = Vector2.Lerp(room.Mid, room.In[r.Next(room.In.Length)], (float)r.NextDouble() * .6f); if (!World.Within(room.In, p) || q.Push(p, y).Length() > .01f || q.StairRect(.5f).Has(p) && q.Floors.Count > 1) continue; float a = (float)r.NextDouble() * M.Tau, tip = -.35f + (float)r.NextDouble() * .5f; var d = M.Fwd(a); var dir = -new Vector3(d.X * MathF.Cos(tip), MathF.Sin(tip), d.Y * MathF.Cos(tip)); var from = new Vector3(p.X, y + 1.64f, p.Y); float got = q.Room4Camera(from, dir, 2.15f, y); var e = from + dir * got; var f = new Vector2(e.X, e.Z);
                Interlocked.Increment(ref views); if (got >= .62f) Interlocked.Increment(ref back); if (!q.Contains(f) || got > .1f && !q.Rooms.Any(z => z.Level == room.Level && (World.Within(z.In, f) || Enumerable.Range(0, 8).Any(n => World.Within(z.In, f + M.Fwd(n * M.Tau / 8) * .3f)))) /* a doorway is between two rooms */ || e.Y > q.Tops[room.Level] && !q.StairRect(.35f).Has(f)) bad.Add($"{q.Shell.Id} {room.Use} L{room.Level} in={q.Contains(f)} room={q.Rooms.Any(z => z.Level == room.Level && World.Within(z.In, f))} over={e.Y - q.Tops[room.Level]:0.00} got={got:0.00} stair={q.StairRect(.35f).Has(f)}");
            }
        });
        check("the camera stays in the room", bad.IsEmpty && back > views * .35f, $"{views} views, behind you in {100 * back / Math.Max(1, views)}%, {bad.Count} outside {string.Join("; ", bad.Take(9))}");
        var a1 = Interior.For(w, doors[77]); var a2 = Interior.For(w, doors[77]); same = a1.Items.Zip(a2.Items, (x, y) => x.R == y.R).Count(z => z); foreach (var f in fail.Take(14)) Console.WriteLine("     " + f); Console.WriteLine("     " + string.Join(", ", kinds.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")) + $"; {upstairs} with an upstairs, {noStairs} with no room for stairs, {bare} unfurnished, {cleared} items taken out of the way, {again} laid out again, {opened} left open plan");
        check("insides build", fail.IsEmpty && badFloor == 0, $"{rooms} rooms, {items} pieces of furniture, slowest {worst} ms ({slow}), mean {total / (float)doors.Count:0.0} ms"); check("every room can be reached", stuck == 0, $"{stuck} cut off, {locked} spare doors locked"); check("insides are the same each time", same == a1.Items.Count && same == a2.Items.Count, $"{same} pieces");
    }
    /// Walks a real player through doors, upstairs and out again, the way the keyboard would.
    public static void Walk(Action<string, bool, string> check, Sim s, int part = -1, int parts = 1)
    {
        s.Traffic.Target = 0; s.People.Target = 0; s.Traffic.Cars.Clear(); s.People.All.Clear(); foreach (var v in s.Parked.ToArray()) s.RemoveVehicle(v.Id); var all = s.World.AllDoors.Where(d => s.World.Clear(d.Shell, d.Door.Edge, d.Door.Mid)).ToList(); var r = new Random(5); var pick = Enumerable.Range(0, 260).Select(_ => all[r.Next(all.Count)]).ToList(); foreach (var big in s.World.Shells.Where(x => x.B.k is "civic" or "flats")) if (s.World.AllDoorsOf(big).FirstOrDefault(d => s.World.Clear(big, d.Door.Edge, d.Door.Mid)) is { Shell: not null } d) pick.Add(d);
        if (part >= 0) pick = s.World.Shells.Where(x => x.Id % parts == part).Select(x => s.World.AllDoorsOf(x).Where(d => s.World.Clear(x, d.Door.Edge, d.Door.Mid)).OrderBy(d => d.Door.Kind).FirstOrDefault()).Where(d => d.Shell != null).ToList();
        if (part <= 0) { var shutIn = s.World.AllDoors.Where(d => d.Door.Edge == d.Shell.B.d && d.Shell.B.k == "house" && s.World.Clear(d.Shell, d.Door.Edge, d.Door.Mid) && s.Map.Blocked(d.At + d.Out * .25f, d.At + d.Out * 1.0f)).ToList(); check("nothing stands across a front door", shutIn.Count == 0, $"{shutIn.Count} {string.Join(", ", shutIn.Take(12).Select(d => d.Shell.Id))}"); }
        int shut = 0, entered = 0, climbed = 0, stairs = 0, left = 0; var why = new List<string>();
        void Go(Vector2 dir, float secs, Func<bool>? stop = null) { s.LookYaw = M.Yaw(dir); for (float t = 0; t < secs && stop?.Invoke() != true; t += 1 / 60f) s.Update(1 / 60f, new() { Move = new(0, 1) }, false); }
        void To(Vector2 p, float secs) { for (float t = 0; t < secs && Vector2.Distance(s.Pos, p) > .06f; t += 1 / 60f) { s.LookYaw = M.Yaw(p - s.Pos); s.Update(1 / 60f, new() { Move = new(0, MathF.Min(1, Vector2.Distance(s.Pos, p) * 4)) }, false); } }
        foreach (var d in pick)
        {
            string id = $"{d.Shell.Id} {d.Shell.B.k} {d.Door.Kind}"; s.MoveTo(d.At + d.Out * .75f); s.Y = d.Door.Floor - .3f; if (s.DoorAt() is not { } h || h.door.Door != d.Door && h.door.Shell != d.Shell) { why.Add(id + " door not offered"); continue; } var q = h.door; var side = q.At + q.Out * .7f;
            s.Vel = default; To(side, 1); Go(-q.Out, .8f); if (s.Inside || Vector2.Dot(s.Pos - q.At, q.Out) < .25f) { why.Add($"{id} walked through a shut door: inside {s.Inside} within {World.Within(q.Shell.P, s.Pos)} out {Vector2.Dot(s.Pos - q.At, q.Out):0.00} along {M.Cross(s.Pos - q.At, q.Out):0.00} width {q.Door.Width:0.00} at {q.At}"); continue; } shut++; s.UseDoor(); To(side, 1); Go(-q.Out, 3, () => s.Inside && Vector2.Dot(s.Pos - q.At, q.Out) < -.6f); if (!s.Inside) { why.Add($"{id} can't get in, floor {q.Door.Floor - s.Map.Ground(side):0.0} above ground, stopped {Vector2.Dot(s.Pos - q.At, q.Out):0.00} out {M.Cross(s.Pos - q.At, q.Out):0.00} along, width {q.Door.Width:0.00}, door {q.At} way {q.Out}, open {s.In?.Doors.Find(l => l.Ref.Door == q.Door)?.Open}"); continue; } entered++;
            var inn = s.In!; if (inn.Floors.Count > 1) { stairs++; s.Pos = inn.StairAt - inn.StairU * .4f + inn.StairV * .45f; s.Y = inn.Floors[0]; s.Vel = default; Go(inn.StairU, 5, () => Vector2.Dot(s.Pos - inn.StairAt, inn.StairU) > inn.Run + .25f); if (MathF.Abs(s.Y - inn.Floors[1]) < .2f && s.Inside) climbed++; else why.Add($"{id} stuck on the stairs at {s.Y - inn.Floors[0]:0.0} of {inn.Floors[1] - inn.Floors[0]:0.0}"); Go(-inn.StairU, 5, () => Vector2.Dot(s.Pos - inn.StairAt, inn.StairU) < -.3f); if (MathF.Abs(s.Y - inn.Floors[0]) > .2f) why.Add(id + " did not get back down"); }
            s.Pos = q.At - q.Out * .7f; s.Y = q.Door.Floor; s.Vel = default; Go(q.Out, 3, () => !s.Inside && Vector2.Dot(s.Pos - q.At, q.Out) > .35f); if (!s.Inside && Vector2.Dot(s.Pos - q.At, q.Out) > .3f) left++; else why.Add(id + " can't get out");
        }
        foreach (var w in why.Take(16)) Console.WriteLine("     " + w); check("walk into buildings", why.Count == 0, $"{pick.Count} tried: {shut} doors held shut, {entered} entered, {climbed} of {stairs} stairs climbed, {left} left again"); s.Leave();
    }
    /// Which buildings can be reached on foot from the start, jumping whatever is low enough?
    public static void Reach(Action<string, bool, string> check, Sim s, float hop)
    {
        var m = s.Map; const float c = .3f; int nx = (int)(m.HX * 2 / c), nz = (int)(m.HZ * 2 / c); var g = new byte[nx * nz]; Parallel.For(0, nx, x => { for (int z = 0; z < nz; z++) { var p = new Vector2(-m.HX + x * c, -m.HZ + z * c); if (m.Push(p, .2f, hop) == Vector2.Zero && s.World.ShellAt(p) == null) g[x * nz + z] = 1; } });
        var todo = new Stack<int>(); int I(Vector2 p) => Math.Clamp((int)((p.X + m.HX) / c + .5f), 1, nx - 2) * nz + Math.Clamp((int)((p.Y + m.HZ) / c + .5f), 1, nz - 2); void Go(int i) { if (g[i] == 1) { g[i] = 2; todo.Push(i); } } int s0 = I(s.Start); for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++) Go(s0 + a * nz + b); while (todo.Count > 0) { int i = todo.Pop(), x = i / nz, z = i % nz; if (x < 1 || z < 1 || x > nx - 2 || z > nz - 2) continue; Go(i - 1); Go(i + 1); Go(i - nz); Go(i + nz); }
        bool Got(DoorRef d) { int i = I(d.At + d.Out * .65f); for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (g[Math.Clamp(i + a * nz + b, 0, g.Length - 1)] == 2) return true; return false; }
        var no = s.World.Shells.Where(x => !s.World.AllDoorsOf(x).Any(Got)).ToList(); check($"buildings reached on foot, hopping {hop:0.00} m", no.Count == 0, $"{s.World.Shells.Count - no.Count} of {s.World.Shells.Count}, missing {string.Join(" ", no.Take(12).Select(x => x.Id + x.B.k))}");
    }
    static float Area(Vector2[] p) { float a = 0; for (int i = 0; i < p.Length; i++) a += M.Cross(p[i], p[(i + 1) % p.Length]); return a / 2; }
}

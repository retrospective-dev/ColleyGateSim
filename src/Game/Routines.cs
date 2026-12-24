using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Two dozen people with names, homes, jobs and long memories, and streets that fill and empty with the clock.
public sealed class Routines : Feature
{
    public override string Name => "Daily routines"; public sealed class Regular { public string Name = ""; public People.Ped P = null!; public Extra_ Body = null!; public Vector2 Home, Work, Pub; public string Job = "", Local = ""; public Path ToWork = null!, ToPub = null!, Back = null!; public float Up, Shift; public string Doing = ""; public bool Out; public int I; public float Spoke; public Vector2 Off; }
    static readonly string[] Names = ["Ange Fellows", "Big Stu", "Carol Yardley", "Dougie Pearson", "Elsie Homer", "Frank Bissell", "Gina Attwood", "Harold Tromans", "Ivy Cartwright", "Jaz Sidhu", "Keith Parkes", "Lorna Billingham", "Mo Hussain", "Nige Foley", "Olive Round", "Pete Darby", "Queenie Lowe", "Ravi Patel", "Sandra Hickman", "Terry Wooldridge", "Una Blakeway", "Vince Dunn", "Wendy Priest", "Yusuf Ali"];
    public readonly List<Regular> All = new(); Regular? near; float line; string text = "";
    public float Mood(Regular r) => Load("Mood" + r.I); void Feel(Regular r, float by) => Save("Mood" + r.I, M.Clamp(Mood(r) + by, -4, 4));
    /// How busy the pavements and roads are, by the hour.
    public static float Walkers(float h) => Curve(h, 2, .12f, 6, .25f, 8, 1, 10, .8f, 12.5f, 1, 15, 1, 18, .9f, 21, .55f, 24, .2f); public static float Drivers(float h) => Curve(h, 2, .15f, 6, .4f, 8, 1.1f, 10, .75f, 14, .85f, 17, 1.15f, 20, .7f, 24, .25f);
    static float Curve(float h, params float[] k) { if (h < k[0]) h += 24; for (int i = 2; i < k.Length; i += 2) if (h <= k[i]) return M.Lerp(k[i - 1], k[i + 1], (h - k[i - 2]) / (k[i] - k[i - 2])); return M.Lerp(k[^1], k[1], M.Clamp((h - k[^2]) / 2, 0, 1)); }
    public override void Start()
    {
        On<PersonHit>(e => { foreach (var r in All) if (r.P == e.Person) { Feel(r, -1.5f); r.Spoke = 0; Sim.Tally("Neighbours upset", 1); } }); Sim.Remembers = p => All.Find(r => r.P == p) is { } r && Mood(r) < -.9f; if (All.Count > 0) return; var rnd = new System.Random(77);
        var homes = Sim.World.AllDoors.Where(d => d.Shell.B.k is "house" or "flats" && d.Shell.B.Signs.Length == 0 && !Sim.NearSchool(d.At, 60)).ToList(); if (homes.Count == 0) homes = [.. Sim.World.AllDoors.Where(d => d.Shell.B.Signs.Length == 0 && !Sim.NearSchool(d.At, 60))]; var shops = Sim.World.AllDoors.Where(d => d.Shell.B.Signs.Length > 0 && !d.Shell.B.Signs.Any(q => q.name.Contains("School") || q.name.Contains("Academy") || q.name.Contains("Nursery")) && !d.Shell.Derelict).GroupBy(d => d.Shell.Id).Select(g => g.First()).ToList(); var pubs = shops.Where(d => d.Shell.B.Signs.Any(q => new[] { "Arms", "Inn", "Side of Bacon", "Merry Puddler", "Witch", "Social Club", "Tavern" }.Any(n => q.name.EndsWith(n) || q.name.Contains(n + " ")))).ToList(); if (pubs.Count == 0) pubs = shops;
        for (int t = 0; t < 400 && All.Count < Names.Length; t++)
        {
            var w = shops[rnd.Next(shops.Count)]; var near = homes.Where(h => Vector2.Distance(h.At, w.At) is > 50 and < 190).ToList(); if (near.Count == 0) continue; var h = near[rnd.Next(near.Count)]; var pub = pubs.MinBy(p => Vector2.Distance(p.At, h.At)); Vector2 a = h.At + h.Out, b = w.At + w.Out, c = pub.At + pub.Out; if (Way(a, b) is not { } aw || aw.Len > 330 || Way(b, c) is not { } bp || Way(c, a) is not { } pa) continue; bool goes = bp.Len < 420 && pa.Len < 420;
            var r = new Regular { I = All.Count, Name = Names[All.Count], Home = a, Work = b, Pub = goes ? c : a, ToWork = aw, ToPub = goes ? bp : Way(b, a)!, Back = pa, Job = w.Shell.B.Signs[0].name, Local = goes ? pub.Shell.B.Signs.Select(q => q.name).FirstOrDefault() ?? "the pub" : "", Up = 7 + (float)rnd.NextDouble() * 1.6f, Shift = 8 + (float)rnd.NextDouble(), Off = new((float)rnd.NextDouble() * 1.6f - .8f, (float)rnd.NextDouble() * .5f) }; r.P = Sim.People.Extra(a, new(0, 1)); r.Body = new(r.P); All.Add(r);
        }
    }
    /// Along the pavement from door to door.
    Path? Way(Vector2 a, Vector2 b)
    {
        var (ra, _) = Sim.Road_(a); var (rb, _) = Sim.Road_(b); if (Sim.Roads.Go(ra, rb) is not { } w) return null; var l = new List<Vector2> { a }; for (float s = 2; s < w.Len - 1; s += 4) { var p = w.Pos(s, out var d); float o = 3; while (o < 9 && Sim.Map.SurfaceAt(p - M.RightOf(d) * o) == Surf.Road) o += .5f; var q = p - M.RightOf(d) * (o + .9f); if (Sim.Map.Push(q, .3f) != Vector2.Zero) q = p - M.RightOf(d) * o; if (Vector2.Distance(q, l[^1]) > 1.5f && Vector2.Distance(q, a) > 2 && Vector2.Distance(q, b) > 2) l.Add(q); } l.Add(b); return new Path(l);
    }
    /// Where someone is meant to be at this hour, and how fast they are going.
    public static (Vector2 at, Vector2 dir, bool outside, bool walking, string what) Plan(Regular r, float h, float hoursPerMetre)
    {
        if (h < 5) h += 24; float leave = r.Up, off = r.Up + r.Shift, last = 22.5f + r.I % 3 * .4f; (Vector2, Vector2, bool, bool, string) On(Path p, float since, string what) { var q = p.Pos(MathF.Min(since / hoursPerMetre, p.Len), out var d); return (q, d, true, true, what); }
        if (h < leave) return (r.Home, default, false, false, "at home"); if (h - leave < r.ToWork.Len * hoursPerMetre) return On(r.ToWork, h - leave, $"off to work at {r.Job}"); if (h > 12.5f && h < 13.1f) return (r.Work + r.Off, default, true, false, "on a break"); if (h < off) return (r.Work, default, false, false, $"at work at {r.Job}"); if (h - off < r.ToPub.Len * hoursPerMetre) return On(r.ToPub, h - off, r.Local != "" ? $"off to {r.Local}" : "on the way home"); if (r.Local == "") return (r.Home, default, false, false, "at home"); if (h < last) return (r.Pub + r.Off, default, r.I % 3 == 0, false, $"having one at {r.Local}"); if (h - last < r.Back.Len * hoursPerMetre) return On(r.Back, h - last, "on the way home, slowly"); return (r.Home, default, false, false, "at home");
    }
    public override void Update(float dt)
    {
        float h = Sim.Sky.Hour, ev = Sim.Crowds; Sim.People.Share = Walkers(h) * ev; Sim.Traffic.Share = Drivers(h) * ev; near = null; line -= dt; float hpm = Sim.TimeScale / 3600 / 1.45f;
        foreach (var r in All)
        {
            var p = r.P; if (r.Out && p.Down > 0) { People.Tumble(p, Sim.Map, dt); r.Body.Walk = 0; continue; } var (at, dir, outside, walking, what) = Plan(r, h, hpm); r.Doing = what; bool was = r.Out; r.Out = outside && Close(at, 130); if (r.Out != was) { if (r.Out) { Sim.Folk_.Add(r.Body); p.Pos = at; } else Sim.Folk_.Remove(r.Body); } if (!r.Out) continue;
            bool here = Close(p.Pos, 3.2f) && Car == null && Mood(r) > -1; float d = Vector2.Distance(p.Pos, at); if (here || p.Fear > 0 || Close(p.Pos, 1.2f)) { walking = false; p.Fear -= dt; p.Dir = M.Norm(Vector2.Lerp(p.Dir, M.Norm(Player - p.Pos), M.Damp(5, dt))); } else if (d > .05f) { var go = (at - p.Pos) / d; float step = MathF.Min(d, (d > 3 ? 3.4f : 1.6f) * dt); p.Pos += go * step; p.Pos += Sim.Map.Push(p.Pos, .25f); if (d > 14) p.Pos = at; walking |= d > .4f; if (walking) p.Dir = M.Norm(Vector2.Lerp(p.Dir, go, M.Damp(6, dt))); p.Phase += step * 5; r.Body.Run = d > 3; } r.Body.Walk += ((walking ? 1 : 0) - r.Body.Walk) * M.Damp(8, dt); r.Spoke -= dt; p.Talk = r.Spoke > 5;
            if (Close(p.Pos, 2.3f) && Car == null && !Sim.Inside && Free && r.Spoke <= 0) near = r;
        }
        if (near != null) Offer($"Talk to {near.Name}");
    }
    public override bool Use() { if (near is not { } r) return false; Chat(r); return true; }
    public void Chat(Regular r)
    {
        float m = Mood(r); int day = Sim.DayNo; bool again = Load("Met" + r.I) == day + 1; Save("Met" + r.I, day + 1); r.Spoke = 8; string s; if (m <= -2.5f) s = "You've got a nerve. Get away from me."; else if (m < -.9f) { s = "I've not forgotten what you did, you know. ...Go on, then. One more chance."; Feel(r, .6f); } else if (again) s = $"Hello again. I'm {r.Doing}."; else { Feel(r, .5f); m = Mood(r); if (m >= 3 && Load("Gift" + r.I) == 0) { Save("Gift" + r.I, 1); Pay(100); s = "You're one of the good ones, you are. Here, treat yourself."; Sim.Tally("Friends made", 1); } else s = m > 1.5f ? $"There he is! I'm {r.Doing}. Pop in some time." : Any(r); }
        text = $"{r.Name}: \"{s}\""; line = 6; Sim.Speak(s, 105 + r.I * 11 % 95, .9f, .25f, r.I);
    }
    string Any(Regular r) => ((r.I + Sim.DayNo) % 5) switch { 0 => $"Can't stop, I'm {r.Doing}.", 1 => $"I'm {r.Name.Split(' ')[0]}. I work at {r.Job}. For my sins.", 2 => Sim.Tonight is { } e ? $"Are you coming to {e}?" : "Quiet, ay it? I don't trust it.", 3 => r.Local != "" ? $"I'll be in {r.Local} later if you're buying." : "Early night for me.", _ => Sim.Cash > 2000 ? "Oh, look who's gone up in the world." : "Mind how you drive round here, bab." };
    public override void Draw() { foreach (var r in All) if (r.Out && Close(r.P.Pos, 11)) Label(new(r.P.Pos.X, Ground(r.P.Pos) + 2.1f * r.P.Scale, r.P.Pos.Y), r.Name, 19); }
    public override void Hud(Ui ui) { if (line > 0) Text(text, ScreenWidth / 2, 690, MathF.Min(28, 28 * (ScreenWidth - 520) / MathF.Max(1, ui.BrushWidth(text, 28)))); }
    protected override void Cleanup() { foreach (var r in All) { Sim.Folk_.Remove(r.Body); r.Out = false; } Sim.People.Share = Sim.Traffic.Share = 1; base.Cleanup(); }
    public override void Demo(string how) { var r = All.First(q => q.ToWork.Len > 60); Sim.Sky.Hour = r.Up + .5f * r.ToWork.Len * Sim.TimeScale / 3600 / 1.45f; Sim.Sky.Update(); Update(.01f); var (at, dir, _, _, _) = Plan(r, Sim.Sky.Hour, Sim.TimeScale / 3600 / 1.45f); Sim.MoveTo(at + dir * 2); Sim.LookYaw = M.Yaw(-dir); Update(.01f); Chat(r); }
}
public sealed partial class Sim { /// More or fewer people about than usual.
    public float Crowds = 1; public string? Tonight; }

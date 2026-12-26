using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

public enum Do { Go, Collect, Smash, Tail, Wreck, Lose, Beat, Stop, Nab, Brawl, Boards, Carry, Flash, Hold, Drift }
/// One thing to do. Pace is how fast (m/s) the clock expects you to get there, 0 for no clock.
public sealed record Step(Do What, string Text, Vector2 To = default, float Pace = 0, int N = 0, CarKind Kind = CarKind.Van, string Who = "", int Item = 7);
/// Needs is the only sort of car the job can be done in, if there is one.
public sealed record Job(string Name, int Who, int Prize, string[] Lines, Step[] Steps, string After, CarKind? Needs = null);
/// Someone with a job to hand out. All of them are made up.
public sealed class Local { public string Name = ""; public Vector2 At, Dir, Kerb; public float KerbYaw; public People.Ped Body = null!; }
public sealed class Active
{
    public Job Job = null!; public int Index, Step, Got; public float Clock = -1, Far, Near, Banner = 2.5f; public Vehicle? Target; public Driver? Dr; public readonly List<Vector2> Things = new(); public Vector2 Goal; public Path? Way; public float WayT; public CarKind Came; /// For work that is not part of the story: what happens after.
    public Action? Won, Lost; public bool Side, Cab; public Action<int>? Each; public Runner? Run; public List<Heavy> Foes = []; public int Sent; public float Load = 1, Left; public Vector2 LastV; public float Pinned; public Vector3 Paint;
    public Step Now => Job.Steps[Step];
}

/// The story: locals with jobs, one after another, in the open world.
public sealed partial class Sim
{
    static readonly Vector2 HighSt = new(126, 146), Lyde = new(-540, -831), Banners = new(520, -384), Colman = new(600, 196), CLane = new(-116, -290), Furlong = new(3, -82), Park1 = new(-539, 10), Estate = new(407, -926), Toys = new(-173, 256), Gates = new(-314, 455), Belle = new(901, 249), Homer = new(-374, -499), Overend = new(388, -383), Barrs = new(616, -721), Abbey = new(151, 775), Slade = new(-334, -170), Beech = new(158, 353);
    static readonly (string name, Vector2 near, int style, Vector3 skin, Vector3 top, Vector3 legs, Vector3 hair)[] Cast = [
        ("Beryl", new(54, 79), 4, new(.93f, .75f, .64f), new(.62f, .30f, .66f), new(.34f, .30f, .40f), new(.82f, .82f, .86f)), ("Trev", new(276, 232), 5, new(.86f, .66f, .54f), new(.95f, .50f, .12f), new(.16f, .20f, .34f), new(.10f, .30f, .22f)), ("Dinah", new(-172, 256), 3, new(.55f, .36f, .25f), new(.10f, .60f, .62f), new(.12f, .12f, .16f), new(.12f, .07f, .06f)),
        ("Winston", new(-90, -40), 1, new(.36f, .24f, .17f), new(.12f, .28f, .46f), new(.20f, .20f, .24f), new(.78f, .78f, .80f)), ("Nush", new(230, 190), 4, new(.72f, .50f, .36f), new(.96f, .74f, .16f), new(.22f, .30f, .48f), new(.10f, .07f, .08f)), ("Colin", new(168, -249), 3, new(.94f, .78f, .70f), new(.50f, .54f, .42f), new(.30f, .28f, .24f), new(.52f, .40f, .28f))];
    public static readonly Vector3 Suit = new(.13f, .14f, .18f);
    public static readonly Job[] Jobs = [
        new("Bread Pudding", 0, 60, ["You've got a car, ain't you, bab? Do us a favour.", "I left a bread pudding at our kid's on Furlong Lane.", "Fetch it back while it's warm. There's money in it."], [new(Do.Go, "Pick up the bread pudding", Furlong, 6.5f), new(Do.Go, "Take it back to Beryl", new(54, 79), 7.5f)], "Ooh, still warm. You'm a good 'un."),
        new("Gnome Alone", 0, 90, ["Somebody's had my gnomes away. All eight of 'em!", "They must have hit a bump, 'cause they're all over the road.", "Round 'em up before somebody runs 'em over."], [new(Do.Collect, "Find Beryl's gnomes", Beech, 9, 8), new(Do.Go, "Take the gnomes home", new(54, 79), 11)], "That's seven and a half. Close enough."),
        new("Bin Day", 1, 100, ["Beryl says you're handy. I'm after them gnome thieves an' all.", "They hide stuff in crates and bins. So smash some.", "Ten should do it. Don't tell the council."], [new(Do.Smash, "Smash crates, bins and cones", default, 0, 10)], "Nothing but tea bags. But I enjoyed that."),
        new("Follow That Van", 1, 130, ["That white van down there. That's them, I'd put money on it.", "Follow it. Not too close, or they'll clock you.", "I want to know where they're keeping them gnomes."], [new(Do.Tail, "Follow the white van", Estate, 15, 0, CarKind.Van)], "The trading estate! I might have known."),
        new("Two Pints, Please", 0, 160, ["The milkman's gone and hurt his back.", "Half the town's got no milk for their tea. It's chaos, bab.", "You'll want a milk float. You can ring for one from a phone box."], [new(Do.Collect, "Deliver the milk", Gates, 6.5f, 6, Item: 8), new(Do.Go, "Tell Beryl it's done", new(54, 79), 6)], "Proper job. That's six people who owe you a brew.", CarKind.MilkFloat),
        new("Scrap Value", 1, 200, ["That van's out and about again, bold as brass.", "I've asked nicely. Now you can ask, with your bumper.", "Knock it to bits. Nobody'll miss it."], [new(Do.Wreck, "Wreck the white van", HighSt, 0, 1, CarKind.Van)], "Lovely noise, that. And there was a note in the glovebox."),
        new("Daz Fancies Himself", 2, 220, ["Trev showed me the note. It says \"ask Daz\".", "Daz won't talk to anybody who can't beat him to Lyde Green.", "So beat him to Lyde Green."], [new(Do.Beat, "Beat Daz to Lyde Green", Lyde, 0, 0, CarKind.Hatch, "Daz")], "He's sulking, but he talked. It's somebody called the Gnome King."),
        new("Look Over There", 2, 240, ["I need to get into that lock-up, and the police are parked outside.", "So give them something else to look at. You're good at that.", "Then lose them. I don't want them following you back here."], [new(Do.Lose, "Lose the police"), new(Do.Go, "Get back to Dinah", new(-172, 256), 9)], "I'm in. You would not believe how many gnomes there are."),
        new("Heavy Lifting", 1, 320, ["They're shifting the gnomes tonight, in a big truck.", "You'll bounce off it in that thing. Get something heavy.", "The Gaffer's what you want. It's a pickup. Ring for one."], [new(Do.Wreck, "Stop the gnome truck", Overend, 0, 1, CarKind.Pickup), new(Do.Collect, "Rescue the gnomes", Overend, 9, 10)], "Ten gnomes! And not a scratch on 'em. Well, some.", CarKind.Pickup),
        new("The Gnome King", 2, 1000, ["It's him. The Gnome King. He's making a run for it in his hot rod.", "Chase him down before he gets out of Cradley.", "After that every copper in town will want a word. Good luck."], [new(Do.Tail, "Don't lose the Gnome King", Barrs, 19, 0, CarKind.HotRod), new(Do.Wreck, "Wreck his hot rod", Barrs, 0, 1, CarKind.HotRod), new(Do.Lose, "Lose the police"), new(Do.Go, "Take the golden gnome to Beryl", new(54, 79), 8)], "You've got my golden gnome back! Come here, bab. Kettle's on."),
        // ---- the second story: a man with a clipboard
        new("New Neighbours", 3, 200, ["Thirty years I drove the 243 up this hill. Never seen owt like it.", "\"Slick Homes. Luxury Living.\" Boards up on every corner!", "They want to flatten the high street. Flatten his boards first."], [new(Do.Boards, "Smash Slick Homes billboards", default, 0, 5)], "That's shifted the view for the better."),
        new("Gravy Boat", 4, 220, ["Winston says you're all right. I'm feeding everyone who's fighting this.", "Take this pan of gravy up to Abbey Road. It is full to the brim.", "Every bump is a chip with nothing on it. Think about that."], [new(Do.Carry, "Get the gravy there without spilling it", Abbey, 8.5f)], "There's enough left. Just about."),
        new("Council Business", 5, 240, ["I'm from the council. No, sit down, I'm on your side.", "Somebody signed off these flats, and it wasn't me.", "His black car leaves here every day. I'd like to know where it goes."], [new(Do.Tail, "Follow Slick's black car", Barrs, 16, 0, CarKind.Saloon, "Slick")], "The golf club. Of course it's the golf club."),
        new("Flash Photography", 5, 260, ["Slick's telling everyone the roads here are dead quiet.", "The council believes whatever the speed cameras say.", "So give them something to look at. Four times. Quickly."], [new(Do.Flash, "Set off speed cameras at over 45 mph", default, 0, 4)], "Busiest road in the Midlands, on paper."),
        new("Sit-In", 4, 300, ["They're sending lads to board up my cafe, today!", "I am staying put, and so are you.", "Hold them off till the telly people get here."], [new(Do.Go, "Get to Nush's cafe", new(230, 190)), new(Do.Hold, "Hold out till the cameras come", new(230, 190), 0, 60, Who: "Slick")], "You were on the telly! Only your elbow, but still."),
        new("Sign Here, Here and Here", 3, 280, ["Three hundred people have signed our petition.", "And Colin's left it on the roof of his car, hasn't he.", "It's all over Cradley. Get it before the rain does."], [new(Do.Collect, "Catch the petition", Homer, 9.5f, 12, Item: 5), new(Do.Go, "Give it back to Winston", new(-90, -40), 10)], "One of these is signed \"Batman\". We'll keep it."),
        new("Drawing a Crowd", 4, 300, ["Nobody listens to a petition. They listen to a crowd.", "And nothing draws a crowd in Cradley like some idiot in a car.", "No offence. Go and be an idiot in a car."], [new(Do.Drift, "Show off: drift for the crowd", default, 0, 1500)], "Two hundred people! And a burger van!"),
        new("The Last 243", 3, 450, ["The meeting's tonight, and Slick's cancelled the buses.", "Well, I've still got my hat. You'll need to bring the bus.", "Pick everybody up. Mind the wing mirrors."], [new(Do.Collect, "Pick up everyone going to the meeting", HighSt, 4.4f, 8, Item: 10), new(Do.Go, "Drop them at the meeting", Colman, 5f)], "Full house. Tickets, please. Only joking.", CarKind.Bus),
        new("Heavy Plant", 3, 480, ["He's not waiting for the vote. There's a digger crew on its way!", "Their truck's got all the keys in it.", "No truck, no keys. No keys, no digging."], [new(Do.Wreck, "Stop Slick's truck", Overend, 0, 1, CarKind.Pickup, "Slick"), new(Do.Brawl, "Have a word with the crew", default, 0, 6, Who: "LLHLBT")], "Best bit of demolition he'll see all year."),
        new("Special Delivery", 5, 520, ["The vote's done. These are the votes. In this box.", "Slick's sent a car to get to the count before us, with a different box.", "Beat it there. And don't drop them."], [new(Do.Beat, "Beat Slick's car to the count", Lyde, 0, 0, CarKind.Saloon, "Slick"), new(Do.Carry, "Take the votes to Colin", new(168, -249), 8)], "Four hundred against, one for. I wonder who that was."),
        new("Ink Still Wet", 5, 560, ["He's forged it. Planning permission, with my name on it!", "It's in his office on the estate, with half a rugby team outside.", "I can't ask you to go in there. I'm not asking. I'm just saying."], [new(Do.Go, "Get to Slick's site office", Estate), new(Do.Brawl, "Get past Slick's security", default, 0, 8, Who: "LBHLTHBL"), new(Do.Lose, "Lose the police"), new(Do.Go, "Take the papers to Colin", new(168, -249), 9)], "He's spelt \"Colin\" with two Ls. The nerve."),
        new("Planning Permission", 3, 2500, ["That's it. He's finished, and he knows it.", "He's making a run for it with the whole high street fund.", "Everybody's money, that is. Go and get it back."], [new(Do.Tail, "Don't lose Rupert Slick", Estate, 20, 0, CarKind.Sports, "Slick"), new(Do.Wreck, "Wreck his car", Estate, 0, 1, CarKind.Sports, "Slick"), new(Do.Brawl, "Deal with his minders", default, 0, 9, Who: "HLBHTLBHL"), new(Do.Nab, "Catch Rupert Slick", Who: "Slick"), new(Do.Go, "Take everybody's money home", new(-90, -40), 9)], "Not one brick, bab. He never got one brick.")];

    public readonly List<Local> Locals = new(); public int Story; public Active? Job; public Job? Talking; public bool Closing; public int Line; public (string title, string why, int index, float t)? Failed; public (string title, int prize, float t, string after)? Passed; Vehicle? loaner;
    public int NextJob => Story % Jobs.Length; public Local Giver => Talking != null && Speaker != null ? Speaker : Locals[Jobs[NextJob].Who]; public int PrizeOf(int i) => Story >= Jobs.Length ? Jobs[i].Prize / 2 : Jobs[i].Prize;

    (Vector2 at, Vector2 dir) RoadAt(Vector2 near) { var (e, s, _) = Roads.Nearest(near, 4); var ed = Map.Edges[e]; var p = new Path(ed.Pts).Pos(M.Clamp(s, 3, MathF.Max(3, ed.Len - 3)), out var d); return (p, d); }
    /// Somewhere to stand at the side of a road, with a kerb to pull up at, as near as can be.
    Local? Verge(Vector2 near)
    {
        Local? best = null; float bd = 1e9f; foreach (var e in Map.Edges) { if (!e.Drivable || e.v <= 0 || e.Len < 14) continue; var path = new Path(e.Pts); for (float s = 7; s < e.Len - 7; s += 2) foreach (int k in new[] { -1, 1 }) { var q = path.Pos(s, out var d); float far = Vector2.Distance(q, near); if (far > bd || far > 200) continue; var o = M.RightOf(d) * k; var at = q + o * (e.w / 2 + e.v * .62f); if (Map.Push(at, .6f) != Vector2.Zero || Map.SurfaceAt(at) == Surf.Road || World.NearDoor(at, Map.Ground(at), 2.4f) != null || NearSchool(at) || Vector2.Distance(at, Start) < 12 || Booths.Any(b => Vector2.Distance(b.At, at) < 5) || Junks.Any(j => Vector2.Distance(j.At, at) < 1.6f)) continue; var kerb = q + o * (e.w / 2 - 1.4f); if (Map.SurfaceAt(kerb) != Surf.Road || Map.Push(kerb, 1.1f) != Vector2.Zero) continue; bd = far; best = new() { At = at, Dir = -o, Kerb = kerb, KerbYaw = M.Yaw(k > 0 ? -d : d) }; } }
        return best;
    }
    void PlaceLocals()
    {
        foreach (var c in Cast)
        {
            var best = Verge(c.near); if (best != null) best.Name = c.name;
            if (best == null) throw new InvalidOperationException("Nowhere for " + c.name); var b = best.Body = People.Extra(best.At, best.Dir); b.Style = c.style; b.Skin = c.skin; b.Top = c.top; b.Legs = c.legs; b.Hair = c.hair; b.Scale = c.name == "Beryl" ? .90f : 1.02f; Locals.Add(best);
        }
    }
    public Local? JobHere() { if (!Playing || Opening || Job != null || Race != null || Wanted || Frozen || Inside || Talking != null || Failed != null || Duty) return null; var g = Giver; float r = Car != null ? 8 : 2.4f; return Vector2.DistanceSquared(g.At, Focus) < r * r && (Car == null || Car.Speed < 4) ? g : null; }
    public void Talk() { if (JobHere() == null) return; Speaker = null; agreed = null; Talking = Jobs[NextJob]; Line = 0; Recite(); Closing = false; if (Car != null) Car.Vel = default; Vel = default; }
    void Recite() { var g = Giver; Speak(Talking!.Lines[Line], Speaker != null ? voice : g.Name is "Beryl" or "Dinah" or "Nush" ? 205 : g.Name == "Daz" ? 150 : 108, .7f, .2f, g.Name.Length * 7); }
    /// Next line of the conversation; the last one starts the job.
    public void Hear()
    {
        if (Talking is not { } j) return; if (Closing) { Talking = null; return; } if (++Line < j.Lines.Length) { Recite(); return; } Talking = null; if (agreed is { } go) { agreed = null; Speaker = null; go(); } else Begin(NextJob);
    }
    public void Begin(int i)
    {
        var j = Jobs[i]; if (j.Needs is { } need && Car?.S.Kind != need) { Say($"Come back in {A(Models.Spec(need).Name)}"); return; } EndRace(); Failed = null; Job = new() { Job = j, Index = i, Came = Car?.S.Kind ?? Mine?.S.Kind ?? CarKind.Nova }; Start_();
    }
    static string A(string n) => ("AEIOUaeiou".Contains(n[0]) ? "an " : "a ") + n.ToLowerInvariant();
    float Length(Vector2 a, Vector2 b) => Roads.Go(a, b)?.Len ?? Vector2.Distance(a, b) * 1.4f;
    void Start_()
    {
        var a = Job!; var s = a.Now; a.Clock = -1; a.Got = 0; a.Far = a.Near = a.Pinned = 0; a.Run = null; a.Things.Clear(); a.Banner = 2.5f; a.Way = null; a.WayT = 0; a.Goal = s.To == default ? default : RoadAt(s.To).at;
        switch (s.What)
        {
            case Do.Go: if (!a.Side) foreach (var l in Locals) if (Vector2.Distance(l.At, a.Goal) < 40) a.Goal = l.Kerb; if (s.Pace > 0) a.Clock = 25 + Length(Focus, a.Goal) / s.Pace; break;
            case Do.Collect:
                // strung out along the way there, so that there is a line to drive
                var from = a.Step > 0 && a.Target != null ? a.Target.Pos : Focus; var way = Vector2.Distance(from, a.Goal) > 150 ? Roads.Go(from, a.Goal) : Roads.Go(a.Goal, RoadAt(Furlong).at); way ??= new Path([from, a.Goal]); var r = new Random(a.Index * 31 + 5); float len = MathF.Min(way.Len, 90 * s.N); for (int i = 0; i < s.N; i++) { var p = way.Pos(MathF.Min(way.Len - 2, 25 + (len - 30) * i / MathF.Max(1, s.N - 1)), out var d); float side = ((float)r.NextDouble() - .5f) * 5; a.Things.Add(Map.SurfaceAt(p + M.RightOf(d) * side) == Surf.Road && Map.Push(p + M.RightOf(d) * side, 1.3f) == Vector2.Zero ? p + M.RightOf(d) * side : p); }
                a.Clock = 30 + (Length(Focus, a.Things[0]) + len) / s.Pace; break;
            case Do.Boards: BoardsDown = 0; break; case Do.Flash: Flashes = 0; break; case Do.Drift: Slid = 0; a.Clock = 150; break;
            case Do.Carry: a.Load = 1; a.Clock = 30 + Length(Focus, a.Goal) / s.Pace; foreach (var l in Locals) if (Vector2.Distance(l.At, a.Goal) < 40) a.Goal = l.Kerb; break;
            case Do.Hold: a.Clock = -1; a.Left = s.N; a.Foes = []; a.Sent = 0; a.Paint = Suit; break;
            case Do.Smash: a.Got = 0; Smashed = 0; a.Clock = 150; break;
            case Do.Tail: { var (at, dir) = Ahead(30); /* on the way you would drive, never the next road over */ if (Roads.Go(Focus, a.Goal, Car?.F ?? default) is { Len: > 80 } mine) at = mine.Pos(38, out dir); Spawn_(s, at, dir); if (Roads.Go(at, a.Goal, dir) is { } w) a.Dr!.Follow(w); a.Dr!.Top = s.Pace; break; }
            case Do.Wreck: if (a.Target == null || a.Target.Wreck || a.Target.S.Kind != s.Kind) { var (at, dir) = Ahead(70); Spawn_(s, at, dir); } a.Dr!.Top = 17; a.Clock = 240; break;
            case Do.Beat: { var f = Car ?? Mine; var (at, dir) = Ahead(10); Spawn_(s, at, dir); a.Target!.Boost = 1; if (Roads.Go(at, a.Goal, dir) is { } w) a.Dr!.Follow(w); a.Dr!.Top = 24; break; }
            case Do.Lose: Offend(1.1f); Offend(1); break;
            case Do.Stop: { var (at, dir) = Ahead(85); Spawn_(s, at, dir); a.Dr!.Top = s.Pace; break; }
            case Do.Nab: a.Run = LetRun(); if (s.Who == "Nev") { var b = a.Run.P; b.Top = new(.46f, .20f, .62f); b.Legs = Purple * .5f; b.Hair = new(.70f, .70f, .74f); b.Style = 3; b.Scale = 1.28f; b.Grubb = true; } else if (s.Who == "Slick") { var b = a.Run.P; b.Top = Suit * 1.6f; b.Legs = Suit; b.Hair = new(.93f, .80f, .42f); b.Style = 3; b.Grubb = true; } break;
            case Do.Brawl: if (!a.Side) a.Paint = Suit; SquareUp(a); break;
        }
    }
    (Vector2, Vector2) Ahead(float by)
    { // a clear bit of road a little way off, pointing away from the player
        var (p, d) = RoadAt(Focus); var f = Car != null ? Car.F : M.Fwd(Yaw); if (Vector2.Dot(d, f) < 0) d = -d; var goal = Job!.Goal != default ? Job.Goal : RoadAt(Banners).at; var w = Roads.Go(p, goal, d); if (w == null || w.Len < by + 12) return (p + d * 6, d); var q = w.Pos(by, out var qd); return (q, qd);
    }
    void Spawn_(Step s, Vector2 at, Vector2 dir)
    {
        var a = Job!; foreach (var t in Traffic.Cars.ToArray()) if (Vector2.Distance(t.V.Pos, at) < 16) Traffic.Take(t); foreach (var v in ParkedNear(at, 20).ToArray()) if (v != Mine && Vector2.Distance(v.Pos, at) < 5) { Unpark(v); loose.Remove(v); }
        a.Target = new Vehicle(Models.Spec(s.Kind), at - M.RightOf(dir) * 1.5f, M.Yaw(dir), s.Kind switch { CarKind.Van => new(.95f, .95f, .94f), CarKind.HotRod => new(.86f, .62f, .08f), CarKind.Pickup => new(.40f, .16f, .46f), _ => new(.98f, .78f, .05f) }); if (a.Side) a.Target.Colour = a.Paint; if (s.Who == "Slick") a.Target.Colour = new(.05f, .05f, .07f); a.Target.Snap(Map); a.Dr = new Driver(a.Target);
    }
    /// The car the job is about, for everything that has to steer round it, hit it or draw it.
    public Vehicle? Quarry => Job?.Target is { Wreck: false } v ? v : null;
    /// Keeps the quarry moving: round and round the town if it is running away, or to where it is going.
    (float, float) Flee(float dt, IEnumerable<Vehicle> others)
    {
        var a = Job!; var d = a.Dr!; if (a.Banner > 1.2f && a.Now.What is not (Do.Wreck or Do.Stop)) return (0, 0); if (a.Now.What is Do.Wreck or Do.Stop) { float full = a.Now.What == Do.Stop ? a.Now.Pace : 18; float gap = Vector2.Distance(Focus, d.V.Pos); d.Top = gap > 160 ? 9 : gap > 70 ? 14 : full; if (d.P == null || d.D > d.P.Len - 25) { var goals = new[] { HighSt, Banners, Colman, Overend, CLane, Beech }; if (Roads.Go(d.V.Pos, RoadAt(goals[rnd.Next(goals.Length)]).at, d.V.F) is { Len: > 60 } w) d.Follow(w); } } else if (a.Now.What == Do.Tail) { float gap = Vector2.Distance(Focus, d.V.Pos); d.Top = a.Now.Pace * (gap > 105 ? .3f : gap > 75 ? .6f : gap > 50 ? .85f : 1); }
        if (a.Now.What == Do.Beat && a.Way is { } mw && d.P is { } dp) { float lead = mw.Len - (dp.Len - d.D); d.Top = M.Clamp(23.5f - lead / 11, 14, 28); } // eases off in front, digs in behind
        if (d.P == null || d.D > d.P.Len - 6) return (d.V.Speed > .5f ? -.5f : 0, 0); return d.Think(dt, null, others);
    }
    void Missions(float dt)
    {
        if (Failed is { } f) { Failed = f.t > 12 ? null : f with { t = f.t + dt }; } if (Passed is { } pd) Passed = pd.t > 5 ? null : pd with { t = pd.t + dt };
        foreach (var l in Locals) { l.Body.Phase += dt * 2; var to = Vector2.Distance(Focus, l.At) < 12 ? M.Norm(Focus - l.At) : l.Dir; l.Body.Dir = M.Norm(Vector2.Lerp(l.Body.Dir, to, M.Damp(5, dt))); }
        if (Job is not { } a) return; if (!Playing) { Drop(); return; } if (Frozen) { Fail(OutT > 0 ? "You were knocked out" : "You got nicked"); return; } var s = a.Now; a.Banner -= dt; var me = Focus; bool right = a.Job.Needs is not { } need || Car?.S.Kind == need;
        if (a.Job.Needs is { } nk && Car is { Wreck: false } == false && a.Target == null && !Cars(me, 40).Any(v => v.S.Kind == nk && !v.Wreck)) { Fail($"You need {A(Models.Spec(nk).Name)} for this"); return; }
        if (a.Clock > 0) { float was = a.Clock; a.Clock -= dt; if (a.Clock < 10 && MathF.Ceiling(was) != MathF.Ceiling(a.Clock)) Audio.Beep(700); if (a.Clock <= 0) { Fail("Out of time"); return; } }
        if ((a.WayT -= dt) <= 0) { a.WayT = 1.5f; var to = Aim(); a.Way = to is { } g && Vector2.Distance(g, me) > 25 ? Roads.Go(me, g, Car?.F ?? default) : null; }
        switch (s.What)
        {
            case Do.Go: if ((Vector2.Distance(me, a.Goal) < (Car != null ? 7 : 4) || a.Side && Car == null && Vector2.Distance(me, s.To) < 5 || Flying && !a.Cab && Vector2.Distance(me, a.Goal) < 14) && (Car == null ? !a.Cab : Car.Speed < 9) && right) Next(); break;
            case Do.Collect: for (int i = a.Things.Count - 1; i >= 0; i--) if (right && Vector2.Distance(me, a.Things[i]) < (Car != null ? 3.4f : Flying ? 8 : 1.6f)) { a.Things.RemoveAt(i); a.Got++; a.WayT = 0; Audio.Coin(); Show(FxKind.Pow, On(me, 2.4f), default, .9f, $"{a.Got} OF {s.N}"); } if (a.Things.Count == 0) Next(); break;
            case Do.Boards: if ((a.Got = BoardsDown) >= s.N || Hoardings.All(h => h.Down)) Next(); break;
            case Do.Flash: if ((a.Got = Flashes) >= s.N) Next(); break;
            case Do.Drift: a.Got = (int)(Slid + DriftShown); if (a.Got >= s.N) Next(); break;
            case Do.Carry: if (Car is { } cv) { float jolt = (cv.Vel - a.LastV).Length() / MathF.Max(dt, .001f); if (a.Banner < 2 && jolt > 16) a.Load -= MathF.Min((jolt - 16) * dt * .014f, .16f); a.LastV = cv.Vel; } if (a.Load <= .25f) { Fail("You spilt it"); break; } if (Vector2.Distance(me, a.Goal) < (Car != null ? 7 : 4) && (Car == null || Car.Speed < 9)) Next(); break;
            case Do.Hold: Siege(a, dt); break;
            case Do.Smash: if (Smashed > a.Got) { a.Got = Smashed; if (a.Got >= s.N) Next(); } break;
            case Do.Lose: if (!Wanted) Next(); break;
            case Do.Tail: { float gap = Vector2.Distance(me, a.Target!.Pos); if (a.Target.Wreck || a.Target.Hp < 85) { Fail("They know it's you now"); break; } a.Far = gap > 145 ? a.Far + dt : 0; a.Near = gap < 9 && a.Banner < 0 ? a.Near + dt : MathF.Max(0, a.Near - dt); if (a.Far > 8) Fail("They got away"); else if (a.Near > 3) Fail("Too close. They spotted you"); else if (a.Dr!.P is { } p && a.Dr.D > p.Len - 14 && gap < 90) Next(); break; }
            case Do.Wreck: { float gap = Vector2.Distance(me, a.Target!.Pos); if (a.Target.Hp <= 0) { a.Goal = a.Target.Pos; if (a.Target.Wreck) Next(); break; } a.Far = gap > 320 ? a.Far + dt : 0; if (a.Far > 8) Fail("They got away"); break; }
            case Do.Stop: { float gap = Vector2.Distance(me, a.Target!.Pos); a.Pinned = gap < 8.5f && a.Target.Speed < 3 && a.Banner < 0 ? a.Pinned + dt : MathF.Max(0, a.Pinned - dt); if (a.Target.Hp <= 45 || a.Pinned > 1.6f) { a.Target.Vel *= .3f; Show(FxKind.Pow, On(a.Target.Pos, 2.4f), default, 1.4f, "NICKED!"); Next(); break; } a.Far = gap > 260 ? a.Far + dt : 0; if (a.Far > 8) Fail("They got away"); break; }
            case Do.Nab: ChaseOnFoot(a, dt); break;
            case Do.Brawl: Brawl(a, dt); break;
            case Do.Beat: if (Vector2.Distance(me, a.Goal) < 11) Next(); else if (a.Dr!.P is { } bp && a.Dr.D > bp.Len - 9 || a.Target!.Wreck) { if (a.Target!.Wreck) Next(); else Fail($"{s.Who} got there first"); } break;
        }
    }
    /// Where the arrow points.
    public Vector2? Aim() => Job is not { } a ? null : a.Now.What switch { Do.Go or Do.Beat or Do.Carry => a.Goal, Do.Hold => a.Foes.Any(h => !h.Out) ? a.Foes.Where(h => !h.Out).Select(h => h.P.Pos).MinBy(p => Vector2.DistanceSquared(p, Focus)) : a.Goal, Do.Boards => Hoardings.Where(h => !h.Down).Select(h => (Vector2?)h.At).MinBy(p => Vector2.DistanceSquared(p!.Value, Focus)), Do.Flash => SpeedCams.Where(q => q.Cool <= 0).Select(q => (Vector2?)q.At).MinBy(p => Vector2.DistanceSquared(p!.Value, Focus)), Do.Collect => a.Things.Count > 0 ? a.Things[0] : null, Do.Tail or Do.Wreck or Do.Stop => a.Target?.Pos, Do.Nab => a.Run?.P.Pos, Do.Brawl => a.Foes.Where(h => !h.Out).Select(h => (Vector2?)h.P.Pos).MinBy(p => Vector2.DistanceSquared(p!.Value, Focus)) ?? a.Goal, Do.Smash => Junks.Where(j => j.Gone <= 0).Select(j => (Vector2?)j.At).MinBy(p => Vector2.DistanceSquared(p!.Value, Focus)), _ => null };
    void Next()
    {
        var a = Job!; Audio.Beep(1040); a.Each?.Invoke(a.Step); bool keep = a.Step + 1 < a.Job.Steps.Length && a.Job.Steps[a.Step + 1] is { What: Do.Wreck } n && n.Kind == a.Now.Kind || a.Now.What == Do.Wreck; if (!keep) Away(); if (++a.Step < a.Job.Steps.Length) { Start_(); if (a.Now.What is not (Do.Wreck or Do.Stop)) a.Target = null; return; }
        Away(); Job = null; if (a.Side) { Cash += a.Job.Prize; Passed = (a.Job.Name, a.Job.Prize, 0, a.Job.After); Audio.Coin(); a.Won?.Invoke(); Dirty = true; return; } Dirty = true; int prize = PrizeOf(a.Index); Cash += prize; Passed = (a.Job.Name, prize, 0, a.Job.After); Modules.Raise(new JobDone(a.Job.Name, prize)); Audio.Coin(); Story++; Heat = 0; if (Wanted) { Wanted = false; Police.Clear(); }
    }
    /// The quarry goes back to being an ordinary parked car.
    void Away() { if (Job?.Target is not { } v) return; if (!v.Wreck && !Parked.Contains(v)) { v.Vel = default; Park(v); } Job.Target = null; }
    void Drop() { Away(); if (Job is { } a) Stand(a); Job = null; }
    void Fail(string why) { if (Job is not { } a) return; if (a.Side) { a.Foes.ForEach(h => h.Out = true); Drop(); Audio.Thud(.5f); Say(why); a.Lost?.Invoke(); return; } Failed = (a.Job.Name, why, a.Index, 0); Drop(); Audio.Thud(.5f); }
    public void QuitJob() { if (Job is not { } a) return; Drop(); Say("Job abandoned"); if (a.Side) a.Lost?.Invoke(); }
    /// Straight back to the start of the job, with something to drive.
    public void Retry()
    {
        if (Failed is not { } f || Frozen) return; Failed = null; var j = Jobs[f.index]; var g = Locals[j.Who]; Police.Clear(); Wanted = false; Heat = 0; Hp = 100; foreach (var t in Traffic.Cars.ToArray()) if (Vector2.Distance(t.V.Pos, g.Kerb) < 14) Traffic.Take(t); foreach (var v in ParkedNear(g.Kerb, 12).ToArray()) if (v != Mine && Vector2.Distance(v.Pos, g.Kerb) < 6) { Unpark(v); loose.Remove(v); }
        if (Car is { Wreck: false, Hp: > 0 } mine && (j.Needs == null || mine.S.Kind == j.Needs)) { mine.Hp = 100; mine.Yaw = g.KerbYaw; MoveTo(g.Kerb); mine.Snap(Map); LookYaw = mine.Yaw; }
        else
        { // lent for the job, and not kept
            Leave(); if (Car != null) { Park(Car); Car = null; } var kind = j.Needs ?? CarKind.Nova; if (loaner != null) { Unpark(loaner); loose.Remove(loaner); } if (Mine is { } old && Vector2.Distance(old.Pos, g.Kerb) < 7) { Unpark(old); loose.Remove(old); Mine = null; } loaner = new Vehicle(Models.Spec(kind), g.Kerb, g.KerbYaw, PaintOf(kind)); loaner.Snap(Map); Park(loaner); Enter(loaner); Pos = g.Kerb;
        }
        Begin(f.index);
    }
}

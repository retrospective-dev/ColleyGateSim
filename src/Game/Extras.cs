using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// One of Slick Homes' billboards. They do not come back.
public sealed class Hoarding { public Vector2 At, Out; public int Text; public bool Down; }
public sealed class SpeedCam { public Vector2 At, Road, Dir; public float Cool, Flash; }
/// Something worth boasting about: how far along it is, and how far it goes.
public sealed record Feat(string Name, string How, Func<Sim, float> Have, float Need);

/// Things to do when there is nothing you have to do.
public sealed partial class Sim
{
    public readonly List<Hoarding> Hoardings = new(); public readonly List<SpeedCam> SpeedCams = new(); public const int BoardCount = 40, CamCount = 12, BoardCash = 15, BoardPrize = 2000; public int BoardsDown, Flashes; public float Slid;
    public Local Pit = null!; public static readonly string[] Slogans = ["Luxury Living", "Say Hello to Beige", "Now 40% Smaller", "Gnomes Not Permitted", "Studio Cupboards From £299,000", "Your High Street, Our Car Park", "Views of Other Flats", "Coming Soon Whether You Like It Or Not"];
    void PlaceExtras()
    {
        var r = new Random(77); (Vector2 at, Vector2 road, Vector2 dir, Vector2 o)? Spot(float gap, IEnumerable<Vector2> others, float school)
        {
            for (int t = 0; t < 900; t++) { var e = Map.Edges[r.Next(Map.Edges.Length)]; if (!e.Drivable || e.v < 1.6f || e.Len < 40) continue; var q = new Path(e.Pts).Pos(e.Len * (.2f + .6f * (float)r.NextDouble()), out var d); int k = r.Next(2) * 2 - 1; var o = M.RightOf(d) * k; var at = q + o * (e.w / 2 + e.v * .55f); if (MathF.Abs(q.X) > 900 || MathF.Abs(q.Y) > 900 || Map.Push(at, 1.1f) != Vector2.Zero || Map.SurfaceAt(at) == Surf.Road || World.NearDoor(at, Map.Ground(at), 3.5f) != null || NearSchool(at, school) || Vector2.Distance(at, Start) < 15 || others.Any(p => Vector2.Distance(p, at) < gap) || Places.Any(p => Vector2.Distance(p.At, at) < 4) || Booths.Any(b => Vector2.Distance(b.At, at) < 4) || Locals.Any(l => Vector2.Distance(l.At, at) < 5) || Junks.Any(j => Vector2.Distance(j.At, at) < 1.8f)) continue; return (at, q, d, o); } return null;
        }
        for (float gap = 150; gap > 40 && Hoardings.Count < BoardCount; gap -= 25) while (Hoardings.Count < BoardCount && Spot(gap, Hoardings.Select(h => h.At), 60) is { } s) Hoardings.Add(new() { At = s.at, Out = -s.o, Text = Hoardings.Count % Slogans.Length });
        for (float gap = 380; gap > 80 && SpeedCams.Count < CamCount; gap -= 60) while (SpeedCams.Count < CamCount && Spot(gap, SpeedCams.Select(h => h.At), 130) is { } s) { if (Hoardings.Any(h => Vector2.Distance(h.At, s.at) < 3)) break; SpeedCams.Add(new() { At = s.at, Road = s.road, Dir = s.dir }); }
        Pit = Verge(new(-250, -330)) ?? throw new InvalidOperationException("Nowhere for the Pit"); Pit.Name = "The Pit";
    }
    void Fell(Hoarding h, Vector2 push)
    {
        h.Down = true; BoardsDown++; Coins(h.At, BoardCash); Audio.Thud(.5f); Show(FxKind.Pow, On(h.At, 2.2f), default, 1.3f, "TIMBER!"); for (int i = 0; i < 4; i++) Bits.Add(new() { At = On(h.At, .8f + i * .4f), Vel = new(push.X * (.5f + i * .15f), 4 + i, push.Y * (.5f + i * .15f)), Kind = 5, Col = new(.96f, .94f, .88f) }); Dirty = true; int n = Hoardings.Count(q => q.Down); Say(n == BoardCount ? $"That's every last one of Slick's boards. £{BoardPrize:n0}!" : $"Slick Homes board {n} of {BoardCount}"); if (n == BoardCount) Cash += BoardPrize;
    }
    bool PunchBoard(Vector2 f, float reach) { foreach (var h in Hoardings) if (!h.Down && Vector2.Distance(h.At, Pos) < reach + .5f && Vector2.Dot(M.Norm(h.At - Pos), f) > .3f) { Fell(h, f * 4); return true; } return false; }

    // ---- taxi
    public bool Cabbing; public int Fares; public float FareClock; public People.Ped? Rider; public Vector2 RiderAt; float fareIn;
    static readonly string[] chat = ["\"Do you know a quick way?\"", "\"I'm not in a rush. Well, I am.\"", "\"Last driver talked the whole way. I loved it.\"", "\"Is that smell you or the car?\"", "\"Mind the cat. No, the other cat.\"", "\"My nan drives faster than this.\"", "\"Can you wait outside? I might not be long.\"", "\"I've left the iron on.\""];
    public void ToggleCab()
    {
        if (!Playing) return; if (Cabbing) { StopCab(); return; } if (Job != null || Race != null || Wanted || Duty || Frozen) { Say("Not right now"); return; } if (Car is not { Wreck: false }) { Say("You need a car to be a taxi"); return; } Cabbing = true; Fares = 0; fareIn = 1; Say(Prompt.Or("Taxi light's on. J to stop", "Taxi light's on. D-pad right to stop"));
    }
    void StopCab() { if (!Cabbing) return; Cabbing = false; if (Job?.Cab == true) { var a = Job; Drop(); _ = a; } Rider = null; Best_("Fares in a row", Fares); Say(Fares > 0 ? $"Taxi light's off. {Fares} fares" : "Taxi light's off"); }
    void Cab(float dt)
    {
        if (!Cabbing) return; if (Wanted || Frozen || Duty || Race != null || Job is { Cab: false }) { StopCab(); return; } if (Job is { Cab: true } a) { FareClock = a.Clock; if (a.Step == 1) Rider = null; return; } if ((fareIn -= dt) > 0 || Car == null) return;
        if (Somewhere(70, 330) is not { } from || Somewhere(280, 950) is not { } to) { fareIn = 1; return; } from = RoadAt(from).at; to = RoadAt(to).at; float len = Length(from, to); if (len < 220) { fareIn = .2f; return; } string street = Map.StreetAt(to, out _); int fare = 6 + (int)(len * .035f); float allowed = 25 + len / 10.5f; var (rp, rd) = RoadAt(from); var side = Verge(rp) is { } v && Vector2.Distance(v.At, rp) < 25 ? v.At : rp + M.RightOf(rd) * 4; Rider = People.Extra(side, M.Norm(rp - side)); RiderAt = side;
        Side($"Fare to {street}", fare, chat[Rand(chat.Length)], [new(Do.Go, "Pick up your fare", rp), new(Do.Go, $"Take them to {street}", to, 10.5f)], () => { Fares++; Tally("Fares", 1); Best_("Fares in a row", Fares); int tip = (int)(fare * M.Clamp(FareClock / allowed, 0, .8f) * (1 + MathF.Min(Fares, 10) * .1f)); if (tip > 0) { Cash += tip; Say($"£{tip} tip. {Fares} in a row"); } fareIn = 2.5f; }, () => { Rider = null; Say("They got the bus instead"); Fares = 0; fareIn = 3; }); Job!.Cab = true;
    }

    // ---- the Pit: bare-knuckle, ten rounds, winnings paid as you go
    static readonly (int n, string mix)[] rounds = [(1, "L"), (2, "LL"), (2, "LB"), (3, "LLT"), (1, "H"), (4, "LBLT"), (4, "HLBL"), (5, "BBLTL"), (5, "HBTHL"), (8, "HLBHTBHL")];
    public bool AtPit => Playing && Car == null && !Inside && !Frozen && Job == null && Race == null && !Wanted && !Duty && Talking == null && Vector2.Distance(Pos, Pit.At) < 2.6f;
    public void FightNight()
    {
        if (!AtPit) return; StopCab(); int purse = 0; Side("The Pit", 0, "Ten rounds! They're naming a sandwich after you.", rounds.Select((q, i) => new Step(Do.Brawl, $"Round {i + 1} of {rounds.Length}", Pit.Kerb, 0, q.n, Who: q.mix)).ToArray(), () => { Best_("Pit rounds", rounds.Length); Tally("Pit wins", 1); Cash += 500; Show(FxKind.Cash, On(Pos, 2), default, 1.5f, "+£500"); }, () => Say(purse > 0 ? $"You kept £{purse} of winnings" : "Not your night"), new(.62f, .24f, .06f)); Job!.Each = i => { int win = 20 + i * 15; purse += win; Cash += win; Best_("Pit rounds", i + 1); Hp = MathF.Min(100, Hp + 28); Show(FxKind.Cash, On(Pos, 2), default, 1.2f, $"+£{win}"); };
    }

    /// Keep them out until the clock runs down.
    void Siege(Active a, float dt)
    {
        float gap = Vector2.Distance(Focus, a.Goal); a.Far = gap > 32 || Inside ? a.Far + dt : 0; if (a.Far > 8) { Fail("You left them to it"); return; } if (gap < 32) a.Left -= dt; a.Got = a.Foes.Count(h => h.Out); if (a.Left <= 0) { Stand(a); Next(); return; }
        if (a.Foes.Count(h => !h.Out) < 2 + Tough && a.Left > 5 && (a.Load -= dt * .35f) <= 0) { int i = a.Sent++; if (Bring(a.Goal, null, i, true, 8, 20, Letter("LBLTLHBL"[i % 8]), a.Paint) is { } h) a.Foes.Add(h); a.Load = .8f; }
    }

    // ---- somebody always wants something
    float happenIn = 150; int lastHap = -1;
    void Happenings(float dt)
    {
        if (!Playing || Duty || Cabbing || Job != null || Race != null || Wanted || Frozen || Inside || Talking != null || Ringing != null || Visiting != null || Failed != null) return; if ((happenIn -= dt) > 0) return; happenIn = 190 + Rand(150); int k = Rand(HapCount); if (k == lastHap) k = (k + 1) % HapCount; lastHap = k; Happen(k);
    }
    public const int HapCount = 8;
    public bool Happen(int k)
    {
        if (Somewhere(120, 420) is not { } at || Somewhere(300, 800) is not { } far) return false; string S(Vector2 p) => Map.StreetAt(p, out _); void Won() => Tally("Good turns", 1);
        void Call(string who, string text, string name, int pay, string after, Vector3 paint, params Step[] steps) => Ring_(who, text, 16, () => Side(name, pay, after, steps, Won, null, paint));
        switch (k)
        {
            case 0: Call("Beryl", "He's had my handbag! Him there, running!", "Handbags", 60, "All there. Even the mints.", default, new Step(Do.Nab, "Catch the bag snatcher")); break;
            case 1: Call("Trev", $"Some lads are kicking my van in on {S(at)}!", "Van Damage", 90, "They've only done the side I don't like.", new(.45f, .12f, .10f), new Step(Do.Go, $"Get to {S(at)}", at, 10), new Step(Do.Brawl, "Pull them off the van", at, 0, 4, Who: "LLBL")); break;
            case 2: Call("Daz", $"You. Me. {S(far)}. Now. Unless you're scared.", "Grudge Match", 110, "He says the sun was in his eyes.", new(.98f, .78f, .05f), new Step(Do.Beat, $"Beat Daz to {S(far)}", far, 0, 0, CarKind.Hatch, "Daz")); break;
            case 3: Call("Nush", $"Wedding cake. Three tiers. {S(far)}. Do not brake.", "Tiers Before Bedtime", 120, "Two and a half tiers. They'll never know.", default, new Step(Do.Carry, $"Take the cake to {S(far)}", far, 9)); break;
            case 4: Call("Winston", "Somebody's driving off in my neighbour's car!", "Not His Car", 100, "She says ta. She says fix the bumper.", new(.10f, .46f, .72f), new Step(Do.Stop, "Stop the stolen car", at, 18, 0, CarKind.Hatch)); break;
            case 5: Call("Dinah", "A crate of footballs has gone all down the hill.", "Loose Balls", 80, "One's still in the canal. Leave it.", default, new Step(Do.Collect, "Round up the boxes", far, 9.5f, 8, Item: 0)); break;
            case 6: Call("Colin", "Would you get us one more photo off the speed cameras? For the file.", "One for the File", 70, "Lovely. Very blurred.", default, new Step(Do.Flash, "Set off two cameras at over 45 mph", default, 0, 2)); break;
            default: Call("Trev", "There's a feller here doubts you can drift. I've got a tenner on it.", "Prove It", 90, "Easiest tenner I ever made.", default, new Step(Do.Drift, "Drift like you mean it", default, 0, 700)); break;
        }
        return true;
    }

    // ---- once a frame
    public readonly HashSet<string> Feats = new(); public (Feat f, float t)? Boast; float featIn; int featAt;
    void Extras(float dt)
    {
        if (!Playing) { Cabbing = false; return; } Cab(dt); Happenings(dt); var me = Focus;
        if (Car is { } v)
        {
            Tally("Driven", v.Speed * dt); if (v.Air) Tally("Airborne", dt); Best_("Top speed", v.Speed * 2.237f); if (v.Speed > 4) foreach (var h in Hoardings) if (!h.Down && Vector2.DistanceSquared(h.At, me) < 64) for (int i = 0; i < v.Circles; i++) if (Vector2.Distance(v.Circle(i), h.At) < v.Rad + .9f) { Fell(h, v.Vel); break; }
            for (int i = 0; i < SpeedCams.Count; i++) { var q = SpeedCams[i]; if (q.Cool > 0 || Vector2.DistanceSquared(q.Road, me) > 81 || v.Speed * 2.237f < 45) continue; q.Cool = 10; q.Flash = .5f; Flashes++; float mph = v.Speed * 2.237f, was = Count("Camera " + i); Best_("Camera " + i, mph); Audio.Beep(1500); Shake = MathF.Max(Shake, .05f); int pay = (was < 45 ? 40 : 0) + (was < 60 && mph >= 60 ? 80 : 0); if (pay > 0) Coins(me, pay); Say($"FLASH! {mph:0} mph" + (was >= 45 ? mph > was ? ", your best here" : $". Best {was:0}" : "")); Dirty = true; }
        }
        else Tally("Walked", Vel.Length() * dt);
        foreach (var q in SpeedCams) { q.Cool -= dt; q.Flash -= dt; } if (Boast is { } b) Boast = b.t > 5 ? null : (b.f, b.t + dt); else if ((featIn -= dt) <= 0) { featIn = .05f; var f = AllFeats[featAt++ % AllFeats.Length]; if (!Feats.Contains(f.Name) && f.Have(this) >= f.Need) { Feats.Add(f.Name); Boast = (f, 0); Audio.Beep(1180); Dirty = true; } }
    }
    static Feat Ct(string name, string how, string what, float need) => new(name, how, s => s.Count(what), need);
    static Feat[]? allFeats; public static Feat[] AllFeats => allFeats ??= [ // made on first use: it counts jobs, races and cars, which must exist first
        new("Bread Winner", "Finish your first job", s => s.Story, 1), new("Gnome Man's Land", "See off the Gnome King", s => s.Story, 10), new("Save Our High Street", "Finish the second story", s => s.Story, Jobs.Length), new("Gnome Is Where the Heart Is", "Find every golden gnome", s => s.Found.Count, GnomeCount), new("Hoarder", "Flatten ten Slick Homes boards", s => s.Hoardings.Count(h => h.Down), 10), new("Planning Objection", "Flatten all forty", s => s.Hoardings.Count(h => h.Down), BoardCount), new("Say Cheese", "Set off every speed camera", s => Enumerable.Range(0, CamCount).Count(i => s.Count("Camera " + i) >= 45), CamCount), new("Points on Your Licence", "Every camera at 60 mph", s => Enumerable.Range(0, CamCount).Count(i => s.Count("Camera " + i) >= 60), CamCount),
        new("First Past the Chippy", "Win a race", s => s.Won.Count, 1), new("Clean Sweep", "Win every race", s => s.Won.Count, Races.Length), new("Two Car Garage", "Own two cars", s => s.Owned.Count, 2), new("Car Park", "Own ten cars", s => s.Owned.Count, 10), new("Showroom", "Own every car", s => s.Owned.Count, Deals.Length), Ct("Ton Up", "Reach 100 mph", "Top speed", 100), Ct("Sunday Driver", "Drive ten miles", "Driven", 16093), Ct("Knowledge", "Drive a hundred miles", "Driven", 160934), Ct("Leg It", "Walk two miles", "Walked", 3219), Ct("Mostly Airborne", "Spend a minute off the ground in a car", "Airborne", 60), Ct("Sideways", "Score 1,000 in one drift", "Best drift", 1000), Ct("Completely Sideways", "Score 4,000 in one drift", "Best drift", 4000),
        Ct("Want a Lift?", "Finish a taxi fare", "Fares", 1), Ct("Cabbie", "Finish 25 taxi fares", "Fares", 25), Ct("Five Star", "Ten fares in a row", "Fares in a row", 10), Ct("Good Neighbour", "Do ten good turns", "Good turns", 10),
        Ct("Handy", "Knock out ten people who asked for it", "Knocked out", 10), Ct("Very Handy", "Knock out a hundred", "Knocked out", 100), Ct("Not Today", "Parry ten attacks", "Parried", 10), Ct("Fancy Footwork", "Dodge 25 attacks", "Dodged", 25), Ct("One Two Three", "Land 50 full combos", "Combos", 50), Ct("Bigger They Are", "Floor ten of the big ones", "Big ones floored", 10), Ct("Halfway House", "Reach round five in the Pit", "Pit rounds", 5), Ct("Pit Boss", "Win all ten rounds in the Pit", "Pit rounds", 10),
        new("Under New Management", "Buy a shop", s => s.Places.Count(p => p.Mine && p.Sort == Sort.Shop), 1), new("Home Sweet Home", "Buy a home", s => s.Places.Count(p => p.Mine && p.Sort == Sort.House), 1), new("Half the High Street", "Own five shops", s => s.Places.Count(p => p.Mine && p.Sort == Sort.Shop), 5), new("The Lot", "Own every place in town", s => s.Owns, 17), new("People Person", "Have five people on the payroll", s => s.Payroll.Count, 5), new("Loaded", "Have £25,000 in your pocket", s => s.Cash, 25000), new("Neville Again", "Finish off the Grubbs", s => s.Nev, 2),
        new("Evening All", "Join the police", s => s.Points > 0 || s.Duty ? 1 : 0, 1), new("Gaffer", "Make Chief Constable", s => s.Rank, 5),
        new("Mind Your Own", "Make a mate", s => s.Add_On<Mates>().Count, 1), new("The Whole Gang", "Win all four of them over", s => s.Add_On<Mates>().Count, 4), new("Nothing to Declare", "Pull off a heist", s => s.Add_On<Heists>().Done, 1), new("Clean as a Whistle", "Pull off all three", s => s.Add_On<Heists>().Done, 3), new("Order Up", "Bring Sparky ten cars", s => s.Add_On<Chopshop>().Sold, 10), Ct("Case Closed", "Solve a case", "Cases solved", 1), Ct("Eliminate the Impossible", "Solve ten", "Cases solved", 10), Ct("Last Banger Standing", "Win a demolition derby", "Derby wins", 1),
        Ct("Time, Gentlemen", "Win five pub games", "Pub games won", 5), new("Mantelpiece", "Earn ten trophies", s => s.Add_On<Homes_>().Trophies, 10), Ct("Say Halesowen", "Take ten photos", "Photos", 10)];
}

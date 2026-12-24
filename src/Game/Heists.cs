using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Big jobs: pick the target, the crew and the way in, open the safe, and get away with it. The only people robbed are crooks.
public sealed class Heists : Feature
{
    public override string Name => "Heists"; public sealed record Mark(string Name, string What, Vector2 At, int Take, int Pins, string Guards, string News);
    public sealed record Hand(string Name, float Cut, float Skill, int Mate, string Note);
    public static readonly Mark[] Targets = [
        new("The Grubbs' Petty Cash", "A biscuit tin with eighteen hundred quid in it", new(-374, -499), 1800, 3, "LLB", "the Grubb family say they have been robbed, and would like it noted that this is illegal"),
        new("Slick's Show Home", "A flat pack safe in a flat pack flat", new(388, -383), 3600, 4, "LBTLH", "Slick Homes has lost a safe from its show home. Buyers are advised it was not included"),
        new("The Golf Club Bung", "Everything Slick ever paid under the table", new(616, -721), 7000, 5, "LBHTLBH", "seven thousand pounds nobody will admit to has gone missing from a golf club locker")];
    public static readonly Hand[] Locks = [new("Do it yourself", 0, 0, -1, "Small gaps, but it's free"), new("Cousin Dean", .08f, .4f, -1, "Watched a video about it"), new("Fingers Malone", .20f, 1, -1, "Best in the business"), new("Priya", .05f, 1.2f, 1, "She fitted the safe")];
    public static readonly Hand[] Muscle = [new("Nobody", 0, 0, -1, "Just you, then"), new("The Tibbs Twins", .14f, .5f, -1, "Half the guards have somewhere else to be"), new("Gaz", .05f, .5f, 0, "They all know Gaz")];
    public static readonly Hand[] Wheels = [new("You", 0, 0, -1, "How hard can it be?"), new("Nitro Nan", .12f, 1, -1, "Leaves a boosted car outside"), new("Jez", .04f, 1, 2, "Leaves a boosted car outside")];
    public int Lock, Heavy, Wheel; public bool Loud; public Mark? On_; Vector2 plan, spot, spotDir; bool here, atSafe; Vehicle? getaway;
    public int Done => (int)Load("Done"); public Vector2 Board => plan; public float Cut => Locks[Lock].Cut + Muscle[Heavy].Cut + Wheels[Wheel].Cut;
    // the safe
    public bool Cracking; public float Needle, Gap, Width; public int Pin, Slips; float spin, held; bool was;
    public override void Start() { for (int k = 0; k < 40; k++) if (Sim.Pavement(new Vector2(-230, 40) + M.Fwd(k * 2.4f) * k * 5) is { } l && !Sim.NearSchool(l.At, 90)) { plan = l.At; break; } }
    bool Got(Hand h) => h.Mate < 0 || Sim.Add_On<Mates>().Joined(h.Mate);
    public override void Update(float dt)
    {
        here = false; if (Browse(dt)) return; if (Cracking) { Crack(dt); return; } atSafe = On_ != null && Sim.Job == null && Sim.Doing == Name && Car == null && Close(spot, 2.2f); if (atSafe) { Offer("Open the safe"); return; }
        if (On_ != null && Sim.Doing == Name && Sim.Job == null) { if (!Close(spot, 90) || Sim.Hp <= 0 || Sim.Frozen) Off("You left it behind. The job's off"); return; }
        here = Free && Car == null && !plan.Equals(default) && Close(plan, 2); if (here) Offer("Plan a heist");
    }
    public override bool Use() { if (List != null || Cracking) return true; if (atSafe) { Begin_(); return true; } if (!here) return false; Plan(); return true; }
    int target; public void Plan()
    {
        target = Math.Min(Done, Targets.Length - 1); if (!Got(Locks[Lock])) Lock = 0; if (!Got(Muscle[Heavy])) Heavy = 0; if (!Got(Wheels[Wheel])) Wheel = 0;
        Show(new("The back room", () =>
        {
            var t = Targets[target]; int open = Math.Min(Done + 1, Targets.Length); static int Go(Hand[] l, int at, int d, Func<Hand, bool> ok) { do at = (at + d + l.Length) % l.Length; while (!ok(l[at])); return at; } string Part(Hand h) => h.Cut > 0 ? $"{h.Name}, {h.Cut:P0}" : h.Name;
            List!.Sub = $"{t.What}.  About £{t.Take * (1 - Cut):n0} for you"; return [new("Target", t.Name, true, null, d => target = (target + d + open) % open, open < Targets.Length ? "Pull this off and there are bigger ones" : t.What), new("Way in", Loud ? "Loud" : "Quiet", true, null, d => Loud = !Loud, Loud ? "Fight first, then open it in peace. The police will come" : "No guards if you don't slip. Three slips and it all goes off"),
                new("Locks", Part(Locks[Lock]), true, null, d => Lock = Go(Locks, Lock, d, Got), Locks[Lock].Note), new("Muscle", Part(Muscle[Heavy]), true, null, d => Heavy = Go(Muscle, Heavy, d, Got), Muscle[Heavy].Note), new("Driver", Part(Wheels[Wheel]), true, null, d => Wheel = Go(Wheels, Wheel, d, Got), Wheels[Wheel].Note), new("Let's do it", "", true, () => { Shut(); Set(target); })];
        }, null, "Not today"));
    }
    string Guards => Muscle[Heavy].Skill > 0 ? On_!.Guards[..((On_.Guards.Length + 1) / 2)] : On_!.Guards;
    public void Set(int i)
    {
        On_ = Targets[i]; var l = Sim.Pavement(On_.At); spot = l?.At ?? On_.At; spotDir = l?.Dir ?? Vector2.UnitY; var to = new List<Step> { new(Do.Go, $"Get to {On_.Name}", spot) }; if (Loud) to.Add(new(Do.Brawl, "Deal with the guards", default, 0, Guards.Length, Who: Guards)); Sim.SideJob(On_.Name, 0, Loud ? "Quick, before anybody comes" : "Nobody about. Nice and quiet", [.. to], () => { Sim.Doing = Name; Say("Find the safe and open it"); if (Wheels[Wheel].Skill > 0 && getaway == null) { var r = Sim.Road_(spot); Sim.Clear_(r.at); getaway = AddCar(CarKind.Sports, r.at - M.RightOf(r.dir) * 2, M.Yaw(r.dir), new(.1f, .1f, .13f)); getaway.Boost = 1; } }, () => Off(""));
    }
    void Off(string why) { On_ = null; Cracking = false; Sim.Seated = false; if (Sim.Doing == Name) Sim.Doing = null; if (why != "") Say(why); if (getaway != null && Car != getaway) Remove(getaway); getaway = null; }
    void Begin_() { Cracking = true; Pin = Slips = 0; Needle = 0; was = true; Sim.Seated = true; Next(); }
    void Next() { Width = .34f + .22f * Locks[Lock].Skill - Pin * .02f; float g = Gap; do Gap = Random(0, M.Tau); while (MathF.Abs(M.Wrap(Gap - g)) < 1); spin = (1.9f + Pin * .42f) * (Pin % 2 == 0 ? 1 : -1); }
    void Crack(float dt)
    {
        Sim.Seated = true; Needle = M.Wrap(Needle + spin * dt); held += dt; bool hit = Now.Use || Now.Jump || Now.Fire; if (Sim.Hp <= 0) { Off("Knocked out"); return; } if (hit && !was && held > .15f)
        { held = 0; if (MathF.Abs(M.Wrap(Needle - Gap)) < Width) { Sim.Audio.Ping(); if (++Pin >= On_!.Pins) { Open(); return; } Next(); } else { Slips++; Sim.Audio.Thud(.3f); Sim.Shake = MathF.Max(Sim.Shake, .05f); if (Slips >= 3 && !Loud) Open(); } } was = hit;
    }
    /// The door swings, one way or another. Slipping three times sets the alarm off and jams half of it inside.
    void Open()
    {
        var t = On_!; bool alarm = Loud || Slips >= 3, clean = Pin >= t.Pins; Cracking = false; Sim.Seated = false; Sim.Doing = null; int take = (int)(t.Take * (1 - Cut) * (clean ? Loud ? .9f : 1 : .55f)); Sim.Audio.Coin(); Say(clean ? $"Got it! £{take:n0}" : "The alarm! Grab what you can"); var hide = Sim.Road_(plan).at; var steps = new List<Step>(); if (!clean && !Loud) steps.Add(new(Do.Brawl, "Guards! Get past them", default, 0, Guards.Length, Who: Guards)); if (alarm) steps.Add(new(Do.Lose, "Lose the police")); steps.Add(new(Do.Go, "Get back to the back room", hide, alarm ? 0 : 9)); int at = Array.IndexOf(Targets, t);
        Sim.SideJob(t.Name, take, clean ? "Clean as a whistle. Pleasure doing business" : "Messy. But money's money", [.. steps], () => { if (at == Done) Save("Done", Done + 1); Sim.Tally("Heists", 1); Sim.Raises(new Headline(t.News)); getaway = null; On_ = null; }, () => Off(""));
    }
    public override void Draw()
    {
        if (On_ == null) { if (Free && Close(plan, 80)) { Hoop(On(plan, .1f), 1, new(.6f, .3f, .9f)); Label(On(plan, 2.3f), "The back room", 24); } return; } if (!Close(spot, 120)) return; var m = Matrix4x4.CreateRotationY(-M.Yaw(spotDir)) * Matrix4x4.CreateTranslation(On(spot - spotDir * .1f)); Shape("safe", Safe, m); if (Sim.Job == null && !Cracking) Hoop(On(spot, .1f), 1.1f, new(.6f, .3f, .9f));
        if (Cracking) { var e = On(spot + spotDir * 2.4f + M.RightOf(spotDir) * .9f, 1.5f); Film(e, On(spot + M.RightOf(spotDir) * .55f, .75f), .8f); }
    }
    static MeshBuilder Safe() { var m = new MeshBuilder(); uint g = M.Hex(0x3a4650), l = M.Hex(0x586874), b = M.Hex(0xd8b04a); m.Box(new(0, .55f, .1f), Vector2.UnitX, .45f, .5f, .4f, g, Mat.Solid, true); m.Box(new(0, .55f, -.32f), Vector2.UnitX, .39f, .44f, .03f, l, Mat.Solid, true); m.Cylinder(new(-.08f, .62f, -.35f), new(-.08f, .62f, -.40f), .13f, .12f, 24, b, Mat.Solid); m.Cylinder(new(-.08f, .62f, -.40f), new(-.08f, .62f, -.43f), .05f, .045f, 16, M.Hex(0x1a1c20), Mat.Solid); m.Box(new(.2f, .56f, -.38f), Vector2.UnitX, .025f, .12f, .03f, b, Mat.Solid, true); foreach (int k in new[] { -1, 1 }) m.Box(new(k * .34f, .03f, .1f), Vector2.UnitX, .07f, .03f, .35f, M.Hex(0x1a1c20), Mat.Solid, true); return m; }
    public override void Hud(Ui ui)
    {
        if (List != null) { DrawList(ui); return; } if (!Cracking || On_ is not { } t) { if (On_ != null && Sim.Job == null && Sim.Doing == Name) ui.BrushText("Open the safe", ScreenWidth / 2, 30, 34, M.Hex(0xffd34a), .5f); return; } float cx = ScreenWidth * .30f, cy = 450, R = 170; uint ink = M.Hex(0x15101a); ui.Enso(cx, cy, R + 34, 1, ink, true); ui.Enso(cx, cy, R + 28, 1, M.Hex(0xfaf4e4), true); ui.Enso(cx, cy, R, 1, M.Hex(0x3a4650), true);
        void Dot(float a, float r, float size, uint c) => ui.Rect(cx + MathF.Sin(a) * r - size / 2, cy - MathF.Cos(a) * r - size / 2, size, size, c, size / 2); for (int i = 0; i < 48; i++) { float a = i * M.Tau / 48; Dot(a, R + 14, i % 4 == 0 ? 9 : 5, ink); } for (float a = -Width; a <= Width; a += .035f) Dot(Gap + a, R - 24, 20, M.Hex(0x4cd66a)); for (float r = 30; r < R - 10; r += 7) Dot(Needle, r, 9, M.Hex(0xffd34a)); Dot(Needle, R - 24, 24, M.Hex(0xffffff)); ui.Enso(cx, cy, 30, 1, M.Hex(0xd8b04a), true);
        for (int i = 0; i < t.Pins; i++) { float x = cx + (i - (t.Pins - 1) / 2f) * 42; ui.Enso(x, cy + R + 74, 15, 1, ink, true); ui.Enso(x, cy + R + 74, 11, 1, i < Pin ? M.Hex(0x4cd66a) : M.Hex(0x6d6470), true); } if (!Loud) for (int i = 0; i < 3; i++) { ui.BrushText("X", cx + (i - 1) * 40, cy - R - 104, 44, i < Slips ? M.Hex(0xe5281c) : M.Hex(0x15101a, .35f), .5f); } ui.Text("Press Use when the needle is in the green", cx, cy + R + 104, 18, M.Hex(0xffffff), .5f);
    }
    public override IEnumerable<(Vector2, int, string)> Marks { get { yield return (plan, 0x9a4be0, "Heists"); if (On_ != null && Sim.Job == null) yield return (spot, 0xffd34a, "The safe"); } }
    protected override void Cleanup() { Off(""); if (List != null) { List = null; Sim.Seated = false; Sim.Doing = null; } base.Cleanup(); }
    public override void Demo(string how) { if (how == "plan") { Lock = 2; Heavy = 1; Wheel = 1; Sim.MoveTo(plan); Plan(); return; } Set(1); Sim.QuitJob(); On_ = Targets[1]; Sim.MoveTo(spot + spotDir * 1.6f); Sim.Doing = Name; Lock = 1; Begin_(); Pin = 2; Slips = 1; Needle = Gap + .5f; spin = 0; }
}
/// Steal to order. A list of three, a yard to take them to, and a man who notices every scratch.
public sealed class Chopshop : Feature
{
    public override string Name => "Car theft ring"; public sealed class Order { public CarKind Kind; public Vector2 At; public Vehicle? Car; public int Pay; public bool Taken; public Vector3 Paint; public string Street = ""; }
    static readonly (CarKind k, int pay, int rank)[] Wanted_ = [(CarKind.Hatch, 170, 0), (CarKind.Estate, 200, 0), (CarKind.Mini, 210, 0), (CarKind.Saloon, 260, 0), (CarKind.Van, 280, 0), (CarKind.Pickup, 360, 1), (CarKind.Buggy, 420, 1), (CarKind.IceCream, 440, 1), (CarKind.Muscle, 560, 2), (CarKind.Sports, 720, 2), (CarKind.HotRod, 950, 3)];
    static readonly string[] Blurbs = ["\"Not a mark on it! You'm an artist.\"", "\"That'll polish out. Probably.\"", "\"What have you done, driven it through a wall?\"", "\"That's not a car, that's a jigsaw.\""];
    public readonly List<Order> Orders = new(); Vector2 yard, dir; bool on, here, hand; string said = ""; float saidT; public int Sold => (int)Load("Sold"); public int Rank => Sold < 3 ? 0 : Sold < 8 ? 1 : Sold < 15 ? 2 : 3; public Vector2 Yard => yard; public bool Working => on;
    static readonly string[] Ranks = ["Tea Boy", "Light Fingers", "Trusted Pair of Hands", "Gone in a Minute and a Half"];
    public override void Start() { for (int k = 0; k < 60; k++) { var r = Sim.Road_(new Vector2(407, -860) + M.Fwd(k * 2.4f) * k * 6); if (Sim.NearSchool(r.at, 90) || Sim.Pavement(r.at) == null) continue; yard = r.at; dir = r.dir; break; } on = Load("On") > 0; }
    public void List_()
    {
        foreach (var o in Orders) if (o.Car != null && o.Car != Car) Remove(o.Car); Orders.Clear(); var pool = Wanted_.Where(w => w.rank <= Rank).OrderByDescending(w => w.rank + Random(0, 1.6f)).DistinctBy(w => w.k).Take(3); foreach (var (k, pay, _) in pool)
            for (int t = 0; t < 60; t++) { if (Sim.Handy(180, 750) is not { } p || Orders.Any(o => Vector2.Distance(o.At, p) < 120)) continue; var r = Sim.Road_(p); var at = r.at - M.RightOf(r.dir) * 1.9f; if (Sim.Map.SurfaceAt(at) != Surf.Road || !Clear(at, 1) || Sim.ParkedNear(at, 9).Any()) continue; var paint = Sim.Sprays[1 + (int)Random(0, Sim.Sprays.Length - 1.01f)]; var o = new Order { Kind = k, At = at, Pay = Sim.Wage(pay), Paint = paint, Street = Street(at) }; o.Car = AddCar(k, at, M.Yaw(r.dir), paint); Orders.Add(o); break; }
    }
    public override void Update(float dt)
    {
        if (saidT > 0) saidT -= dt; here = hand = false; if (Browse(dt)) return; if (!Sim.Playing) return; foreach (var o in Orders) if (!o.Taken && o.Car != null && Car == o.Car) { o.Taken = true; Say("That's one on the list. Get it to the yard in one piece"); if (Random(0, 1) < .6f) Sim.Offend(.7f); } else if (o.Car is { Wreck: true } w) { if (w != Car) Remove(w); o.Car = null; Say("Well, he won't want that one now"); }
        Orders.RemoveAll(o => o.Car == null); if (Sim.Job != null || Sim.Race != null || Sim.Frozen || Sim.Duty || Sim.Doing != null || Sim.Talking != null || !Close(yard, Driving ? 8 : 4)) return; if (Car is { } c) { if (Orders.Any(o => o.Car == c) && c.Speed < 3) { hand = true; Offer(Sim.Wanted ? "Lose the police first" : "Hand it over"); } return; } here = Free; if (here) Offer(on ? "See the list" : "Talk to Sparky");
    }
    public override bool Use()
    {
        if (List != null) return true; if (hand) { if (Sim.Wanted) { Say("Not with that lot behind you!"); return true; } HandIn(); return true; } if (!here) return false; if (!on) { on = true; Save("On", 1); Speak("\"Bring me what's on the list. Every scratch comes out of your end.\""); } if (Orders.Count == 0) List_(); Board(); return true;
    }
    void Speak(string s) { said = "Sparky: " + s; saidT = 6; Sim.Speak(s, 118, .8f, .3f, 77); }
    void Board() => Show(new("Sparky's list", () => { var l = Orders.Select(o => new Pick(Models.Spec(o.Kind).Name, $"£{o.Pay}   {o.Street}", true, () => { }, null, "They're on your map in orange", ((int)(MathF.Sqrt(o.Paint.X) * 255) << 16) | ((int)(MathF.Sqrt(o.Paint.Y) * 255) << 8) | (int)(MathF.Sqrt(M.Clamp(o.Paint.Z, 0, 1)) * 255))).ToList(); l.Add(new("Got anything else?", "New list", true, List_)); return l; }, null, "Leave it with me") { Sub = $"{Ranks[Rank]}.  {Sold} delivered" });
    public void HandIn()
    {
        var c = Car!; var o = Orders.First(q => q.Car == c); float f = M.Clamp(c.Hp / 100, .1f, 1); int pay = (int)(o.Pay * MathF.Pow(f, 1.4f)); if (f > .97f) pay = (int)(pay * 1.2f); int r = Rank; c.Vel = default; if (!Sim.Exit()) return; Remove(c); Orders.Remove(o); Save("Sold", Sold + 1); Sim.Tally("Stolen to order", 1); Prize(pay, f > .97f ? "Mint" : $"{f:P0} of a car"); Speak(Blurbs[f > .97f ? 0 : f > .75f ? 1 : f > .4f ? 2 : 3]); if (Rank > r) Say($"Sparky's calling you {Ranks[Rank]} now"); if (Orders.Count == 0) List_();
    }
    public override void Draw() { if (!Sim.Playing || !Close(yard, 130)) return; Hoop(On(yard, .12f), 3, new(1, .5f, .1f)); Label(On(yard, 3), "Sparky's yard", 26); foreach (var o in Orders) if (o.Car is { } c && Close(c.Pos, 60) && c != Car) Label(new(c.Pos.X, c.Y + 2.3f, c.Pos.Y), "On the list", 20); }
    public override void Hud(Ui ui) { DrawList(ui); foreach (var o in Orders) if (Car == o.Car) { ui.BrushText($"Worth £{(int)(o.Pay * MathF.Pow(M.Clamp(o.Car!.Hp / 100, .1f, 1), 1.4f) * (o.Car.Hp > 97 ? 1.2f : 1)):n0}", ScreenWidth / 2, 34, 34, M.Hex(0xffa52a), .5f); } if (saidT > 0) { float W = ScreenWidth, w = ui.Width(said, 19) + 44; ui.Rect(W / 2 - w / 2, 640, w, 38, M.Hex(0x15101a, .82f), 8); ui.Text(said, W / 2, 648, 19, M.Hex(0xfaf4e4), .5f); } }
    public override IEnumerable<(Vector2, int, string)> Marks { get { yield return (yard, 0xff8a1c, "Sparky's yard"); foreach (var o in Orders) if (o.Car is { } c && c != Car) yield return (c.Pos, 0xffa52a, Models.Spec(o.Kind).Name); } }
    protected override void Cleanup() { Orders.Clear(); if (List != null) { List = null; Sim.Seated = false; Sim.Doing = null; } base.Cleanup(); }
    public override void Demo(string how) { on = true; Save("Sold", 9); List_(); Sim.MoveTo(yard + dir * 2); Board(); }
}

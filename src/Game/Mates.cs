using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Locals who will come along if you do them a favour: they walk with you, ride with you and get stuck in when there is trouble.
public sealed class Mates : Feature
{
    public override string Name => "Mates";
    public sealed record Tale(string Title, string[] Lines, Func<Vector2, Step[]> Steps, int Prize, string After);
    public sealed record Kind(string Name, string Trade, string Good, Vector2 Near, float Harm, float Pitch, Vector3 Skin, Vector3 Top, Vector3 Legs, Vector3 Hair, int Style, float Scale, Tale[] Tales);
    public static readonly Kind[] All = [
        new("Gaz", "Doorman", "Hits hard", new(-20, 190), 15, 92, new(.80f, .58f, .46f), new(.10f, .10f, .13f), new(.14f, .15f, .2f), new(.08f, .06f, .05f), 3, 1.16f, [
            new("Three Against One", ["I've been barred from me own gym. Something about \"breaking the floor\".", "There's lads outside saying I can't come back. Give us a hand?"], at => [new(Do.Go, "Get to Gaz's gym", new(276, 60)), new(Do.Brawl, "Back Gaz up", default, 0, 3, Who: "LLB")], 120, "That's what I call a warm-up. If you need me, whistle."),
            new("Heavy Weather", ["Me weights rolled out the van on the hill.", "All of them. In every direction. It's only a matter of time."], at => [new(Do.Collect, "Round up Gaz's weights", new(126, 146), 9, 8), new(Do.Go, "Take them back to Gaz", at, 9)], 220, "Not a scratch on them. The road's a write-off.")]),
        new("Priya", "Locksmith", "Opens anything", new(330, 90), 8, 196, new(.62f, .42f, .30f), new(.62f, .14f, .30f), new(.16f, .18f, .26f), new(.07f, .05f, .06f), 4, 1, [
            new("Locked Out", ["My old boss changed the locks and kept my tools.", "He's in that van, off to sell them. See where he goes."], at => [new(Do.Tail, "Follow the van with Priya's tools", new(616, -721), 15, 0, CarKind.Van)], 130, "Right. He's going to find out who fitted his locks."),
            new("Spare Keys", ["He's scattered my key blanks all round town to spite me.", "Four hundred quid of brass, that is."], at => [new(Do.Collect, "Find Priya's keys", new(-374, -499), 9, 9), new(Do.Go, "Take them to Priya", at, 9)], 240, "Every one. I could get into anywhere now. I won't. Much.")]),
        new("Jez", "Delivery driver", "Quick getaways", new(-300, -130), 9, 138, new(.93f, .76f, .66f), new(.98f, .55f, .10f), new(.22f, .30f, .48f), new(.66f, .24f, .08f), 0, .98f, [
            new("Late Again", ["I'm on me last warning, and there's another driver after me round.", "Beat him to the depot and I'll owe you one."], at => [new(Do.Beat, "Beat the other driver to the depot", new(388, -383), 0, 0, CarKind.Van, "Other driver")], 140, "Employee of the month! There's only two of us, mind."),
            new("Showreel", ["I'm sending a video off to be a stunt driver.", "I'll film. You drive. Make it look like me."], at => [new(Do.Drift, "Drift while Jez films it", default, 0, 1200)], 260, "They said \"we'll be in touch\". That's basically a yes.")]),
        new("Norm", "Retired, aged 74", "Knows everybody", new(420, 330), 10, 84, new(.90f, .70f, .60f), new(.36f, .42f, .30f), new(.34f, .30f, .26f), new(.84f, .84f, .86f), 5, .96f, [
            new("Pigeon Post", ["I've left the loft open. Forty year I've been racing pigeons.", "They're stood about in the road like they own it."], at => [new(Do.Collect, "Bring Norm's pigeons home", new(600, 196), 8, 7), new(Do.Go, "Take them back to Norm", at, 9)], 110, "Seven! I only had six. Welcome, whoever you are."),
            new("One Last Pint", ["I had me first pint up Lyde Green in 1966.", "I'd like to see it again before they turn it into flats."], at => [new(Do.Go, "Drive Norm to Lyde Green", new(-540, -831)), new(Do.Go, "Take Norm home, gently", at)], 250, "It was shut. Best day out I've had in years.")])];
    readonly Vector2[] home = new Vector2[4]; readonly Extra_?[] stood = new Extra_?[4]; public int With = -1; float life = 60, cool, stuck, chat; Vector2 vel; string line = ""; float lineT; int near = -1, talk = -1;
    public int Told(int i) => (int)Load(All[i].Name); public bool Joined(int i) => Told(i) > 0; public Vector2 Home(int i) => home[i]; public int Count => Enumerable.Range(0, 4).Count(Joined); public Extra_? Body => With < 0 ? null : stood[With];
    public override void Start()
    {
        for (int i = 0; i < 4; i++) { for (int k = 0; k < 40; k++) { var p = All[i].Near + M.Fwd(k * 2.4f) * k * 6; if (Sim.Pavement(p) is { } l && !Sim.NearSchool(l.At, 90) && Sim.Locals.All(o => Vector2.Distance(o.At, l.At) > 12) && home.All(h => Vector2.Distance(h, l.At) > 12)) { home[i] = l.At; Stand(i, l.At, l.Dir); break; } } }
        With = (int)Load("With", -1); if (With >= 0 && !Joined(With)) With = -1;
    }
    void Stand(int i, Vector2 at, Vector2 dir) { var k = All[i]; var p = Sim.People.Extra(at, dir); (p.Skin, p.Top, p.Legs, p.Hair, p.Style, p.Scale, p.Seed) = (k.Skin, k.Top, k.Legs, k.Hair, k.Style, k.Scale, 30.3f + i); stood[i] = new(p); Sim.Folk_.Add(stood[i]!); }
    void Speak(int i, string t) { line = $"{All[i].Name}: {t}"; lineT = 2.5f + t.Length * .05f; Sim.Speak(t, All[i].Pitch, .85f, .3f, i + 40); }
    static readonly string[] Fight = ["Have some of that!", "Mind your backs!", "Is that all you've got?"], Ride = ["Nice and steady. Oh. Never mind.", "Are we nearly there?", "That was red. That was definitely red.", "My mom drives faster than this.", "Can we stop for chips?"], Down = ["I'm all right! I'm all right.", "Just having a sit down!"];
    public override void Update(float dt)
    {
        if (lineT > 0 && (lineT -= dt) <= 0) line = ""; Sim.Passenger = null; if (!Sim.Playing) return; if (Browse(dt)) { return; } near = -1;
        for (int i = 0; i < 4; i++) if (stood[i] is { } e) { if (i == With) continue; var p = e.P; if (People.Tumble(p, Sim.Map, dt)) continue; if (Vector2.Distance(p.Pos, home[i]) > .5f) p.Pos = home[i]; if (Close(p.Pos, 9)) p.Dir = M.Norm(Vector2.Lerp(p.Dir, M.Norm(Player - p.Pos), M.Damp(4, dt))); p.Phase += dt * 2; if (Car == null && Close(p.Pos, 2.1f)) near = i; }
        if (With >= 0) Tag(dt); if (With >= 0 && Car == null && Body is { } b && Close(b.P.Pos, 2.2f) && Vector2.Dot(M.Norm(b.P.Pos - Player), M.Fwd(Sim.LookYaw)) > .75f && b.P.Down <= 0 && Sim.Vel.LengthSquared() < .2f && !Sim.AtDoor && !Sim.Inside && Sim.Heavies.All(h => !h.Cross || h.Out)) near = With;
        if (near >= 0 && Free) Offer(near == With ? $"Talk to {All[near].Name}" : Joined(near) ? $"Talk to {All[near].Name}" : $"{All[near].Name}, {All[near].Trade.ToLowerInvariant()}"); if (Free && Car == null && !Sim.Inside && Count > 0 && (Pressed("G") || Now.Horn && chat <= 0)) { chat = 1; Whistle(); } chat -= dt;
    }
    public override bool Use() { if (List != null) return true; if (near < 0 || !Free) return false; Talk(near); return true; }
    public void Whistle() => Show(new("Who's coming?", () => [.. Enumerable.Range(0, 4).Where(Joined).Select(i => new Pick(All[i].Name, i == With ? "With you" : All[i].Trade, true, () => { Shut(); if (i == With) SendHome(); else Join(i); }, null, All[i].Good))], null, "Never mind"));
    public void Talk(int i)
    {
        talk = i; var k = All[i]; Speak(i, Told(i) < 2 ? k.Tales[Told(i)].Lines[0] : "What are we doing, then?"); Show(new(k.Name, () =>
        {
            var l = new List<Pick>(); if (Joined(i)) l.Add(With == i ? new("Go home", "", true, () => { Shut(); SendHome(); }) : new("Come with me", k.Good, true, () => { Shut(); Join(i); })); if (Told(i) < 2) l.Add(new(k.Tales[Told(i)].Title, $"£{k.Tales[Told(i)].Prize}", true, () => { Shut(); Favour(i); }, null, k.Tales[Told(i)].Lines[^1])); return l;
        }, null, "See you later") { Sub = $"{k.Trade}. {k.Good}" });
    }
    public void Favour(int i) { int n = Told(i); if (n > 1) return; var t = All[i].Tales[n]; Speak(i, t.Lines[^1]); Sim.SideJob(t.Title, t.Prize, t.After, [.. t.Steps(home[i]).Select(q => q.What == Do.Go && q.To != home[i] ? q with { To = Sim.Road_(q.To).at } : q)], () => { Save(All[i].Name, n + 1); if (n == 0) Join(i); Sim.Tally("Mates", n == 0 ? 1 : 0); Say(n == 0 ? $"{All[i].Name} will come if you whistle. Press G" : $"{All[i].Name} would do anything for you now"); }); }
    public void Join(int i) { if (With >= 0) SendHome(); With = i; Save("With", i); life = 60; if (stood[i] is { } e) { if (!Close(e.P.Pos, 30)) Beside(e); Speak(i, "Right then. Lead on."); } }
    public void SendHome() { if (With < 0) return; var e = stood[With]!; Speak(With, "See you, then. Ta-ra a bit."); e.P.Pos = home[With]; e.P.Down = 0; e.P.Tilt = e.P.Lift = 0; (e.Walk, e.Guard, e.Punch, e.High, e.Run) = (0, false, 0, null, false); if (!Sim.Folk_.Contains(e)) Sim.Folk_.Add(e); With = -1; Save("With", -1); }
    void Beside(Extra_ e) { for (int k = 0; k < 16; k++) { var q = Player - M.Fwd(Sim.LookYaw + (k % 2 == 0 ? 1 : -1) * k * .2f) * (2.2f + k * .12f); if (Clear(q, .35f) && !Sim.Map.Blocked(Player, q)) { e.P.Pos = q; vel = default; return; } } e.P.Pos = Player; }
    void Tag(float dt)
    {
        var e = stood[With]!; var p = e.P; var k = All[With]; if (Car is { } c)
        { // sat beside you, or hanging on behind
            Sim.Folk_.Remove(e); p.Pos = c.Pos; p.Down = 0; p.Tilt = p.Lift = 0; Sim.Passenger = p; if (c.Speed > 9 && Random(0, 1) < dt / 38 && lineT <= 0) Speak(With, Ride[(int)Random(0, Ride.Length - .01f)]); return;
        }
        if (!Sim.Folk_.Contains(e)) { Sim.Folk_.Add(e); Beside(e); } e.Punch = MathF.Max(0, e.Punch - dt * 3); if (People.Tumble(p, Sim.Map, dt)) { e.Walk = 0; vel = default; if (p.Down <= 0) life = 60; return; } life = MathF.Min(60, life + dt * 2); cool -= dt;
        var foe = Sim.Inside ? null : Sim.Heavies.Where(h => h.Cross && !h.Out && h.P.Down <= 0 && Vector2.Distance(h.P.Pos, p.Pos) < 16).MinBy(h => Vector2.Distance(h.P.Pos, p.Pos) + h.Life * .12f); var goal = foe?.P.Pos ?? Player - M.Fwd(Sim.Yaw) * .5f + M.Right(Sim.Yaw) * 1.7f; if (Sim.Inside && foe == null) goal = p.Pos; var to = goal - p.Pos; float d = to.Length(), want = foe != null ? d > 1.15f ? 4.6f : 0 : d > .7f ? M.Clamp(d * 1.5f, 1, 7) : 0;
        if (foe != null && d < 1.6f) { life -= dt * (foe.Kind == Sort_.Hard ? 8 : 4); if (cool <= 0) { cool = 1.25f; e.Punch = 1; Sim.Wallop(foe, k.Harm * (Told(With) > 1 ? 1.35f : 1), M.Norm(to), false); if (Random(0, 1) < .25f) Speak(With, Fight[(int)Random(0, 2.99f)]); } if (life <= 0) { People.Knock(p, new(-to.X * 2, 3, -to.Y * 2), 6); Speak(With, Down[(int)Random(0, 1.99f)]); return; } }
        vel += (M.Norm(to) * want - vel) * M.Damp(9, dt); var was = p.Pos; p.Pos += vel * dt; p.Pos += Sim.Map.Push(p.Pos, .3f); foreach (var v in Sim.ParkedNear(p.Pos, 8)) for (int i = 0; i < v.Circles; i++) { var q = p.Pos - v.Circle(i); float l = q.Length(), r = v.Rad + .3f; if (l < r && l > .01f) p.Pos += q / l * (r - l) + M.RightOf(q / l) * 2 * dt; }
        stuck = want > 1 && Vector2.Distance(p.Pos, was) < want * dt * .3f ? stuck + dt : MathF.Max(0, stuck - dt); if (!Sim.Inside && (d > 34 || stuck > 1.6f)) { stuck = 0; Beside(e); } float sp = vel.Length(); if (want > 0 || foe != null) p.Dir = M.Norm(Vector2.Lerp(p.Dir, M.Norm(to), M.Damp(9, dt))); p.Phase += sp * dt * (sp > 3 ? 2.5f : 5) + (sp < .1f ? dt * 2 : 0); e.Walk = MathF.Min(sp / 1.6f, 1.5f); e.Run = sp > 3; e.Guard = foe != null; p.Speed = sp;
    }
    public override void Draw() { if (!Sim.Playing) return; for (int i = 0; i < 4; i++) if (i != With && stood[i] is { } e && Close(e.P.Pos, 45)) { Label(On(e.P.Pos, 2.25f * e.P.Scale), All[i].Name, 22); if (!Joined(i) && Free) Hoop(On(home[i], .08f), .8f + .06f * MathF.Sin(Clock * 3), new(.25f, .8f, .35f)); } }
    public override void Hud(Ui ui) { if (List != null) { DrawList(ui); } if (line != "" && !Sim.Filming) { float W = ScreenWidth, w = MathF.Min(ui.Width(line, 19) + 44, W - 60); ui.Rect(W / 2 - w / 2, 640, w, 38, M.Hex(0x15101a, .82f), 8); ui.Text(line, W / 2, 648, MathF.Min(19, 19 * (W - 104) / MathF.Max(1, ui.Width(line, 19))), M.Hex(0xfaf4e4), .5f); } }
    public override IEnumerable<(Vector2, int, string)> Marks { get { for (int i = 0; i < 4; i++) if (i != With) yield return (home[i], 0x3fc060, All[i].Name); } }
    protected override void Cleanup() { foreach (var e in stood) if (e != null) Sim.Folk_.Remove(e); Sim.Passenger = null; if (List != null) { List = null; Sim.Seated = false; Sim.Doing = null; } base.Cleanup(); }
    public override void Demo(string how) { var q = how.Split('-'); int i = int.Parse(q[0]); Save(All[i].Name, 1); Join(i); if (q.Length > 1 && q[1] == "talk") Talk(i); if (q.Length > 1 && q[1] == "home") { With = -1; Sim.MoveTo(home[i] + stood[i]!.P.Dir * 3); Sim.LookYaw = Sim.Yaw = M.Yaw(-stood[i]!.P.Dir); } }
}
public sealed partial class Sim { /// Whoever is in the other seat.
    public People.Ped? Passenger; }

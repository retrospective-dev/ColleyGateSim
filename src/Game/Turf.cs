using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// One of the Grubb family's lot. They stand about outside their places until somebody starts on them.
public sealed class Heavy
{
    public People.Ped P = null!; public Vector2 Vel; public Place? At; public float Cool = 1, Walk, Swing, Left = 1e9f, Life = 38, Lost, Jam, Round, Stun, Wind, Open; public bool Cross, Job, Out, Floored, Struck; public Sort_ Kind; public Vector2 Was;
}
/// A place has changed hands. Owner is "you", "grubbs" or "nobody".
public readonly record struct TurfChanged(Place Place, string Owner);

/// The other business in town: a made-up family who own what you want, and take it badly.
public sealed partial class Sim
{
    static readonly string[] theirs = ["A Cut Above Nowt", "Insert Coin", "Tyre and Error", "The Legless Arms", "Rug Life", "The Old Nail Works", "Overend Depot"];
    public const string Lair = "Overend Depot"; public static readonly Vector3 Purple = new(.36f, .13f, .50f);
    public readonly List<Heavy> Heavies = new(); public float Anger, Grudge_ = 200; public int Nev, Evidence; float nevIn = 25; int lastSpite = -1;
    /// Hours since each place's lads were laid out, while nobody has come to replace them.
    readonly Dictionary<Place, float> quiet = new();
    public Place Den => Places.First(p => p.Name == Lair); public bool Grubbs => Nev < 2 && Places.Any(p => p.Crew); public int TheirShops => Places.Count(p => p.Crew && p.Name != Lair);
    /// The last job: only the depot left, or enough on them for a senior officer to go in.
    public bool Showdown => Nev < 2 && Den.Crew && (Duty ? Rank >= 4 && Evidence >= 5 : TheirShops == 0);
    void SettleIn() { foreach (var p in Places) if (theirs.Contains(p.Name) && !p.Mine) { p.Crew = true; p.Grip = 1; } }
    /// What the Grubbs want for a place. Less, once they are losing their hold on it.
    public static int Asking(Place p) => (int)(p.Price * (.6f + 1.4f * p.Grip) / 10) * 10;
    void Loosen(Place p, float by)
    {
        if (!p.Crew || p.Mine || p.Name == Lair) return; p.Grip = MathF.Max(0, p.Grip - by); Anger = MathF.Min(1, Anger + by * .35f); Dirty = true; if (p.Grip <= 0) Oust(p, "The Grubbs have packed up and gone");
    }
    /// They are out, and it is anybody's.
    void Oust(Place p, string how)
    {
        if (!p.Crew) return; p.Crew = false; p.Grip = 0; p.Hold = 1; p.Cut = !p.Mine; quiet.Remove(p); foreach (var h in Heavies) if (h.At == p) { h.Out = true; h.Left = MathF.Min(h.Left, 8); } Say(p.Mine ? $"{p.Name} is yours again" : $"{p.Name}: {how}"); Modules?.Raise(new TurfChanged(p, p.Mine ? "you" : "nobody")); Dirty = true;
    }

    // ---- the lads
    bool Room(Vector2 q) => Map.Push(q, .4f) == Vector2.Zero && Map.SurfaceAt(q) != Surf.Road && World.ShellAt(q) == null;
    Vector2? Standing(Vector2 near, float least, float most, int seed) { for (int i = 0; i < 40; i++) { float a = (seed * 1.9f + i * 2.4f) % M.Tau, l = least + (most - least) * ((i * 7 % 40) / 40f); var q = near + new Vector2(MathF.Cos(a), MathF.Sin(a)) * l; if (Room(q) && !Map.Blocked(near, q) && !Heavies.Any(h => Vector2.Distance(h.P.Pos, q) < .9f)) return q; } return null; }
    Heavy? Bring(Vector2 near, Place? at, int n, bool job, float least = 1.4f, float most = 5, Sort_ kind = Sort_.Lad, Vector3 suit = default)
    {
        if (Standing(near, least, most, n) is not { } q) return null; var p = People.Extra(q, M.Norm(near - q)); if (suit == default) suit = Purple; p.Top = suit * (.85f + .1f * (n % 4)); p.Legs = suit * .55f; p.Style = n % 3; p.Grubb = true; p.Officer = false; p.Scale = kind == Sort_.Hard ? 1.34f : 1.06f + .03f * (n % 3); p.Pause = 0; var h = new Heavy { P = p, At = at, Job = job, Cross = job, Kind = kind, Life = Of(kind).life, Cool = .6f + n % 4 * .3f }; Heavies.Add(h); return h;
    }
    int turnUp;
    void Lads(float dt)
    {
        if (!Playing) { Heavies.Clear(); return; } var me = Focus;
        foreach (var p in Places) if (p.Crew && !quiet.ContainsKey(p) && Vector2.DistanceSquared(p.At, me) < 100 * 100 && !Heavies.Any(h => h.At == p && !h.Job)) { int n = p.Name == Lair ? 4 : 2; for (int i = 0; i < n; i++) Bring(p.At + p.Out * .4f, p, i + (int)(p.At.X * 3) % 5 + 5, false, kind: Letter(p.Name == Lair ? "LBTH"[i] : "LB"[i])); if (!Heavies.Any(h => h.At == p)) quiet[p] = 4; }
        foreach (var p in quiet.Keys.ToArray()) { quiet[p] -= dt * TimeScale / 3600; if (quiet[p] <= 0 && Vector2.DistanceSquared(p.At, me) > 60 * 60) quiet.Remove(p); }
        Heavies.RemoveAll(h => (h.Left -= dt) <= 0 && Vector2.DistanceSquared(h.P.Pos, me) > 15 * 15 || h.Left < -12 || !h.Job && Vector2.DistanceSquared(h.P.Pos, me) > 140 * 140);
        Fly(dt); var up = Heavies.Where(h => h.Cross && !h.Out && h.P.Down <= 0 && h.Kind != Sort_.Thrower).OrderBy(h => h.Wind > 0 ? 0 : Vector2.DistanceSquared(h.P.Pos, me)).ToList();
        foreach (var h in Heavies)
        {
            var p = h.P; h.Swing = MathF.Max(0, h.Swing - dt * 3); if (p.Down > 0 && !h.Floored) { h.Floored = true; h.Wind = h.Stun = 0; if (!h.Struck) { h.Life -= 45; foreach (var o in Heavies) if (o.At == h.At && !o.Out) o.Cross = true; if (h.Life <= 0) Dropped(h); } h.Struck = false; }
            if (People.Tumble(p, Map, dt)) { h.Vel = default; h.Walk = 0; continue; } h.Floored = false; p.Fear = 0; var to = me - p.Pos; float d = to.Length(), want = 0; var dir = M.Norm(to); h.Cool -= dt;
            if (h.Job && !h.Out && !Inside && d < 60 && (d > 16 || Map.Blocked(p.Pos, me))) { if ((h.Lost += dt) > 7 && Standing(me, 7, 15, turnUp++) is { } nearer) { p.Pos = nearer; h.Lost = 0; h.Wind = 0; } } else h.Lost = 0; // stuck behind a wall somewhere: they find another way round
            if (h.Out) { dir = -dir; want = 5.6f; } else if (h.Cross) { (dir, want) = Scrap(h, Math.Max(0, up.IndexOf(h)), dt); if (h.Round != 0) { dir = M.Norm(dir * .25f + M.RightOf(dir) * MathF.Sign(h.Round)); want = MathF.Max(want, 3.5f); h.Round = MathF.Abs(h.Round) <= dt ? 0 : h.Round - MathF.Sign(h.Round) * dt; } else if (want > 2 && Vector2.Distance(p.Pos, h.Was) < want * dt * .3f) { if ((h.Jam += dt) > .35f) { h.Jam = 0; h.Round = (rnd.Next(2) * 2 - 1) * (.7f + Rand()); } } else h.Jam = MathF.Max(0, h.Jam - dt); h.Was = p.Pos; }
            foreach (var o in Heavies) if (o != h && o.P.Down <= 0) { var q = p.Pos - o.P.Pos; float l = q.Length(); if (l < .8f && l > .01f) p.Pos += q / l * (.8f - l) * .5f; }
            h.Vel += (dir * want - h.Vel) * M.Damp(8, dt); if (want > 0 || h.Vel.LengthSquared() > .01f) { p.Pos += h.Vel * dt; p.Pos += Map.Push(p.Pos, .32f, .9f); } foreach (var v in ParkedNear(p.Pos, 8).Concat(Car != null ? [Car] : [])) for (int i = 0; i < v.Circles; i++) { var q = p.Pos - v.Circle(i); float l = q.Length(), r = v.Rad + .3f; if (l < r && l > .01f) p.Pos += q / l * (r - l) + M.RightOf(q / l) * 1.4f * dt; }
            float sp = h.Vel.Length(); var face = h.Out ? M.Norm(h.Vel) : h.Cross || d < 9 ? M.Norm(to) : p.Dir; if (face != default) p.Dir = M.Norm(Vector2.Lerp(p.Dir, face, M.Damp(8, dt))); p.Phase += sp * dt * (sp > 3 ? 2.5f : 5) + (sp < .1f ? dt * 2 : 0); h.Walk = MathF.Min(sp / 1.6f, 1.5f); p.Speed = sp;
        }
    }
    /// How much the neighbours mind somebody being thumped. Nobody rings up about a Grubb.
    static float Minded(People.Ped p, float officer, float other) => p.Officer ? officer : p.Grubb ? .015f : other;

    // ---- a scrap, as a step in a job
    void SquareUp(Active a)
    {
        var s = a.Now; var at = s.To == default ? Focus : s.To; a.Goal = at; a.Got = a.Sent = 0; a.Foes = []; foreach (var h in Heavies.Where(h => !h.Out && Vector2.Distance(h.P.Pos, at) < 25)) { h.Job = h.Cross = true; a.Foes.Add(h); a.Sent++; } Reserves(a);
    }
    /// No more than a handful at once: the rest turn up as the first lot go down.
    void Reserves(Active a)
    {
        var s = a.Now; int max = 4 + Tough; string mix = s.Who.Length > 0 && s.Who.All(c => "LBHT".Contains(c)) ? s.Who : "LLBTLBH"; while (a.Sent < s.N && a.Foes.Count(h => !h.Out) < max) { int i = a.Sent; bool first = a.Got == 0; var h = Bring(a.Goal, null, i, true, first ? 3 : 9, first ? 11 : 20, Letter(mix[i % mix.Length]), a.Paint) ?? Bring(a.Goal, null, i + 9, true, 2, 26, Letter(mix[i % mix.Length]), a.Paint); if (h == null) break; if (a.Foes.Count == 0) h.Cool = 1; a.Foes.Add(h); a.Sent++; }
    }
    void Brawl(Active a, float dt)
    {
        a.Got = a.Foes.Count(h => h.Out); Reserves(a); if (a.Foes.All(h => h.Out)) { Next(); return; } var left = a.Foes.Where(h => !h.Out).MinBy(h => Vector2.DistanceSquared(h.P.Pos, Focus))!; float gap = Vector2.Distance(left.P.Pos, Focus); a.Far = gap > 75 || Inside ? a.Far + dt : 0; if (a.Far > 8) Fail(Inside ? "You hid indoors" : "You walked away from it");
    }
    /// A scrap for its own sake, wherever the player is.
    public void Scrap_(int n, string mix) => Side("Scrap", 0, "", [new(Do.Brawl, "Win", default, 0, n, Who: mix)]);
    void Stand(Active a) { foreach (var h in a.Foes) if (!h.Out) { h.Out = true; h.Left = 6; } a.Foes = []; }

    // ---- what you can do to them
    static int Lot(Place p) => p.Price switch { < 3000 => 4, < 7000 => 6, _ => 8 };
    void TheirChoices(Place p, Action<string, int, bool, Action, string?, string> add)
    {
        if (Duty)
        {
            if (p.Name == Lair) add("Nick Big Nev", 0, Showdown, Finale, Showdown ? "It's time" : $"{Evidence} of 5 evidence", Rank < 4 ? "You need to be a Chief Inspector for this one" : "Answer calls about the Grubbs to build the case"); else add("Kick the door in", 0, Evidence >= 3, () => { Visiting = null; Warrant(p); }, Evidence >= 3 ? "Warrant ready" : $"{Evidence} of 3 evidence", "Answer calls about the Grubbs to get enough for a warrant"); return;
        }
        if (p.Mine) { add("Throw them out", 0, true, () => { Visiting = null; TurfOut(p); }, $"{Lot(p)} of them", "They've moved in while you weren't looking. It's still yours, if you can shift them"); return; }
        if (p.Name == Lair) { add("Finish it", 0, Showdown, Finale, Showdown ? "Big Nev's in" : $"{TheirShops} places first", "Take everything else off the Grubbs, then come back for Big Nev"); return; }
        add("Buy them out", Asking(p), true, () => Buy(p), null, "The weaker their grip, the less they'll take for it"); add("Wreck their van", 0, true, () => { Visiting = null; HitVan(p); }, "Loosens their grip", "No van, no stock. No stock, no shop"); add("Start on the lads", 0, true, () => { Visiting = null; foreach (var h in Heavies) if (h.At == p) h.Cross = true; if (!Heavies.Any(h => h.At == p && !h.Out)) Say("Nobody's here. They'll be back"); }, "", "Lay them out and the grip slips a bit each time"); add("Turf them out", 0, p.Grip <= .4f, () => { Visiting = null; TurfOut(p); }, p.Grip <= .4f ? $"{Lot(p)} of them" : "Grip too strong", "Get their grip under 40% first. Win, and you can have the place cheap");
    }
    public void HitVan(Place p) => Side("Van Loan", 60 + p.Price / 60, "That's their stock all over the road.", [new(Do.Wreck, "Wreck the Grubbs' van", HighSt, 0, 1, CarKind.Van)], () => Loosen(p, .35f), null, Purple);
    public void TurfOut(Place p) => Side(p.Mine ? "House Clearance" : "Notice to Quit", 0, p.Mine ? "And stay out!" : "They left in a hurry. It's going cheap.", [new(Do.Brawl, $"See off the Grubbs at {p.Name}", p.At + p.Out * .4f, 0, Lot(p))], () => Oust(p, "The Grubbs have been turfed out"), () => { if (!p.Mine) p.Grip = MathF.Min(1, p.Grip + .1f); });
    void Warrant(Place p) => Side("Knock Knock", Wage(160), "Fourteen stolen tellies and a goat.", [new(Do.Brawl, $"Clear out {p.Name}", p.At + p.Out * .4f, 0, Lot(p)), new(Do.Nab, "Catch the one with the cash tin")], () => { Evidence = Math.Max(0, Evidence - 3); Oust(p, "Closed down by the police"); Earn(4); });
    public void Finale()
    {
        Visiting = null; var d = Den; bool law = Duty; Side("Big Nev", law ? 2500 : 5000, law ? "Neville Grubb, you're nicked." : "Tell them all: it's your town now.", [new(Do.Brawl, "Get through the Grubbs", d.At + d.Out * .4f, 0, 14, Who: "LBHTBLHBTLHBLT"), new(Do.Wreck, "Stop Big Nev's getaway bus", HighSt, 0, 1, CarKind.Bus), new(Do.Nab, "Get Big Nev", Who: "Nev")], () => { Nev = 2; Anger = 0; Ringing = null; foreach (var p in Places.Where(p => p.Crew).ToArray()) Oust(p, "Up for grabs"); if (law) Earn(12); else { d.Mine = true; d.Cut = false; Modules.Raise(new TurfChanged(d, "you")); } Ended = 14; Audio.Beep(1320); }, null, Purple);
    }
    /// Seconds left of the closing card.
    public float Ended;

    // ---- what they do to you
    void Spite(float dt)
    {
        if (Ended > 0) Ended -= dt; if (!Grubbs || Duty || Job != null || Race != null || Wanted || Frozen || Talking != null || Ringing != null || Visiting != null) return; var mine = Places.Where(p => p.Mine && !p.Crew && p.Sort == Sort.Shop).ToList(); if (mine.Count == 0) return;
        if (Nev == 0) { if ((nevIn -= dt) > 0) return; Nev = 1; Dirty = true; Ring_("Big Nev", $"{mine[0].Name}, is it? Lovely windows. Be a shame, wouldn't it?", 14, () => Say("He's hung up. Look for the purple boards on the map"), () => { }); return; }
        Anger = MathF.Max(.1f, Anger - dt * .0004f); if ((Grudge_ -= dt * (.7f + Anger)) > 0) return; Grudge_ = 230 + Rand(170); int k = Rand(5); if (k == lastSpite) k = (k + 1) % 5; lastSpite = k; Attack(k, mine[Rand(mine.Count)]);
    }
    /// Whether whoever is on the door sees them off.
    bool SeenOff(Place p) { if (p.Guard is not { } g || Rand() > .20f + .13f * g.Skill) return false; Say($"{g.Name} saw the Grubbs off at {p.Name}"); return true; }
    void Weaken(Place p, float by)
    {
        p.Hold = MathF.Max(0, p.Hold - by); Dirty = true; if (p.Hold > 0) return; p.Crew = true; p.Grip = .4f; Say($"The Grubbs have moved in to {p.Name}!"); Modules.Raise(new TurfChanged(p, "grubbs"));
    }
    public void Attack(int k, Place p)
    {
        switch (k)
        {
            case 0: if (SeenOff(p)) return; if (p.Broken) { Weaken(p, .4f); return; } p.Broken = true; Say($"The Grubbs put the window through at {p.Name}!"); Audio.Thud(.6f); Weaken(p, .25f); break;
            case 1: if (p.War > 0) return; p.War = 12; Say($"The Grubbs are undercutting {p.Name}"); Dirty = true; break;
            case 2: { float had = p.Stock; Ring_(p.Name, "The Grubbs have had our van! All the stock's in it!", 14, () => Side("Van Ordinary", 40, "Bit dented. Still sellable.", [new(Do.Stop, "Stop the stolen van", HighSt, 17, 0, CarKind.Van)], () => { p.Stock = 1; Anger = MathF.Min(1, Anger + .1f); Shake_(.12f); }, () => { p.Stock = MathF.Max(0, had - .6f); Weaken(p, .15f); }, Purple), () => { p.Stock = MathF.Max(0, p.Stock - .6f); Weaken(p, .15f); Say($"{p.Name} lost its stock"); }); break; }
            case 3: { int n = 3 + p.Level; Ring_(p.Name, $"There's {n} Grubbs in here asking for \"insurance\"!", 16, () => Side("Policy Excess", 50, "They won't be asking again. Today.", [new(Do.Go, $"Get to {p.Name}", p.At, 8), new(Do.Brawl, "Explain your policy", p.At + p.Out * .4f, 0, n)], () => { p.Hold = 1; Shake_(.15f); }, () => { p.Till *= .3f; Weaken(p, .3f); }), () => { if (SeenOff(p)) return; p.Till *= .3f; Weaken(p, .3f); Say($"The Grubbs cleaned out the till at {p.Name}"); }); break; }
            default: if (p.Till > 40 && p.Guard == null) Raid(); else goto case 0; break;
        }
    }
    /// A bit off the grip of whichever of their places is nearest to giving in.
    void Shake_(float by) { if (Places.Where(p => p.Crew && !p.Mine && p.Name != Lair).MinBy(p => p.Grip) is { } w) Loosen(w, by); }

    // ---- police work against them
    /// The calls that build the case. False if this one cannot happen just now.
    bool GrubbCall(int k)
    {
        if (!Grubbs) return false; void Radio(string text, string name, int pay, int points, int proof, string after, params Step[] steps) => Ring_("Radio", text, 16, () => Side(name, Wage(pay), after, steps, () => { Evidence += proof; Earn(points); Say($"Evidence on the Grubbs: {Evidence}"); }, null, Purple), () => { });
        switch (k)
        {
            case 6: { var l = Places.Where(p => !p.Crew && p.Sort == Sort.Shop && Vector2.Distance(p.At, Focus) > 40).ToList(); if (l.Count == 0) return false; var p = l[Rand(l.Count)]; Radio($"Grubbs leaning on the owner of {p.Name}. Go and lean back.", "Protection racket", 110, 2, 1, "The owner's given a statement. A long one.", new Step(Do.Go, $"Get to {p.Name}", p.At, 10), new Step(Do.Brawl, "Break it up", p.At + p.Out * .4f, 0, 3)); return true; }
            case 7: if (!Den.Crew || Length(Focus, Den.Kerb) < 260) return false; Radio("Purple van, stuffed to the roof. See where it goes. Don't be seen.", "Follow the money", 120, 2, 2, "Every road leads to Overend Depot.", new Step(Do.Tail, "Follow the Grubbs' van", Den.Kerb, 14, 0, CarKind.Van)); return true;
            default: if (Somewhere(150, 520) is not { } at) return false; Radio("Somebody's nicked the mobile library. It's gone purple.", "Overdue", 130, 2, 1, "And the fines. Oh, the fines.", new Step(Do.Stop, "Stop the purple van", at, 17 + Rank, 0, CarKind.Van)); return true;
        }
    }
}

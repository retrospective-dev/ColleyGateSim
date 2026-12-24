using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

public enum Role { Keeper, Guard, Driver }
/// Somebody on the payroll. Straight is how honest they are, which you only find out the hard way.
public sealed class Staff
{
    public string Name { get; set; } = ""; public Role Role { get; set; } public int Skill { get; set; } = 1; public float Straight { get; set; } = 1; public string Word { get; set; } = ""; public string? At { get; set; } public float Taken { get; set; }
    public float Wage => Role switch { Role.Keeper => 2 + 1.5f * Skill, Role.Guard => 3 + 2 * Skill, _ => 2 + Skill }; public int Fee => 20 * Skill; public string Does => Role switch { Role.Keeper => "shopkeeper", Role.Guard => "security", _ => "driver" };
}
/// A day's trade, for the books.
public sealed class Day { public float Sales { get; set; } public float Rent { get; set; } public float Wages { get; set; } public float Stock { get; set; } public float Lost { get; set; } public float Net => Sales + Rent - Wages - Stock - Lost; }

/// Staff, dodgy gear, shopfronts and the books.
public sealed partial class Sim
{
    static readonly string[] names = ["Shaz", "Big Kev", "Nadia", "Tone", "Priya", "Gaz", "Maureen", "Imran", "Doreen", "Wayne", "Jas", "Colin", "Precious", "Mo", "Sandra", "Errol", "Kasia", "Baz", "Winston", "Lorraine", "Harj", "Dot"];
    static readonly string[] good = ["Twenty years in the trade, never a day sick", "Brings their own biscuits. Shares them", "Reference from a vicar. He checks out", "Counts everything twice", "Turned up an hour early"], poor = ["Wears a coat with a lot of pockets", "Last three shops burned down. Bad luck, that", "Reference is written in crayon", "Asked where the cameras are", "Big Nev says hello"];
    public readonly List<Staff> Payroll = new(), Hopefuls = new(); public Day Today = new(), Yesterday = new(); public float Unpaid; public string Page = ""; public int DayNo; int staffDay = -1;
    public Staff? Works(Place p, Role r) => Payroll.Find(s => s.At == p.Name && s.Role == r);
    void Advertise(bool fresh)
    {
        if (!fresh && staffDay == DayNo && Hopefuls.Count > 0) return; staffDay = DayNo; var r = new Random(DayNo * 131 + 7); Hopefuls.Clear(); var free = names.Where(n => !Payroll.Any(s => s.Name == n)).OrderBy(_ => r.Next()).ToArray(); int k = 0;
        foreach (Role role in Enum.GetValues<Role>()) for (int i = 0; i < 3; i++) { bool crook = r.NextDouble() < .33; Hopefuls.Add(new() { Name = free[k++ % free.Length], Role = role, Skill = Math.Clamp(1 + i * 2 - r.Next(2), 1, 5), Straight = crook ? .1f + .2f * (float)r.NextDouble() : .7f + .3f * (float)r.NextDouble(), Word = (crook ? poor : good)[r.Next(5)] }); }
    }
    public void Hire(Staff s, Place p) { if (Works(p, s.Role) is { } old) Payroll.Remove(old); Hopefuls.Remove(s); s.At = p.Name; Payroll.Add(s); Crew_(p); Dirty = true; Say($"{s.Name} starts straight away"); }
    public void Sack(Staff s) { Payroll.Remove(s); if (Places.Find(p => p.Name == s.At) is { } p) Crew_(p); Dirty = true; if (s.Taken > 5) { int back = (int)(s.Taken / 2); Cash += back; Say($"{s.Name} had £{s.Taken:n0} in their coat. You got £{back:n0} back"); } else Say($"{s.Name} has gone"); s.Taken = 0; }
    void Crew_(Place p) { p.Keeper = Works(p, Role.Keeper); p.Guard = Works(p, Role.Guard); p.Driver = Works(p, Role.Driver); }

    /// What a shop is really making an hour, with everything that is going right and wrong.
    public static float Rate(Place p) => p.Sort != Sort.Shop || p.Squat || p.Shut > 0 ? 0 : p.Hourly * (p.Broken ? .5f : 1) * (p.War > 0 ? .7f : 1) * (p.Bent ? 1.7f : 1) * (p.Keeper is { } k ? .95f + .05f * k.Skill : 1);
    public static int MendCost(Place p) => 30 + p.Price / 100; public static int MatchCost(Place p) => (int)(p.Hourly * 3);

    // ---- pages of a place's board
    void StaffPage(Place p, Action<string, int, bool, Action, string?, string> add)
    {
        void Who(Role r, string want) { if (Works(p, r) is { } s) add($"Sack {s.Name}, {s.Does}", 0, true, () => Sack(s), $"£{s.Wage:0.#} an hour", $"Skill {s.Skill} of 5. {s.Word}"); else add(want, 0, true, () => Page = "hire " + r, "", r switch { Role.Keeper => "Banks the takings for you, and a good one sells more", Role.Guard => "Sees off the Grubbs, robbers and bricks", _ => "Fills the warehouse from the Cash and Carry" }); }
        if (p.Sort == Sort.Shop) { Who(Role.Keeper, "Hire a shopkeeper"); Who(Role.Guard, "Hire security"); } else Who(Role.Driver, "Hire a driver");
    }
    void HirePage(Place p, Role r, Action<string, int, bool, Action, string?, string> add) { Advertise(false); var l = Hopefuls.Where(s => s.Role == r).ToList(); foreach (var s in l) add($"{s.Name}, skill {s.Skill}", s.Fee, true, () => { Hire(s, p); Page = "staff"; }, $"£{s.Fee} + £{s.Wage:0.#} an hour", s.Word); if (l.Count == 0) add("Nobody today", 0, false, () => { }, "", "New faces every morning"); }
    public static readonly (string name, int colour, int ink)[] ShopPaints = [("Racing green", 0x1f5a3a, 0xfaf6ea), ("Pillar box red", 0xb8202a, 0xfdf6e3), ("Navy", 0x1c2f66, 0xffd84a), ("Bostin gold", 0xe0a01c, 0x231a14), ("Teal", 0x0f7a80, 0xfdf6e3), ("Hot pink", 0xe0408c, 0xfdf6e3), ("Black", 0x1c1a20, 0xf4c838), ("Cream", 0xf0e6cc, 0x7a1d24), ("Sky", 0x4aa8e0, 0x14243c)];
    public bool Lettering;
    void FrontPage(Place p, Action<string, int, bool, Action, string?, string> add)
    {
        add("Colour", 0, true, () => { p.Paint = (p.Paint + 1) % ShopPaints.Length; }, ShopPaints[p.Paint].name, "Free. Paint's in the shed"); add("Name on the sign", 0, true, () => Lettering = true, p.Sign, "Call it what you like, up to 22 letters"); add(p.Awning ? "Take the awning down" : "Put up an awning", p.Awning ? 0 : 60, true, () => p.Awning = !p.Awning, null, "Keeps the rain off the regulars");
    }
    void Letter(Place p, string t) { t = new string(t.Where(c => c is >= ' ' and <= '~' or '£').ToArray()).Trim(); if (t.Length > 22) t = t[..22].Trim(); p.Label = t == "" || t == p.Name ? null : t; Dirty = true; }
    public void Rename(string t) { if (Visiting is { Mine: true } p) Letter(p, t); Lettering = false; }

    // ---- dodgy gear
    void Dodgy(Place p, float h)
    {
        if (p.Bent) p.Watch = MathF.Min(1, p.Watch + h * (.045f + .015f * p.Level) * (p.Keeper is { Skill: > 3 } ? .7f : 1)); else p.Watch = MathF.Max(0, p.Watch - h * .04f);
    }
    /// Told the police are on their way: get it out of the shop, and get rid of it.
    public void Busy(Place p)
    {
        void Caught(string how) { int fine = Math.Min(Cash, (int)(p.Hourly * 6)); Cash -= fine; Today.Lost += fine; p.Stock = 0; p.Shut = 8; p.Watch = 0; p.Bent = false; Dirty = true; Say($"{how}. £{fine:n0} fine and {p.Name} is shut till later"); }
        var dump = Somewhere(200, 600) ?? RoadAt(Estate).at; Ring_(p.Name, "Police are coming! Get this dodgy gear out of here!", 16, () => Side("Nothing to See Here", 0, "What gear? Never seen any gear.", [new(Do.Go, $"Load up at {p.Name}", p.At, 9), new(Do.Go, "Dump it before they find you", dump, 11)], () => { p.Watch = .25f; p.Stock *= .5f; }, () => Caught("They found the lot")), () => Caught("Raided"));
    }
    /// Joining the police means a clean pair of hands.
    void GoStraight() { bool any = false; foreach (var p in Places) if (p.Bent) { p.Bent = false; any = true; } if (any) Say("The dodgy gear had to go"); }

    // ---- every hour
    /// One stretch of at most half an hour for one of your shops. Returns what is banked.
    float Open(Place p, float h)
    {
        p.War = MathF.Max(0, p.War - h); if (p.Shut > 0) { p.Shut = MathF.Max(0, p.Shut - h); Dodgy(p, h); return 0; } if (p.Squat) return 0; if (!p.Broken) p.Hold = MathF.Min(1, p.Hold + h * .02f); Dodgy(p, h);
        float open = MathF.Min(h, p.Stock * ShelfHours); p.Stock = MathF.Max(0, p.Stock - open / ShelfHours); float made = Rate(p) * open; Today.Sales += made; if (p.Keeper is not { } k) { float room = p.TillMax - p.Till; p.Till = MathF.Min(p.TillMax, p.Till + made); return 0; } if (k.Straight < .35f) { float nicked = made * .3f; k.Taken += nicked; Today.Lost += nicked; made -= nicked; } return made;
    }
    /// Wages, drivers, the calendar, and what steady trade next door does to a Grubb.
    void Payday(float h)
    {
        float due = 0; foreach (var s in Payroll) due += s.Wage * h; bank -= due; Today.Wages += due;
        foreach (var w in Places) if (w.Mine && !w.Crew && w.Sort == Sort.Warehouse && w.Driver is { } d) { w.Run += h * .35f * d.Skill; while (w.Run >= 1) { w.Run -= 1; if (w.Loads + 1 <= w.Room && Cash >= LoadPrice + 40) { Cash -= LoadPrice; Today.Stock += LoadPrice; w.Loads++; } } }
        int busy = Places.Count(p => p.Mine && !p.Crew && p.Sort == Sort.Shop && p.Stock > .05f && p.Shut <= 0); if (busy > 0 && Nev == 1) foreach (var p in Places) if (p.Crew && !p.Mine && p.Name != Lair && (p.Grip -= h * .003f * busy) <= 0) Oust(p, "The Grubbs couldn't compete");
    }
    void Settle(float h)
    {
        if (bank is >= 1 or <= -1) { int n = (int)bank; bank -= n; Cash += n; } if (Cash >= 0) { Unpaid = 0; return; } Cash = 0; if (Payroll.Count == 0) return; Unpaid += h; if (Unpaid < 10) return; Unpaid = 0; foreach (var s in Payroll) s.At = null; Payroll.Clear(); foreach (var p in Places) Crew_(p); Say("Your staff haven't been paid. They've walked out"); Dirty = true;
    }
    void NewDay() { DayNo++; Yesterday = Today; Today = new(); Advertise(true); Dirty = true; Modules.Raise(new Slept(DayNo)); }
    float hourWas = -1;
    void Calendar() { float h = Sky.Hour; if (hourWas >= 0 && hourWas < 7 && h >= 7 && h - hourWas < 3) { NewDay(); if (Owns > 0 && Visiting == null) Say($"Yesterday you {(Yesterday.Net >= 0 ? "made" : "lost")} £{MathF.Abs(Yesterday.Net):n0}"); } hourWas = h; }
    float rumour = 90;
    /// Somebody tips you off about a thief on the payroll, or the police about you.
    void Whispers(float dt)
    {
        if (Duty || Job != null || Race != null || Wanted || Frozen || Talking != null || Ringing != null || Visiting != null) return; if (Places.Find(p => p.Mine && !p.Crew && p.Bent && p.Watch >= 1) is { } hot) { hot.Watch = .99f; Busy(hot); return; }
        if ((rumour -= dt) > 0) return; rumour = 60; if (Payroll.Find(s => s.Taken > 45) is not { } t) return; Ring_("Cash and Carry", $"Your {t.Name}'s flogging your stock out the back of here!", 14, () => { float had = t.Taken; t.Taken = 0; Side("Sticky Fingers", (int)had, $"£{had:n0} in the lining of that coat.", [new(Do.Nab, $"Catch {t.Name}")], () => Sack(t), () => Sack(t)); }, () => { });
    }
    void Staffed(Settings s)
    {
        Payroll.Clear(); foreach (var w in s.Staff ?? []) if (w is { Name.Length: > 0 } && Places.Exists(p => p.Name == w.At && p.Mine) && float.IsFinite(w.Straight) && float.IsFinite(w.Taken)) { w.Skill = Math.Clamp(w.Skill, 1, 5); Payroll.Add(w); }
        foreach (var (n, v) in s.Property ?? new()) if (v is { Length: 6 } && v[3] > 0 && Places.Exists(p => p.Name == n && p.Mine) && !Payroll.Any(w => w.At == n)) Payroll.Add(new() { Name = names.First(q => !Payroll.Any(w => w.Name == q)), Role = Role.Keeper, Skill = 3, At = n, Word = "Been here since you bought it" }); foreach (var p in Places) Crew_(p);
        Today = s.Today ?? new(); Yesterday = s.Yesterday ?? new(); DayNo = Math.Max(0, s.DayNo); Advertise(true);
    }
}

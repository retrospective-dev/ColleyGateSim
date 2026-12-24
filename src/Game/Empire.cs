using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

public enum Sort { House, Shop, Warehouse, Supplier, Nick }
/// Somewhere that can be bought or worked from. The building is a real footprint; the name, the price and the trade are made up.
public sealed class Place
{
    public string Name = "", What = ""; public Sort Sort; public int Price; public DoorRef Door; public Vector2 At, Out, Kerb; public float KerbYaw;
    /// Pounds an hour of game time, or loads a warehouse can hold.
    public float Take; public int Room;
    public bool Mine, Let; public int Level; public float Till, Loads; /// How full the shelves are, 0 to 1.
    public float Stock;
    /// Crew: the Grubbs run it, whoever holds the deeds. Grip is how firmly, Hold is how firmly you have yours. War, Shut: hours left of being undercut, and of being closed.
    public bool Crew, Broken, Bent, Awning, Cut; public float Grip, Hold = 1, War, Shut, Watch, Run; public int Paint; public string? Label; public Staff? Keeper, Guard, Driver;
    public string Sign => Label ?? Name; public bool Squat => Mine && Crew; public int Cost => Cut ? (int)(Price * .4f / 10) * 10 : Price;
    public float Hourly => Sort == Sort.House ? Let ? Price / 90f : 0 : Take * Sim.Grow[Level]; public float TillMax => Hourly * 12; public int Worth => Price + Enumerable.Range(0, Level).Sum(Sim.ExpandCost(this));
}

/// The business side: houses, shops and warehouses to buy, stock, expand and defend.
public sealed partial class Sim
{
    /// Real shop units with no known name on them, and who trades there in the game. The number is the building's place in the map file.
    public static readonly (string name, int building)[] Units = [("Batter Days", 4065), ("The Cob Father", 4082), ("Suds Law", 3765), ("A Cut Above Nowt", 3815), ("Bab's Bakes", 1603), ("Insert Coin", 1386), ("Tyre and Error", 4087), ("The Legless Arms", 3772), ("Rug Life", 1604), ("Cradley Nick", 4080)];
    public static bool IsUnit(string? name) => name != null && name != "Cradley Nick" && Units.Any(u => u.name == name);
    static readonly (string name, string what, int price)[] Shops = [("Batter Days", "Chip shop", 900), ("The Cob Father", "Sandwich shop", 1400), ("Suds Law", "Launderette", 2000), ("A Cut Above Nowt", "Hairdresser", 2600), ("Bab's Bakes", "Bakery", 3400), ("Insert Coin", "Arcade", 4800), ("Tyre and Error", "Car parts", 6500), ("The Legless Arms", "Pub", 9000), ("Rug Life", "Carpet shop", 12000)];
    static readonly (string name, int building, int price, int room)[] Sheds = [("Unit 7", 3780, 2500, 4), ("The Old Nail Works", 3806, 6500, 9), ("Overend Depot", 1867, 14000, 20)];
    static readonly (string name, string what, string kind, Vector2 near, float least, float most, int price)[] Homes = [("The Bedsit", "One room and a kettle", "flats", new(115, -36), 200, 900, 400), ("Two Up, Two Down", "Small, but it's yours", "house", new(20, 150), 38, 58, 1500), ("The Semi", "Room for a settee", "house", new(-190, 60), 62, 85, 3500), ("Dunroamin", "A bit posh", "house", new(330, 180), 95, 130, 8000), ("The Big House", "You've made it, bab", "house", new(-330, -330), 150, 260, 20000)];
    public static readonly float[] Grow = [1, 1.5f, 2.2f, 3.2f]; static readonly float[] expand = [.6f, 1.0f, 1.6f]; public const int LoadPrice = 60; public const float ShelfHours = 10;
    public static Func<int, int> ExpandCost(Place p) => k => (int)(p.Price * expand[k] / 10) * 10; public static int BuyIn(Place p) => (int)MathF.Ceiling(p.Hourly * ShelfHours * .25f / 5) * 5; 

    public readonly List<Place> Places = new(); public Place? Visiting, Home; public bool Dirty; public int Clothes; float raidIn = 420;
    public sealed class Tip { public string From = "", Text = ""; public float Left, For; public Action Take = () => { }; public Action? Miss; }
    public Tip? Ringing; public static readonly (string name, Vector3 top, Vector3 legs)[] Wardrobe = [("Blue hoodie", new(.13f, .17f, .5f), new(.16f, .18f, .24f)), ("Red trackie", new(.74f, .10f, .10f), new(.70f, .08f, .10f)), ("Racing green", new(.06f, .34f, .20f), new(.55f, .46f, .32f)), ("Business suit", new(.09f, .10f, .16f), new(.09f, .10f, .16f)), ("Sunday best", new(.93f, .88f, .76f), new(.35f, .24f, .18f)), ("Claret and blue", new(.42f, .05f, .16f), new(.30f, .62f, .88f)), ("Bostin gold", new(.95f, .66f, .08f), new(.10f, .09f, .09f)), ("Big Nev's coat", new(.36f, .13f, .50f), new(.20f, .08f, .28f))];
    public (string name, Vector3 top, Vector3 legs) Outfit => Wardrobe[Math.Clamp(Clothes, 0, Clothing - 1)]; /// The last outfit has to be won.
    int Clothing => Wardrobe.Length - (Nev == 2 ? 0 : 1);
    public Vector2 WakeAt => Home?.At is { } h ? h + Home.Out * .7f : Start; public Place Nick => Places.First(p => p.Sort == Sort.Nick); public Place Supplier => Places.First(p => p.Sort == Sort.Supplier);
    public int Worth => Cash + Places.Where(p => p.Mine).Sum(p => p.Worth); public int Owns => Places.Count(p => p.Mine); public int ForSale => Places.Count(p => p.Price > 0);
    public string Title => Owns == ForSale ? "King of Cradley" : Owns == 0 ? "Skint" : Worth switch { < 3000 => "Grafter", < 10000 => "Market trader", < 30000 => "Gaffer", < 80000 => "Tycoon", _ => "Millionaire, nearly" };

    // ---- finding them
    void PlaceProperty()
    {
        void Add(string name, string what, Sort sort, int price, Shell sh, float take = 0, int room = 0) { if (Spot(sh) is not { } q) throw new InvalidOperationException("No room outside " + name); Places.Add(new() { Name = name, What = what, Sort = sort, Price = price, Take = take, Room = room, Door = q.door, At = q.at, Out = q.door.Out, Kerb = q.kerb, KerbYaw = q.yaw }); }
        var by = World.Shells.ToDictionary(s => s.Id); foreach (var (n, w, p) in Shops) Add(n, w, Sort.Shop, p, by[Units.First(u => u.name == n).building], p / 45f); foreach (var (n, b, p, r) in Sheds) Add(n, "Warehouse", Sort.Warehouse, p, by[b], 0, r); Add("Cash and Carry", "Stock by the load", Sort.Supplier, 0, by[3757]); Add("Cradley Nick", "Police station", Sort.Nick, 0, by[4080]);
        foreach (var h in Homes)
        { // the nearest one of about the right size that has a good way in, and nothing next to a school
            Shell? best = null; foreach (var s in World.Shells.Where(s => s.B.k == h.kind && s.B.Signs.Length == 0 && MathF.Abs(Size(s.P)) is var a && a > h.least && a < h.most).OrderBy(s => Vector2.DistanceSquared(s.P[0], h.near)).Take(250)) if (!NearSchool(s.P[0], 90) && !Places.Any(p => p.Door.Shell == s) && Spot(s) != null) { best = s; break; } if (best == null) throw new InvalidOperationException("No house for " + h.name); Add(h.name, h.what, Sort.House, h.price, best);
        }
        foreach (var p in Places) p.Paint = p.Name.Sum(c => c) % ShopPaints.Length; SettleIn();
    }
    static float Size(Vector2[] P) { float a = 0; for (int i = 0; i < P.Length; i++) a += M.Cross(P[i], P[(i + 1) % P.Length]); return a / 2; }
    /// A place for the board beside a door that can be reached, and the kerb it is nearest.
    (DoorRef door, Vector2 at, Vector2 kerb, float yaw)? Spot(Shell sh)
    {
        (DoorRef, Vector2, Vector2, float)? best = null; float bd = 1e9f; foreach (var d in World.AllDoorsOf(sh))
        {
            if (d.Door.Floor - Map.Ground(d.At + d.Out) > 1.3f || !World.Clear(sh, d.Door.Edge, d.Door.Mid)) continue; var (road, dir) = RoadAt(d.At + d.Out * 3); float far = Vector2.Distance(road, d.At); if (far > 48 || far + 4 > bd) continue; var side = M.RightOf(d.Out);
            for (float o = 1.0f; o < 3.4f; o += .4f) for (float u = d.Door.Width / 2 + 1.1f; u < 5; u += .4f) foreach (int k in new[] { -1, 1 }) { var at = d.At + d.Out * o + side * u * k; float bad = far + o * 2 + u; if (bad >= bd || Map.Push(at, .45f) != Vector2.Zero || Map.SurfaceAt(at) == Surf.Road || World.ShellAt(at) != null || Map.Blocked(at, d.At + d.Out * .8f) || Booths.Any(b => Vector2.Distance(b.At, at) < 3) || Locals.Any(l => Vector2.Distance(l.At, at) < 4) || Junks.Any(j => Vector2.Distance(j.At, at) < .8f) || World.NearDoor(at, Map.Ground(at), .7f) != null) continue; bd = bad; var ed = Map.Edges[Roads.Nearest(road, 4).Item1]; var to = M.Norm(d.At - road); var lane = M.RightOf(dir) * (Vector2.Dot(M.RightOf(dir), to) > 0 ? 1 : -1); best = (d, at, road + lane * MathF.Max(1, ed.w / 2 - 1.3f), M.Yaw(Vector2.Dot(lane, M.RightOf(dir)) > 0 ? -dir : dir)); }
        }
        return best;
    }
    public Place? PlaceHere() { if (!Playing || Car != null || Inside || Wanted || Frozen || Race != null || Job != null) return null; var p = Places.MinBy(q => Vector2.DistanceSquared(q.At, Pos)); return p != null && Vector2.Distance(p.At, Pos) < 1.7f && (DoorAt() is not { } d || Vector2.Distance(d.door.At, Pos) > Vector2.Distance(p.At, Pos)) ? p : null; }
    public string Offer(Place p) => p.Sort switch { Sort.Nick => Duty ? "Police station" : "Join the police", Sort.Supplier => "Cash and Carry", _ => p.Crew ? $"{p.Name}, run by the Grubbs" : p.Mine ? p.Sign : $"{p.Name}, for sale" };

    // ---- what can be done at each
    public readonly record struct Choice(string Text, string Note, bool Can, Action Do, string Hint = "");
    public List<Choice> Choices(Place p)
    {
        var l = new List<Choice>(); void Add(string t, int cost, bool ok, Action go, string? note = null, string hint = "") => l.Add(new(t, note ?? (cost > 0 ? $"£{cost:n0}" : ""), ok && Cash >= cost, () => { Cash -= cost; go(); Dirty = true; if (cost > 0) Audio.Coin(); }, hint));
        if (p.Crew) { TheirChoices(p, Add); return l; } if (p.Mine && Page == "staff") { StaffPage(p, Add); return l; } if (p.Mine && Page == "front") { FrontPage(p, Add); return l; } if (p.Mine && Page.StartsWith("hire ") && Enum.TryParse<Role>(Page[5..], out var role)) { HirePage(p, role, Add); return l; }
        if (p.Sort == Sort.Nick) { if (Duty) Add("Finish your shift", 0, true, () => { SignOff(); Visiting = null; }); else Add(Points > 0 ? "Start a shift" : "Sign up", 0, true, () => { Visiting = null; SignOn(); }); return l; }
        if (p.Sort == Sort.Supplier) { foreach (var q in Places.Where(q => q.Mine && !q.Crew && q.Sort is Sort.Shop or Sort.Warehouse).OrderBy(q => q.Sort == Sort.Shop ? q.Stock : q.Loads / q.Room).Take(9)) { bool full = q.Sort == Sort.Shop ? q.Stock > .9f : q.Loads >= q.Room; Add($"Stock for {q.Name}", 0, !full && !Duty && Cash >= RunCost(q), () => { Visiting = null; StockRun(q, true); }, full ? "Full" : q.Sort == Sort.Shop ? $"£{RunCost(q):n0}" : $"£{LoadPrice} a load"); } return l; }
        if (!p.Mine) { Add("Buy it", p.Cost, !Duty, () => Buy(p), null, Duty ? "Not while you're on duty" : p.Cut ? "Going cheap, now the Grubbs are out" : ""); return l; }
        switch (p.Sort)
        {
            case Sort.House:
                if (Home != p) Add("Live here", 0, true, () => { Home = p; p.Let = false; p.Till = 0; Say("You live here now"); }); else { Add("Sleep until morning", 0, true, Sleep); Add("Change your clothes", 0, true, () => { Clothes = (Clothes + 1) % Clothing; Look.TopCol = Look.LegCol = -1; }, Outfit.name); Add("Look in the mirror", 0, true, () => { Visiting = null; Add_On<Looks>().Mirror(Looks.Kind.All); }); var hm = Add_On<Homes_>(); if (hm.HasGarage) Add("Open the garage", 0, !Duty, () => { Visiting = null; hm.Garage(p); }); else Add("Build a garage", Homes_.GaragePrice, true, hm.BuyGarage, null, "Get any of your cars out from here"); }
                if (Home != p) { if (p.Let) Add("Collect the rent", 0, p.Till >= 1, () => Collect(p), $"£{(int)p.Till:n0}"); Add(p.Let ? "Give the tenants notice" : "Let it out", 0, true, () => { p.Let = !p.Let; p.Till = 0; }, p.Let ? "" : $"£{p.Price / 90f:0} an hour"); } break;
            case Sort.Shop:
                Add("Empty the till", 0, p.Till >= 1, () => Collect(p), $"£{(int)p.Till:n0}"); Add("Fetch stock yourself", 0, p.Stock < .9f && !Duty && Cash >= RunCost(p), () => { Visiting = null; StockRun(p, false); }, $"£{RunCost(p):n0}"); Add("Have stock delivered", RunCost(p) * 2, p.Stock < .9f, () => { p.Stock = 1; Today.Stock += RunCost(p) * 2; Say("Shelves are full"); });
                if (p.Level < 3) Add("Expand", ExpandCost(p)(p.Level), true, () => { float was = p.Stock; p.Level++; p.Stock = was * Grow[p.Level - 1] / Grow[p.Level]; Say($"{p.Name} got bigger"); }); if (p.Broken) Add("Mend the window", MendCost(p), true, () => { p.Broken = false; Today.Lost += MendCost(p); Say("Good as new"); }, null, "You only sell half as much with it boarded up"); if (p.War > 0) Add("Match their prices", MatchCost(p), true, () => { p.War = 0; Today.Lost += MatchCost(p); Shake_(.05f); Say("They've given up on that idea"); }, null, $"The Grubbs are undercutting you for another {p.War:0} hours");
                Add("Staff", 0, true, () => Page = "staff", string.Join(", ", new[] { p.Keeper?.Name, p.Guard?.Name }.OfType<string>()) is { Length: > 0 } who ? who : "Nobody yet"); Add("Shopfront", 0, true, () => Page = "front", p.Label == null ? "" : p.Sign); Add(p.Bent ? "Go straight" : "Sell dodgy gear", 0, !Duty, () => { p.Bent = !p.Bent; if (p.Bent) Say("Keep it under the counter"); }, p.Bent ? $"{p.Watch:P0} watched" : "+70% takings", p.Bent ? "At 100% the police come round" : "Pays a lot better, until the police notice"); break;
            case Sort.Warehouse: Add("Fetch stock", 0, p.Loads < p.Room && !Duty && Cash >= LoadPrice, () => { Visiting = null; StockRun(p, false); }, $"£{LoadPrice} a load"); if (p.Level < 3) Add("Make it bigger", ExpandCost(p)(p.Level), true, () => { p.Level++; p.Room += Sheds.First(s => s.name == p.Name).room; }); Add("Staff", 0, true, () => Page = "staff", p.Driver?.Name ?? "Nobody yet", "A driver keeps the place full"); break;
        }
        return l;
    }
    public void Buy(Place p) { p.Mine = true; p.Crew = p.Cut = p.Broken = p.Bent = false; p.Hold = 1; p.Grip = p.War = p.Shut = p.Watch = 0; foreach (var h in Heavies) if (h.At == p) { h.Out = true; h.Left = 8; } Modules.Raise(new TurfChanged(p, "you")); if (p.Sort == Sort.Shop) p.Stock = .5f; if (p.Sort == Sort.House && Home == null) Home = p; Say(Owns == ForSale ? "You own the lot! King of Cradley!" : p.Sort == Sort.House && Home == p ? "Home sweet home" : $"{p.Name} is yours"); Audio.Beep(1040); }
    void Collect(Place p) { int n = (int)p.Till; p.Till -= n; Coins(Pos, n); }
    static int RunCost(Place p) => p.Sort == Sort.Warehouse ? LoadPrice : BuyIn(p);

    // ---- the passing of time
    /// Hours of trade at everything owned, whether slept through or lived through.
    public void Trade(float hours)
    {
        for (float left = hours; left > 0;)
        {
            float h = MathF.Min(left, .5f); left -= h; foreach (var p in Places)
            {
                if (!p.Mine) continue; if (p.Sort == Sort.House) { float was = p.Till; p.Till = MathF.Min(p.TillMax, p.Till + p.Hourly * h); Today.Rent += p.Till - was; continue; } if (p.Sort != Sort.Shop) continue; bank += Open(p, h); if (p.Stock < .15f && !p.Squat && Places.Find(w => w.Mine && !w.Crew && w.Sort == Sort.Warehouse && w.Loads >= 1) is { } wh) { wh.Loads--; p.Stock = 1; }
            }
            Payday(h); Settle(h);
        }
    }
    float bank;
    void Sleep()
    {
        if (Duty) SignOff(); float h = (7 - Sky.Hour + 24) % 24; if (h < .5f) h += 24; int was = Cash; float tills = Places.Sum(p => p.Till); Trade(h); NewDay(); hourWas = 7; Sky.Hour = 7; Sky.Update(); Hp = 100; Heat = 0; Visiting = null; int made = Cash - was + (int)(Places.Sum(p => p.Till) - tills); BringHome(); Say(made > 0 ? $"Morning! You made £{made:n0} overnight" : "Morning!");
    }
    /// The player's own car, waiting outside.
    void BringHome() { if (Home is not { } h || Mine is not { Wreck: false } v || v == Car || Vector2.Distance(v.Pos, h.Kerb) < 25) return; Unpark(v); loose.Remove(v); Tidy(h.Kerb); v.Pos = h.Kerb; v.Yaw = h.KerbYaw; v.Vel = default; v.Snap(Map); Park(v); }
    void Tidy(Vector2 at, float r = 7) { foreach (var t in Traffic.Cars.ToArray()) if (Vector2.Distance(t.V.Pos, at) < r + 4) Traffic.Take(t); foreach (var v in ParkedNear(at, 20).ToArray()) if (v != Mine && Vector2.Distance(v.Pos, at) < r) { Unpark(v); loose.Remove(v); } }
    void Empire(float dt)
    {
        if (!Playing) { Visiting = null; Ringing = null; return; } Trade(dt * TimeScale / 3600); if (Ringing is { } t && (t.Left -= dt) <= 0) { Ringing = null; t.Miss?.Invoke(); }
        Calendar(); if (Grubbs || Duty || Job != null || Race != null || Wanted || Frozen || Talking != null || Ringing != null) return; if (Places.Any(p => p.Mine && !p.Crew && p.Sort == Sort.Shop && p.Till > 40)) { raidIn -= dt; if (raidIn <= 0) { raidIn = 420 + Rand(300); var rich = Places.Where(p => p.Mine && !p.Crew && p.Sort == Sort.Shop).MaxBy(p => p.Till)!; if (!SeenOff(rich)) Raid(); } }
    }
    public void Ring_(string from, string text, float secs, Action take, Action? miss = null) { Ringing = new() { From = from, Text = text, Left = secs, For = secs, Take = take, Miss = miss }; Audio.Beep(880); }
    /// The N key: whatever is ringing gets answered.
    public void Answer() { if (Ringing is not { } t || Frozen || Job != null || Race != null) return; Ringing = null; Audio.Click(); t.Take(); }

    // ---- work
    void Side(string name, int prize, string after, Step[] steps, Action? won = null, Action? lost = null, Vector3 paint = default) { Job = new() { Job = new(name, 0, prize, [], steps, after), Index = 0, Side = true, Won = won, Lost = lost, Paint = paint, Came = Car?.S.Kind ?? CarKind.Nova }; Failed = null; Start_(); }
    /// How many loads a vehicle takes in one go.
    public static int Boot(CarKind? k) => k switch { CarKind.Bus => 6, CarKind.Van or CarKind.IceCream => 4, CarKind.Pickup or CarKind.MilkFloat => 3, null => 1, _ => 1 };
    public void StockRun(Place p, bool there)
    {
        var steps = new List<Step>(); if (!there) steps.Add(new(Do.Go, "Go to the Cash and Carry", Supplier.At, 7)); steps.Add(new(Do.Go, $"Take the stock to {p.Name}", p.At, 7));
        Side("Stock run", 0, p.Sort == Sort.Shop ? "Shelves are full" : "All in and stacked", [.. steps], () =>
        {
            if (p.Sort == Sort.Shop) { int c = RunCost(p); if (Cash < c) { Say("You can't pay for it"); return; } Cash -= c; Today.Stock += c; p.Stock = 1; return; } int n = Math.Min(Math.Min(Boot(Car?.S.Kind), p.Room - (int)MathF.Ceiling(p.Loads)), Cash / LoadPrice); Cash -= n * LoadPrice; Today.Stock += n * LoadPrice; p.Loads += n; Say(n == 1 && Boot(Car?.S.Kind) == 1 ? "One load in. A van would carry four" : $"{n} loads in the warehouse");
        });
    }
    void Raid()
    {
        var p = Places.Where(q => q.Mine && !q.Crew && q.Sort == Sort.Shop && q.Till > 40).MaxBy(q => q.Till)!; int loot = (int)(p.Till * .7f);
        Ring_(p.Name, $"We've been robbed! They've had £{loot:n0} out the till!", 14, () => { p.Till -= loot; Side("Stop, Thief!", loot, $"Back where it belongs. {p.Name} says ta.", [new(Do.Stop, "Stop the getaway van", HighSt, 17, 0, CarKind.Van)], null, () => Say($"They got away with £{loot:n0}"), new(.18f, .18f, .22f)); }, () => { p.Till -= loot; Say($"{p.Name} lost £{loot:n0}"); });
    }

    // ---- saving
    public void Store(Settings s) { s.Property = Places.Where(p => p.Mine).ToDictionary(p => p.Name, p => new[] { p.Level, p.Stock, p.Till, p.Keeper != null ? 1 : 0, p.Let ? 1 : 0, p.Loads, p.Broken ? 1 : 0, p.Bent ? 1 : 0, p.Paint, p.Crew ? 1 : 0, p.Hold, p.Watch, p.Shut, p.Awning ? 1 : 0, p.War });
        s.Turf = Places.Where(p => !p.Mine && (p.Crew || p.Cut)).ToDictionary(p => p.Name, p => p.Crew ? p.Grip : -1); s.Signs = Places.Where(p => p.Mine && p.Label != null).ToDictionary(p => p.Name, p => p.Label!); s.Staff = [.. Payroll]; s.Today = Today; s.Yesterday = Yesterday; s.DayNo = DayNo; s.Nev = Nev; s.Evidence = Evidence; s.Anger = Anger; s.Tough = Tough; s.Chapters = 2; s.Boards = Hoardings.Select((h, i) => (h, i)).Where(q => q.h.Down).Select(q => q.i).ToList(); s.Feats = [.. Feats]; s.Tallies = new(Tallies); s.Home = Home?.Name; s.Points = Points; s.Clothes = Clothes; }
    public void Restore(Settings s)
    {
        foreach (var (n, v) in s.Property ?? new()) if (Places.Find(p => p.Name == n && p.Price > 0) is { } p && v is { Length: >= 6 } && v.All(float.IsFinite)) { p.Mine = true; p.Crew = p.Cut = false; p.Grip = 0; p.Level = Math.Clamp((int)v[0], 0, 3); p.Stock = M.Clamp(v[1], 0, 1); if (v.Length >= 15) { p.Broken = v[6] > 0; p.Bent = v[7] > 0; p.Paint = Math.Clamp((int)v[8], 0, ShopPaints.Length - 1); if (v[9] > 0) { p.Crew = true; p.Grip = .4f; } p.Hold = M.Clamp(v[10], 0, 1); p.Watch = M.Clamp(v[11], 0, 1); p.Shut = M.Clamp(v[12], 0, 24); p.Awning = v[13] > 0; p.War = M.Clamp(v[14], 0, 24); } p.Let = v[4] > 0; if (p.Sort == Sort.Warehouse) p.Room = Sheds.First(q => q.name == n).room * (1 + p.Level); p.Till = M.Clamp(v[2], 0, p.TillMax); p.Loads = M.Clamp(v[5], 0, p.Room); }
        foreach (int i in s.Boards ?? []) if (i >= 0 && i < Hoardings.Count) Hoardings[i].Down = true; foreach (var f in s.Feats ?? []) if (AllFeats.Any(q => q.Name == f)) Feats.Add(f); Tough = Math.Clamp(s.Tough, 0, 2); foreach (var (n, v) in s.Tallies ?? new()) if (float.IsFinite(v)) Tallies[n] = v;
        Nev = Math.Clamp(s.Nev, 0, 2); Evidence = Math.Clamp(s.Evidence, 0, 99); Anger = M.Clamp(s.Anger, 0, 1); if (s.Turf is { } turf) foreach (var p in Places) if (!p.Mine) { bool known = turf.TryGetValue(p.Name, out var g) && float.IsFinite(g); p.Crew = known && g >= 0 && Nev < 2; p.Grip = p.Crew ? M.Clamp(g, 0, 1) : 0; p.Cut = known && !p.Crew; }
        foreach (var (n, t) in s.Signs ?? new()) if (Places.Find(p => p.Name == n && p.Mine) is { } p && t != null) Letter(p, t); Staffed(s);
        Home = Places.Find(p => p.Name == s.Home && p.Mine && p.Sort == Sort.House); Points = Math.Max(0, s.Points); Clothes = Math.Clamp(s.Clothes, 0, Clothing - 1); if (Home != null) { Pos = WakeAt; Y = Map.Ground(Pos); LookYaw = Yaw = M.Yaw(M.Norm(Home.Kerb - Pos)); BringHome(); }
    }
}

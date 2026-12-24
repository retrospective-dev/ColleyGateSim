using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Buys, stocks, robs and polices the town: `--selftest --empire`.
public static class EmpireTest
{
    const float dt = 1 / 60f;
    public static void Run(Action<string, bool, string> check, Sim s)
    {
        void Pick(Place p, string what) { var c = s.Choices(p).First(x => x.Text.StartsWith(what)); if (!c.Can) throw new InvalidOperationException($"{p.Name}: cannot {what}"); c.Do(); } string Names(IEnumerable<Place> q) => string.Join(", ", q.Select(p => p.Name));
        var bad = s.Places.Where(p => s.Map.SurfaceAt(p.At) == Surf.Road || s.NearSchool(p.At, 60) || s.Map.SurfaceAt(p.Kerb) != Surf.Road).ToList(); check("places to buy", s.Places.Count == 19 && bad.Count == 0 && s.Places.Select(p => p.Door.Shell).Distinct().Count() == 19, $"{s.Places.Count(p => p.Sort == Sort.Shop)} shops, {s.Places.Count(p => p.Sort == Sort.Warehouse)} warehouses, {s.Places.Count(p => p.Sort == Sort.House)} homes, all £{s.Places.Sum(p => p.Price):n0}; wrong: {Names(bad)}");
        var lost = new List<Place>(); foreach (var p in s.Places) { s.MoveTo(p.At + p.Out * .7f); s.Update(dt, default, false); if (s.PlaceHere() != p) { lost.Add(p); continue; } s.Update(dt, new() { Use = true }, false); if (s.Visiting != p) lost.Add(p); s.Visiting = null; } check("boards can be used", lost.Count == 0, lost.Count == 0 ? "E opens every one" : Names(lost));
        var kinds = s.Places.Where(p => p.Sort is Sort.Shop or Sort.Nick).Select(p => (p, Interior.For(s.World, p.Door))).ToList(); check("insides suit the trade", kinds.All(k => k.Item2.Name == k.p.Name && k.Item2.Rooms.Count > 0), string.Join(", ", kinds.Select(k => $"{k.p.Name} {k.Item2.Kind}")));

        var shop = s.Places.First(p => p.Name == "Batter Days"); s.Cash = 100; bool poor = !s.Choices(shop)[0].Can; s.Cash = 1000; Pick(shop, "Buy"); check("buying", poor && shop.Mine && s.Cash == 100 && s.Title == "Grafter", $"£{s.Cash} left, {s.Title}"); s.Trade(3); float till = shop.Till; check("trading", MathF.Abs(till - 60) < 1 && MathF.Abs(shop.Stock - .2f) < .02f, $"£{till:0} and {shop.Stock:P0} stock after 3 hours"); s.Trade(9); check("no stock, no sales", shop.Till is > 95 and < 105 && shop.Stock < .01f, $"£{shop.Till:0}"); Pick(shop, "Empty"); check("emptying the till", s.Cash is > 195 and <= 205, $"£{s.Cash}");
        void Drive(int tries, CarKind kind) { var v = new Vehicle(Models.Spec(kind), s.Pos, 0, default); v.Snap(s.Map); if (s.Car != null) { s.Unpark(s.Car); s.Car = null; } s.Enter(v); for (int i = 0; i < 60 * tries && s.Job != null; i++) { if (s.Aim() is { } g && i % 30 == 0) { s.MoveTo(g); s.Car!.Vel = default; } s.Update(dt, default, false); } }
        int cost = Sim.BuyIn(shop); s.Cash = 500; Pick(shop, "Fetch"); bool began = s.Job is { Side: true } && s.JobHere() == null; Drive(10, CarKind.Nova); check("stock run", began && s.Job == null && shop.Stock > .97f && s.Cash == 500 - cost, $"cost £{cost}, shelves {shop.Stock:P0}"); s.Cash = 5000; Pick(shop, "Expand"); bool bigger = shop.Level == 1 && shop.Hourly == 30; s.Hire(new() { Name = "Test", Role = Role.Keeper, Skill = 3 }, shop); int was = s.Cash; s.Trade(2); check("expanding and a shopkeeper", bigger && s.Cash - was is >= 51 and <= 54, $"£{s.Cash - was} banked in 2 hours, after wages");
        var shed = s.Places.First(p => p.Name == "Unit 7"); s.Cash = 5000; s.Buy(shed); Pick(shed, "Fetch"); Drive(10, CarKind.Van); check("warehouse run in a van", shed.Loads == 4 && s.Cash == 5000 - 4 * Sim.LoadPrice, $"{shed.Loads} loads"); float used = shed.Loads; s.Trade(24); check("warehouse feeds the shops", shed.Loads < used && shop.Stock > .1f, $"{shed.Loads} loads left after a day");
        // a robbery, chased, and one ignored
        s.Sack(shop.Keeper!); shop.Till = 100; var raid = typeof(Sim).GetMethod("Raid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!; s.Cash = 0; raid.Invoke(s, null); bool rang = s.Ringing != null; s.Answer(); bool on = s.Job?.Now.What == Do.Stop && s.Quarry != null; for (int i = 0; i < 180; i++) s.Update(dt, default, false); if (s.Job?.Target is { } van) van.Hp = 30; s.Update(dt, default, false); check("stopping a robbery", rang && on && s.Job == null && s.Cash == 70, $"£{s.Cash} back"); shop.Till = 100; raid.Invoke(s, null); for (int i = 0; i < 60 * 16; i++) s.Update(dt, default, false); check("ignoring one", s.Ringing == null && shop.Till < 60 && s.Job == null, $"£{shop.Till:0} left in the till");
        // homes
        if (s.Car != null) s.Exit(); s.Car = null; var flat = s.Places.First(p => p.Name == "The Bedsit"); var semi = s.Places.First(p => p.Name == "The Semi"); s.Cash = 0; s.Buy(flat); s.Buy(semi); Pick(semi, "Let"); s.Sky.Hour = 22; s.Hp = 40; semi.Till = 0; Pick(flat, "Sleep"); check("sleeping at home", s.Home == flat && MathF.Abs(s.Sky.Hour - 7) < .1f && s.Hp == 100 && semi.Till is > 340 and < 360, $"£{semi.Till:0} rent overnight"); check("your car is outside", s.Mine is { } mc && Vector2.Distance(mc.Pos, flat.Kerb) < 26, ""); string coat = s.Outfit.name; Pick(flat, "Change"); s.Harm(200); for (int i = 0; i < 240; i++) s.Update(dt, default, false); check("clothes, and waking at home", s.Outfit.name != coat && Vector2.Distance(s.Pos, flat.At) < 4, s.Outfit.name);
        var set = new Settings(); s.Points = 5; s.Store(set); var json = System.Text.Json.JsonSerializer.Serialize(set); var again = System.Text.Json.JsonSerializer.Deserialize<Settings>(json)!; float loads = shed.Loads; foreach (var p in s.Places) { p.Mine = p.Let = false; p.Level = 0; p.Till = p.Stock = p.Loads = 0; } s.Home = null; s.Points = 0; s.Restore(again); check("saved and loaded", s.Owns == 4 && s.Home == flat && shop.Level == 1 && shed.Loads == loads && semi.Let && s.Rank == 1, json.Length + " characters");
        foreach (var p in s.Places.Where(p => p.Price > 0 && !p.Mine)) s.Buy(p); check("owning the lot", s.Title == "King of Cradley", $"£{s.Worth:n0}");
        // the police
        s.Points = 0; s.MoveTo(s.Nick.At + s.Nick.Out * .7f); Pick(s.Nick, "Sign up"); var patrol = s.ParkedNear(s.Nick.Kerb, 10).FirstOrDefault(v => v.S.Kind == CarKind.Police); check("signing on", s.Duty && s.RankName == "Special" && patrol != null && s.JobHere() == null && s.StartHere() == null, "patrol car outside"); for (int i = 0; i < 60 * 25 && s.Ringing == null; i++) s.Update(dt, default, false); check("the radio", s.Ringing?.From == "Radio", s.Ringing?.Text ?? "silent"); s.Ringing = null;
        if (patrol != null) s.Enter(patrol); for (int k = 0; k < 6; k++)
        {
int cash = 0, pts = 0; string name = "", how = "", say = ""; int go = 0; bool won = false; for (; go < 3 && !won; go++)
            {
                for (int q = 0; q < 4 && s.Ringing == null; q++) s.Call_(k); say = s.Ringing?.Text ?? "none"; cash = s.Cash; pts = s.Points; s.Answer(); if (s.Job == null) { how = "did not start: " + say; continue; } name = s.Job.Job.Name; how += (go > 0 ? "; " : "") + Work(s, 150); won = s.Points > pts && s.Cash > cash; if (!won) { s.QuitJob(); s.Ringing = null; if (s.Car == null) { var v = new Vehicle(Models.Spec(CarKind.Police), s.Pos, 0, new(1)); v.Snap(s.Map); s.Enter(v); } s.ResetCar(); }
            }
            check($"call {k + 1}, {name}", won, $"{how}, go {go}, £{s.Cash - cash}, {s.Points} points"); s.QuitJob(); s.Failed = null; if (s.Car == null) { var v = new Vehicle(Models.Spec(CarKind.Police), s.Pos, 0, new(1)); v.Snap(s.Map); s.Enter(v); s.ResetCar(); }
        }
        check("promotion", s.Rank >= 2, s.RankName); int held = s.Points; s.Offend(3); check("sent home for trouble", !s.Duty && !s.Wanted && s.Points == Math.Max(held - 1, 12), s.Toast); s.SignOn(); s.SignOff(); check("signing off", !s.Duty, "");
        var o = Online.Host(s, "Test", 0); s.Online = o; s.Update(dt, default, false); check("none of it online", s.PlaceHere() == null && !s.Duty, ""); s.Online = null; o.Dispose();
    }
    /// Has a computer do the job: driving after cars, and getting out and running for people.
    static string Work(Sim s, float most)
    {
        var me = new Driver(s.Car!); float plan = 0, t = 0; int step = 0; for (; s.Job is { } a && t < most; t += dt)
        {
            if (a.Step != step) { step = a.Step; plan = 0; } var aim = s.Aim() ?? s.Focus; float d = Vector2.Distance(s.Focus, aim); if (s.Car == null) { if (a.Now.What != Do.Nab) { var nv = new Vehicle(Models.Spec(CarKind.Police), s.Pos, 0, new(1)); nv.Snap(s.Map); s.Enter(nv); s.ResetCar(); me = new(s.Car!); } else { s.LookYaw = M.Yaw(aim - s.Pos); s.Update(dt, new() { Move = new(0, 1), Run = true }, false); if (d > 45) { var nv = new Vehicle(Models.Spec(CarKind.Police), s.Pos, 0, new(1)); nv.Snap(s.Map); s.Enter(nv); s.ResetCar(); me = new(s.Car!); plan = 0; } continue; } }
            s.Car!.Hp = MathF.Max(s.Car.Hp, 40); if (a.Now.What == Do.Nab && d < 24) { if (s.Car.Speed < 3.5f) { s.Exit(); continue; } s.Update(dt, new() { Move = new(0, -1) }, false); continue; }
            Vector2? straight = null; me.Top = 27; if ((plan -= dt) <= 0) { plan = a.Now.What == Do.Go ? 4 : .8f; if (s.Roads.Go(s.Focus, aim, s.Car.F) is { } w) me.Follow(w); } if (a.Now.What == Do.Go) { if (d < 28) me.Top = 7; if (d < 14) straight = aim; } else if (a.Now.What == Do.Collect) { if (d < 26) { straight = aim; me.Top = 11; } } else { me.Top = 36; me.Skill = 1.25f; if (d < 24 && a.Target != null) straight = aim + a.Target.Vel * .25f; }
            var (th, st) = me.Think(dt, straight, s.Traffic.Cars.Select(q => q.V).Where(q => Vector2.Distance(q.Pos, s.Focus) < 50)); if (me.Idle > 9) { s.ResetCar(); me = new(s.Car); plan = 0; } s.Update(dt, new() { Move = new(st, th), Boost = d > 30 && a.Now.What == Do.Stop }, false);
        }
        return s.Job == null ? $"{t:0} s" + (s.Passed is null or { t: > 1 } ? ", " + s.Toast : "") : $"unfinished after {t:0} s";
    }
}

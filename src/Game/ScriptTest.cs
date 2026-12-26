using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Modules and scripts: order, isolation, reloading, mistakes and the examples that ship with the game.
static class ScriptTest
{
    sealed class Probe(string n, int o, List<string> log, bool bad = false) : Module { public int Tidied; public override string Name => n; public override int Order => o; public override void Update(float dt) { log.Add(n); if (bad) throw new InvalidOperationException("on purpose"); } protected override void Cleanup() => Tidied++; }
    public static void Run(Action<string, bool, string> check, Sim s)
    {
        var log = new List<string>(); var h = new ModuleHost(); var bad = new Probe("b", 2, log, true) { Source = "test" }; h.Add(new Probe("c", 3, log)); h.Add(bad); h.Add(new Probe("a", 1, log)); h.Update(.1f); h.Update(.1f);
        check("modules run in order", string.Concat(log) == "abcac", string.Concat(log)); check("a fault stops only its module", !bad.Enabled && bad.Error!.StartsWith("on purpose") && bad.Tidied == 1, bad.Error ?? "no error");
        int own = s.Modules.All.Count; check("built-in systems", own == 36 && own == s.Modules.All.Select(m => m.Name).Distinct().Count() && s.Modules.All.All(m => m.Enabled), string.Join(", ", s.Modules.All.Select(m => m.Name)));
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bostin-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); var f = System.IO.Path.Combine(dir, "Count.cs"); int stamp = 0; void Write(string src, string? at = null) { File.WriteAllText(at ?? f, src); File.SetLastWriteTimeUtc(at ?? f, new DateTime(2030, 1, 1).AddSeconds(stamp++)); }
        try
        {
            var g = s.Modules; string? err = null; var sc = new Scripts(dir, g, typeof(App).Assembly, "ColleyGate.Game"); sc.Changed += (_, e) => err = e; void Load() => sc.LoadAll(); void Tick(int n = 1) { for (int i = 0; i < n; i++) s.Update(1 / 60f, new(), false); } string V(int add, string extra = "") => $"public class Count : Script {{ int n; public override void Start() {{ On<Drifted>(d => Pay((int)d.Points)); }} public override void Update(float dt) {{ n += {add}; Save(\"n\", n); {extra} }} public override void Keep(Dictionary<string, object> m) => m[\"n\"] = n; public override void Recall(Dictionary<string, object> m) => n = (int)m[\"n\"]; }}";
            var sw = System.Diagnostics.Stopwatch.StartNew(); Write(V(1)); Write("this is not code", System.IO.Path.Combine(dir, "_Skip.cs")); Load(); long ms = sw.ElapsedMilliseconds; Tick(5); check("a script loads and runs", g.Find("Count") is { Enabled: true } && g.Saved.GetValueOrDefault("Count.n") == 5, $"{g.Saved.GetValueOrDefault("Count.n")} updates, compiled in {ms} ms {err}");
            int cash = s.Cash; s.Modules.Raise(new Drifted(40)); Tick(); check("events reach scripts", s.Cash == cash + 40, $"£{s.Cash - cash}");
            Write(V(100)); Load(); Tick(); check("saving swaps it and keeps its values", g.Saved["Count.n"] == 106 && g.All.Count(m => m.Name == "Count") == 1, $"{g.Saved["Count.n"]}"); cash = s.Cash; s.Modules.Raise(new Drifted(7)); Tick(); check("old version stops listening", s.Cash == cash + 7, $"£{s.Cash - cash}");
            Write("public class Count : Script\n{\n    int n = \"no\";\n}"); Load(); float was = g.Saved["Count.n"]; Tick(); check("a mistake is reported and the last good version stays", err != null && err.StartsWith("line 3:") && g.Saved["Count.n"] == was + 100 && sc.Errors.Count() == 1, err ?? "no error");
            Write(V(1, "\nif (n > 0) throw new Exception(\"boom\");")); Load(); Tick(3); var c = g.Find("Count")!; check("a crash is contained", !c.Enabled && c.Error == "boom (Count.cs line 2)" && g.All.Count(m => m.Enabled) == own, c.Error ?? "no error"); Write(V(1)); Load(); Tick(); check("fixing it brings it back", g.Find("Count") is { Enabled: true, Error: null }, "");
            g.Switch(g.Find("Count")!, false); Write(V(2)); Load(); check("switched off stays off after a save", g.Find("Count") is { Enabled: false }, "");
            int parked = s.Parked.Count, folk = s.People.All.Count; Write("public class Maker : Script { public override void Start() { AddCar(CarKind.Bus, RandomRoad().at); AddCar(CarKind.Mini, RandomRoad().at); AddPerson(Player, Vector2.UnitX); if (Shop(\"Dusty Pixel\") == null || Street(Player) == \"\" || !Spend(0) || Spend(99999999)) throw new Exception(\"lookup\"); Weather(\"rain\"); Hour = 25; } }", System.IO.Path.Combine(dir, "Maker.cs")); Load(); var mk = g.Find("Maker")!; bool made = mk.Error == null && s.Parked.Count == parked + 2 && s.People.All.Count == folk + 1 && s.Weather == 2 && MathF.Abs(s.Sky.Hour - 1) < .01f; File.Delete(System.IO.Path.Combine(dir, "Maker.cs")); Load(); check("things a script adds go when it does", made && g.Find("Maker") == null && s.Parked.Count == parked && s.People.All.Count == folk, $"made {made} {mk.Error}, {s.Parked.Count - parked} cars left");
            File.Delete(f); Load(); s.Modules.IsOnline = false; check("deleting the file removes it", g.All.Count == own, $"{g.All.Count} modules");
        }
        finally { foreach (var x in Directory.GetFiles(dir)) File.Delete(x); Directory.Delete(dir); }
        // the ones that ship
        var ship = System.IO.Path.Combine(s.Project.Root, "scripts"); var tmp = Directory.CreateTempSubdirectory("bostin-").FullName; try
        {
            foreach (var x in Directory.GetFiles(ship, "*.cs")) File.Copy(x, System.IO.Path.Combine(tmp, System.IO.Path.GetFileName(x).TrimStart('_'))); foreach (var x in Directory.GetFiles(tmp, "Stunt*.cs")) File.WriteAllText(x, "using Phyrexian;\n" + File.ReadAllText(x)); /* the engine's old name, as in scripts written before 0.19 */ var sc = new Scripts(tmp, s.Modules, typeof(App).Assembly, "ColleyGate.Game"); sc.LoadAll(); for (int i = 0; i < 120; i++) { s.Update(1 / 60f, new(), false); s.Modules.Draw(); } int n = Directory.GetFiles(tmp).Length; check("the examples run", !sc.Errors.Any() && s.Modules.All.Count == own + n && s.Modules.All.All(m => m.Error == null), $"{n} scripts {string.Join("; ", sc.Errors.Select(e => e.file + " " + e.error))}");
            var car = s.ParkedNear(s.Pos).First(v => !v.Wreck); s.Enter(car); int cash = s.Cash; car.Y += 6; car.Vy = 4; car.Vel = car.F * 12; for (int i = 0; i < 240; i++) s.Update(1 / 60f, new(), false); check("stunt jumps pay", s.Cash > cash && s.Modules.Saved.GetValueOrDefault("StuntJumps.best") > 5, $"£{s.Cash - cash}, {s.Modules.Saved.GetValueOrDefault("StuntJumps.best"):0} m");
            foreach (var n2 in new[] { "Police", "Races", "Traffic and people" }) s.Modules.Switch(s.Modules.Find(n2)!, false); s.Offend(2); for (int i = 0; i < 60; i++) s.Update(1 / 60f, new(), false); check("systems can be switched off", s.Traffic.Cars.Count == 0 && s.People.All.Count == 0 && s.Police.Cars.Count == 0, "");
        }
        finally { foreach (var x in Directory.GetFiles(tmp)) File.Delete(x); Directory.Delete(tmp); }
    }
}

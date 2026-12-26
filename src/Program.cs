using System.Globalization;
using ColleyGate.Game;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; // tidy memory up alongside the game instead of stopping it
try
{
    if (args.Contains("--selftest")) return SelfTest.Run(new[] { "engine", "town", "inside", "walk", "reach", "action", "empire", "turf", "extras", "more", "pad", "race", "jobs", "tales", "scripts", "update" }.FirstOrDefault(x => args.Contains("--" + x)));
    if (args.Contains("--achievements")) { foreach (var f in Sim.AllFeats) Console.WriteLine($"{Steam.Id(f.Name)}\t{f.Name}\t{f.How}"); return 0; }
    if (args.Contains("--update")) return Updates.Run(args);
    if (args.Contains("--editor")) return EditorMain.Run(args);
    bool shot = args.Contains("--shot"), bench = args.Contains("--bench"); int w = 1600, h = 900; int i = Array.IndexOf(args, "--size"); if (i >= 0) { var q = args[i + 1].Split('x'); w = int.Parse(q[0]); h = int.Parse(q[1]); }
    var app = new App(w, h, shot || bench && args.Contains("--offscreen"), Array.IndexOf(args, "--content") is var ci and >= 0 && ci + 1 < args.Length ? args[ci + 1] : null); if (bench) return app.Bench(args, w, h, args.Contains("--offscreen")); if (shot) app.Shot(args, w, h); else { app.Run(args); while (app.Again) { app = new App(w, h, false, args.SkipWhile(x => x != "--content").Skip(1).FirstOrDefault(), true); app.Run(args); } } return 0;
}
catch (Exception e)
{
    // a windowed app has no console: leave a readable trace next to the settings file
    var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ColleyGate"); Directory.CreateDirectory(dir); var f = System.IO.Path.Combine(dir, "crash.log"); File.WriteAllText(f, e.ToString()); Console.Error.WriteLine(e);
    if (OperatingSystem.IsWindows() && !args.Contains("--shot")) Native.MessageBoxW(0, e.Message + "\n\nColley Gate needs a graphics driver with OpenGL 4.5. Details: " + f, "Colley Gate", 0x10); return 1;
}
static class Native { [System.Runtime.InteropServices.DllImport("user32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern int MessageBoxW(nint h, string t, string c, uint f); }

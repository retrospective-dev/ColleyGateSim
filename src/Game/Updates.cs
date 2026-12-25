using System.Net;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using Bostin;
namespace ColleyGate.Game;

public static class Updates
{
    public const string Address = "https://raw.githubusercontent.com/retrospective-dev/ColleyGateSim/dexter/windows/";
    public static string Version => typeof(Updates).Assembly.GetName().Version!.ToString(3);
    /// Another address is only for trying it out, and only on this computer.
    static string From(string[] a) { int i = Array.IndexOf(a, "--update-from"); if (i < 0 || i + 1 >= a.Length) return Address; return new Uri(a[i + 1]).IsLoopback ? a[i + 1] : Address; }
    public static Updater? Make(string[] a) { if (Steam.Here()) return null; var u = new Updater(AppContext.BaseDirectory, From(a)); return u.Able ? u : null; }
    /// --update: check, install and leave, without opening the game.
    public static int Run(string[] a)
    {
        if (Make(a) is not { } u) { Console.WriteLine("This copy wasn't installed from a release"); return 1; } u.Start(); u.Wait(); if (u.Now == Updater.Stage.Ready) u.Install();
        Console.WriteLine(u.Now switch { Updater.Stage.Done => $"Updated to {u.Installed}, {u.Fetched} files", Updater.Stage.Latest => $"{u.Installed} is the latest", _ => u.Trouble }); bool ok = u.Now != Updater.Stage.Failed; u.Stop(); return ok ? 0 : 1;
    }

    // ---- checks
    static string Sum(byte[] b) => Convert.ToHexStringLower(SHA256.HashData(b));
    public static void Test(Action<string, bool, string> check)
    {
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bostin-update-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); int port; using (var t = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0)) { t.Start(); port = ((IPEndPoint)t.LocalEndpoint).Port; }
        var served = new Dictionary<string, byte[]>(); var web = new HttpListener(); web.Prefixes.Add($"http://127.0.0.1:{port}/"); web.Start(); int asked = 0;
        var loop = Task.Run(() => { while (true) { HttpListenerContext c; try { c = web.GetContext(); } catch { return; } asked++; var p = Uri.UnescapeDataString(c.Request.Url!.AbsolutePath)[1..]; if (served.TryGetValue(p, out var b)) { c.Response.ContentLength64 = b.Length; c.Response.OutputStream.Write(b); } else c.Response.StatusCode = 404; c.Response.Close(); } });
        byte[] T(string s) => Encoding.UTF8.GetBytes(s); byte[] ListOf(string v, Dictionary<string, byte[]> f) => JsonSerializer.SerializeToUtf8Bytes(new Updater.Manifest(v, "game.exe", [.. f.Select(q => new Updater.Item(q.Key, q.Value.Length, Sum(q.Value)))]));
        var one = new Dictionary<string, byte[]> { ["game.exe"] = T("game one"), ["read me.txt"] = T("same"), ["content/world.json"] = T("world one"), ["content/scripts/a.cs"] = T("a one"), ["content/scripts/b.cs"] = T("b one"), ["content/scripts/gone.cs"] = T("gone"), ["content/scripts/off.cs"] = T("off one") };
        var two = new Dictionary<string, byte[]> { ["game.exe"] = T("game two, longer"), ["read me.txt"] = T("same"), ["content/world.json"] = T("world two"), ["content/scripts/a.cs"] = T("a two"), ["content/scripts/b.cs"] = T("b two"), ["content/scripts/off.cs"] = T("off two"), ["content/models/new one.glb"] = T("model") };
        int n = 0; string Install(string v = "1.0.0") { var r = System.IO.Path.Combine(dir, "i" + n++); foreach (var (p, b) in one) { var f = System.IO.Path.Combine(r, p); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(f)!); File.WriteAllBytes(f, b); } File.WriteAllBytes(System.IO.Path.Combine(r, Updater.List), ListOf(v, one)); return r; }
        void Serve(string v, Dictionary<string, byte[]> f) { served.Clear(); foreach (var (p, b) in f) served[p] = b; served[Updater.List] = ListOf(v, f); } string At(string r, string p) => File.Exists(System.IO.Path.Combine(r, p)) ? File.ReadAllText(System.IO.Path.Combine(r, p)) : "none"; Updater Go(string r) { var u = new Updater(r, $"http://127.0.0.1:{port}/") { Pause = 20 }; u.Start(); u.Wait(); return u; }
        string All(string r) => string.Join("|", one.Keys.Select(k => At(r, k)));
        try
        {
            Serve("1.1.0", two); var r = Install(); File.WriteAllText(System.IO.Path.Combine(r, "content/world.json"), "my town"); File.Delete(System.IO.Path.Combine(r, "content/scripts/off.cs")); File.WriteAllText(System.IO.Path.Combine(r, "content/scripts/mine.cs"), "mine"); asked = 0; var u = Go(r); bool waits = u.Now == Updater.Stage.Ready && At(r, "game.exe") == "game one"; int gets = asked; File.WriteAllText(System.IO.Path.Combine(r, "content/scripts/b.cs"), "b edited late"); bool done = u.Install();
            check("update goes in", waits && done && At(r, "game.exe") == "game two, longer" && At(r, "content/scripts/a.cs") == "a two" && At(r, "content/models/new one.glb") == "model" && At(r, "content/scripts/gone.cs") == "none", $"{u.Fetched} files fetched, nothing touched until it was installed. {u.Trouble}"); check("only what changed is fetched", gets == 5, $"{gets} requests");
            check("your own files are kept", At(r, "content/world.json") == "my town" && At(r, "content/scripts/off.cs") == "none" && At(r, "content/scripts/mine.cs") == "mine" && At(r, "content/scripts/b.cs") == "b edited late", "edited, removed and added"); u.Stop(); var again = Go(r); check("then it is the latest", again.Now == Updater.Stage.Latest && again.Installed == "1.1.0" && !Directory.Exists(System.IO.Path.Combine(r, "update/old")), ""); again.Stop();
            r = Install("1.2.0"); u = Go(r); check("never goes backwards", u.Now == Updater.Stage.Latest, ""); u.Stop();
            r = Install(); var was = All(r); served["content/scripts/a.cs"] = T("a bad"); u = Go(r); check("a file that doesn't match is refused", u.Now == Updater.Stage.Failed && !u.Install() && All(r) == was, u.Trouble); u.Stop(); Serve("1.1.0", two); served.Remove("game.exe"); r = Install(); u = Go(r); check("a broken download changes nothing", u.Now == Updater.Stage.Failed && All(r) == was, u.Trouble); u.Stop();
            served.Clear(); u = Go(r); check("a missing list is not called up to date", u.Now == Updater.Stage.Failed && All(r) == was, u.Trouble); u.Stop(); Serve("1.1.0", two); served.Remove("game.exe"); var late = new Updater(r, $"http://127.0.0.1:{port}/") { Pause = 300 }; late.Start(); Thread.Sleep(150); served["game.exe"] = two["game.exe"]; late.Wait(); check("a dropped download is tried again", late.Now == Updater.Stage.Ready, late.Trouble); late.Stop(); string let = ""; foreach (var bad in new[] { "../out.txt", "content/../../out.txt", "/out.txt", "C:/out.txt", "content\\out.txt", "update/new/x", "update.json" }) { Serve("1.1.0", new(two) { [bad] = T("x") }); u = Go(r); if (u.Now != Updater.Stage.Failed) let += " " + bad; u.Stop(); } check("stays inside its folder", let == "" && All(r) == was && !File.Exists(System.IO.Path.Combine(dir, "out.txt")), let == "" ? "seven bad paths refused" : let); served[Updater.List] = T("<html>"); u = Go(r); check("nonsense is ignored", u.Now == Updater.Stage.Failed && All(r) == was, u.Trouble); u.Stop();
            Serve("1.1.0", two); r = Install(); was = All(r); u = Go(r); Directory.CreateDirectory(System.IO.Path.Combine(r, "content/models/new one.glb")); bool no = u.Install(); check("a failed swap is put back", !no && All(r) == was && new Updater(r, "https://example.invalid").Installed == "1.0.0", u.Trouble); u.Stop(); bool plain = false; try { _ = new Updater(r, "http://example.invalid"); } catch (ArgumentException) { plain = true; } check("https only", plain, "");
            Serve("1.1.0", two); r = Install(); var a = Go(r); var b2 = Go(r); check("two copies don't clash", a.Now == Updater.Stage.Ready && b2.Now == Updater.Stage.Failed, b2.Trouble); a.Stop(); b2.Stop();
        }
        finally { web.Stop(); web.Close(); Directory.Delete(dir, true); }
    }
}

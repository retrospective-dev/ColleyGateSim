using System.Security.Cryptography;
using System.Text.Json;
namespace Bostin;

/// Keeps an installed game up to date. Every build carries update.json, a list of its files with their SHA-256. A newer list at
/// the address is fetched in the background, changed files are downloaded beside the game and checked, and they are swapped in
/// when the game closes. Files under content/ that the player has edited or removed are left as they are.
public sealed class Updater
{
    public sealed record Item(string Path, long Size, string Sha256);
    public sealed record Manifest(string Version, string Exe, Item[] Files);
    public enum Stage { Off, Checking, Latest, Loading, Ready, Failed, Done }
    public const string List = "update.json"; const long Biggest = 400L << 20;
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    readonly string root, staging; readonly Uri from; readonly CancellationTokenSource stop = new(); FileStream? hold; Manifest? mine, next; Task? work;
    public volatile Stage Now; public string Trouble = "", Found = ""; long got, all; readonly List<Item> fetch = new(); readonly List<string> drop = new();
    public float Progress => all > 0 ? Math.Clamp((float)Interlocked.Read(ref got) / all, 0, 1) : 0; public string Installed => mine?.Version ?? ""; public int Fetched => fetch.Count;

    public Updater(string root, string address)
    {
        this.root = System.IO.Path.GetFullPath(root); staging = System.IO.Path.Combine(this.root, "update"); from = new Uri(address.EndsWith('/') ? address : address + "/");
        if (from.Scheme != "https" && !from.IsLoopback) throw new ArgumentException("Updates have to come over https"); mine = Read(System.IO.Path.Combine(this.root, List));
    }
    /// A build without its list was not installed from a release, so there is nothing to compare it with.
    public bool Able => mine != null;
    static Manifest? Read(string f) { try { return Parse(File.ReadAllText(f)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return null; } }
    static Manifest Parse(string s)
    {
        var m = JsonSerializer.Deserialize<Manifest>(s, Json); if (m is not { Version: not null, Exe: not null, Files: not null } || !Version.TryParse(m.Version, out _)) throw new InvalidDataException("The update list can't be read"); long sum = 0; var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in m.Files) { if (f is not { Path: not null, Sha256.Length: 64 } || f.Size < 0 || !Safe(f.Path) || !seen.Add(f.Path) || (sum += f.Size) > Biggest) throw new InvalidDataException("The update list has something in it that doesn't belong"); }
        if (!seen.Contains(m.Exe)) throw new InvalidDataException("The update list has no game in it"); return m;
    }
    /// Only plain relative paths, and never the updater's own files.
    static bool Safe(string p) { var q = p.Split('/'); return p.Length is > 0 and < 200 && p.All(c => char.IsAsciiLetterOrDigit(c) || " ._-/".Contains(c)) && q.All(s => s.Length > 0 && s.Trim() == s && !s.EndsWith('.') && !s.StartsWith("..")) && !q[0].Equals("update", StringComparison.OrdinalIgnoreCase) && !p.Equals(List, StringComparison.OrdinalIgnoreCase); }
    string At(string p) => System.IO.Path.Combine(root, p.Replace('/', System.IO.Path.DirectorySeparatorChar)); string Staged(string p) => System.IO.Path.Combine(staging, "new", p.Replace('/', System.IO.Path.DirectorySeparatorChar)); string Old(string p) => System.IO.Path.Combine(staging, "old", p.Replace('/', System.IO.Path.DirectorySeparatorChar));
    static string? Hash(string f) { if (!File.Exists(f)) return null; using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); return Convert.ToHexStringLower(SHA256.HashData(s)); }
    static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public void Start() { if (!Able || work is { IsCompleted: false } || Now is Stage.Ready or Stage.Done) return; Trouble = ""; Now = Stage.Checking; work = Task.Run(async () => { for (int go = 1; ; go++) { await Work(); if (!(Now == Stage.Failed && away) || go == Tries || stop.IsCancellationRequested) return; await Task.Delay(Pause * go); if (stop.IsCancellationRequested) return; Now = Stage.Checking; } }); }
    /// A connection that drops is tried again before giving up. What was already fetched is kept.
    public int Tries = 3, Pause = 2500; bool away;
    public void Wait() => work?.Wait();
    async Task Work()
    {
        away = false; try
        {
            using var web = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; Manifest m;
            using (var quick = CancellationTokenSource.CreateLinkedTokenSource(stop.Token)) { quick.CancelAfter(20000); using var r = await web.GetAsync(new Uri(from, List), HttpCompletionOption.ResponseHeadersRead, quick.Token); if (r.StatusCode == System.Net.HttpStatusCode.NotFound) { Fail("There's no update list at the usual address"); return; } r.EnsureSuccessStatusCode(); var ms = new MemoryStream(); await Copy(await r.Content.ReadAsStreamAsync(quick.Token), ms, 1 << 20, quick.Token, null); m = Parse(System.Text.Encoding.UTF8.GetString(ms.ToArray())); }
            if (Version.Parse(m.Version) <= Version.Parse(mine!.Version)) { Tidy(); Now = Stage.Latest; return; }
            Found = m.Version; Directory.CreateDirectory(staging); try { hold = new FileStream(System.IO.Path.Combine(staging, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch (IOException) { Fail("Another copy of the game is updating"); return; } Tidy();
            var had = mine.Files.ToDictionary(f => f.Path, f => f.Sha256, StringComparer.OrdinalIgnoreCase); fetch.Clear(); drop.Clear();
            foreach (var f in m.Files) { var h = Hash(At(f.Path)); if (Same(h, f.Sha256)) continue; if (Yours(f.Path, h, had)) continue; fetch.Add(f); }
            var kept = m.Files.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase); foreach (var (p, h) in had) if (!kept.Contains(p) && Same(Hash(At(p)), h)) drop.Add(p);
            all = fetch.Sum(f => f.Size); got = 0; Now = Stage.Loading;
            foreach (var f in fetch)
            {
                var to = Staged(f.Path); if (Same(Hash(to), f.Sha256)) { Interlocked.Add(ref got, f.Size); continue; } Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to)!); string part = to + ".part";
                using (var r = await web.GetAsync(new Uri(from, string.Join('/', f.Path.Split('/').Select(Uri.EscapeDataString))), HttpCompletionOption.ResponseHeadersRead, stop.Token)) { r.EnsureSuccessStatusCode(); using var file = File.Create(part); await Copy(await r.Content.ReadAsStreamAsync(stop.Token), file, f.Size, stop.Token, n => Interlocked.Add(ref got, n)); }
                if (!Same(Hash(part), f.Sha256)) { File.Delete(part); throw new InvalidDataException("A downloaded file didn't match its fingerprint"); } File.Move(part, to, true);
            }
            next = m; Now = Stage.Ready;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException or InvalidDataException or JsonException or NotSupportedException) { away = e is HttpRequestException or OperationCanceledException; Fail(away ? "Couldn't reach the update server" : e is UnauthorizedAccessException ? "This folder can't be written to" : e is JsonException ? "The update list can't be read" : e.Message); }
    }
    void Fail(string why) { Trouble = why; hold?.Dispose(); hold = null; Now = Stage.Failed; }
    static async Task Copy(Stream a, Stream b, long most, CancellationToken stop, Action<int>? tell)
    { // a server that stops talking for half a minute is given up on
        var buf = new byte[1 << 16]; long n = 0; while (true) { using var idle = CancellationTokenSource.CreateLinkedTokenSource(stop); idle.CancelAfter(30000); int k = await a.ReadAsync(buf, idle.Token); if (k == 0) return; if ((n += k) > most) throw new InvalidDataException("A download was bigger than it should be"); await b.WriteAsync(buf.AsMemory(0, k), idle.Token); tell?.Invoke(k); }
    }
    /// Something in content/ that no longer matches what was installed belongs to the player.
    static bool Yours(string p, string? now, Dictionary<string, string> had) => p.StartsWith("content/", StringComparison.OrdinalIgnoreCase) && (had.TryGetValue(p, out var was) ? !Same(now, was) : now != null);
    /// Last time's files, which could not be removed while they were running.
    void Tidy() { var old = System.IO.Path.Combine(staging, "old"); for (int i = 0; i < 20 && Directory.Exists(old); i++) try { Directory.Delete(old, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (stop.IsCancellationRequested) return; Thread.Sleep(250); } }

    /// Swaps the new files in, or puts everything back if any of them won't go. A running program can be moved aside but not overwritten.
    public bool Install()
    {
        if (Now != Stage.Ready || next is not { } m) return false; var undo = new Stack<Action>();
        void Swap(string p, bool put)
        {
            string at = At(p), old = Old(p); if (File.Exists(at)) { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(old)!); File.Move(at, old, true); undo.Push(() => File.Move(old, at, true)); }
            if (put) { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(at)!); string src = Staged(p); File.Move(src, at); undo.Push(() => File.Move(at, src, true)); }
        }
        try
        {
            var had = mine!.Files.ToDictionary(f => f.Path, f => f.Sha256, StringComparer.OrdinalIgnoreCase); foreach (var f in fetch) if (!Same(Hash(Staged(f.Path)), f.Sha256)) throw new InvalidDataException("A downloaded file has changed since it was checked");
            foreach (var p in drop) if (Same(Hash(At(p)), had[p])) Swap(p, false); foreach (var f in fetch.OrderBy(f => f.Path == m.Exe)) if (!Yours(f.Path, Hash(At(f.Path)), had)) Swap(f.Path, true); // looked at again, in case it was edited while the game ran
            string list = System.IO.Path.Combine(root, List), tmp = System.IO.Path.Combine(staging, List); File.WriteAllText(tmp, JsonSerializer.Serialize(m)); File.Move(tmp, list, true); mine = m; Now = Stage.Done;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { while (undo.Count > 0) try { undo.Pop()(); } catch (Exception q) when (q is IOException or UnauthorizedAccessException) { } Fail("Couldn't put the update in: " + e.Message); return false; }
        hold?.Dispose(); hold = null; try { Directory.Delete(System.IO.Path.Combine(staging, "new"), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return true;
    }
    public void Launch() { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(At(mine!.Exe)) { UseShellExecute = false, WorkingDirectory = root }); } catch (System.ComponentModel.Win32Exception) { } }
    public void Stop() { stop.Cancel(); try { work?.Wait(4000); } catch (AggregateException) { } hold?.Dispose(); hold = null; }
}

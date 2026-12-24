using System.Runtime.InteropServices;
using System.Text;
namespace ColleyGate.Game;

/// Achievements on Steam. Does nothing at all unless Valve's library sits beside the game, which it only does in a Steam build.
public sealed class Steam : IDisposable
{
    static string Lib => OperatingSystem.IsWindows() ? "steam_api64.dll" : OperatingSystem.IsMacOS() ? "libsteam_api.dylib" : "libsteam_api.so";
    /// A Steam copy is kept up to date by Steam, so the game's own updater stays out of the way.
    public static bool Here(string? dir = null) => File.Exists(System.IO.Path.Combine(dir ?? AppContext.BaseDirectory, Lib));
    /// The name to type into Steam's achievement page: letters and digits, with underscores between words.
    public static string Id(string name) { var b = new StringBuilder(); foreach (char c in name.ToUpperInvariant()) if (char.IsAsciiLetterOrDigit(c)) b.Append(c); else if (c is ' ' or '-' && b.Length > 0 && b[^1] != '_') b.Append('_'); return b.ToString().Trim('_'); }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Init(byte[] error); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Plain(); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nint Get(); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool Grant(nint self, [MarshalAs(UnmanagedType.LPUTF8Str)] string id); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool Send(nint self);
    readonly nint lib, stats; readonly Plain run, shut; readonly Grant grant; readonly Send send; readonly HashSet<string> done = new(); float retry; bool unsent;
    Steam(nint l) { lib = l; T F<T>(string n) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(l, n)); var e = new byte[1024]; int r = F<Init>("SteamAPI_InitFlat")(e); if (r != 0) throw new InvalidOperationException(Encoding.UTF8.GetString(e, 0, Math.Max(0, Array.IndexOf(e, (byte)0)))); shut = F<Plain>("SteamAPI_Shutdown"); run = F<Plain>("SteamAPI_RunCallbacks"); grant = F<Grant>("SteamAPI_ISteamUserStats_SetAchievement"); send = F<Send>("SteamAPI_ISteamUserStats_StoreStats"); foreach (string v in new[] { "v013", "v012" }) if (NativeLibrary.TryGetExport(l, "SteamAPI_SteamUserStats_" + v, out nint g)) { stats = Marshal.GetDelegateForFunctionPointer<Get>(g)(); break; } if (stats == 0) { shut(); throw new InvalidOperationException("No achievements in this version of Steam's library"); } }
    /// Null when this isn't a Steam copy, or Steam isn't running. The game plays on without it.
    public static Steam? Start(string? dir = null)
    {
        if (!Here(dir) || !NativeLibrary.TryLoad(System.IO.Path.Combine(dir ?? AppContext.BaseDirectory, Lib), out nint l)) return null; try { return new(l); } catch (Exception e) when (e is InvalidOperationException or EntryPointNotFoundException) { Console.Error.WriteLine("Steam: " + e.Message); return null; }
    }
    /// Once a frame. Anything earned before, or while Steam was away, goes up too.
    public void Sync(IEnumerable<string> feats, float dt)
    {
        run(); if ((retry -= dt) > 0) return; foreach (var f in feats) if (!done.Contains(f)) { if (grant(stats, Id(f))) { done.Add(f); unsent = true; } else retry = 20; } if (unsent) { if (send(stats)) unsent = false; else retry = 20; }
    }
    public void Dispose() => shut();
}

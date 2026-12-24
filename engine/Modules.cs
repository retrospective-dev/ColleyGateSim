using System.Diagnostics;
namespace Phyrexian;

/// One self-contained piece of a game: a built-in system or a script. Override only what it needs.
public abstract class Module
{
    /// Shown in the module list.
    public virtual string Name => GetType().Name;
    /// Lower runs first. Built-in systems use 100, 200 and so on, which leaves room between them.
    public virtual int Order => 5000;
    /// Runs in multiplayer too. Leave off anything that changes the world, or players will disagree about it.
    public virtual bool Online => false;
    public bool Enabled { get; internal set; } = true; public string? Error { get; internal set; } public string Source { get; set; } = "built in"; public double Ms { get; internal set; } public ModuleHost Host { get; internal set; } = null!;
    /// Once, when it is added, switched on or reloaded.
    public virtual void Start() { }
    /// Every frame while the game is running.
    public virtual void Update(float dt) { }
    /// Every frame, to put things in the 3D view.
    public virtual void Draw() { }
    /// Every frame, on top of the picture.
    public virtual void Hud(Ui ui) { }
    /// The use key was pressed. Return true if it was dealt with, and nothing else will react to it.
    public virtual bool Use() => false;
    /// When it is switched off, reloaded or the game closes.
    public virtual void Stop() { }
    /// Values to carry over when a script is reloaded.
    public virtual void Keep(Dictionary<string, object> memory) { }
    public virtual void Recall(Dictionary<string, object> memory) { }
    /// Listen for something happening. Forgotten by itself when the module stops.
    /// False for the parts a game cannot run without.
    public virtual bool Optional => true;
    /// Tidies up whatever the module left behind, however it stopped.
    protected internal virtual void Cleanup() { }
    protected void On<T>(Action<T> hear) => Host.Listen(this, hear);
    protected void Raise<T>(T what) where T : notnull => Host.Raise(what);
}

/// A system written as one function.
public sealed class Routine(string name, int order, Action<float> run, Action? off = null) : Module { public override string Name => name; public override bool Optional => off != null; protected internal override void Cleanup() => off?.Invoke(); public override int Order => order; public override bool Online => true; public override void Update(float dt) => run(dt); }

/// Runs modules in order. One that throws is switched off and says why; the rest carry on.
public class ModuleHost
{
    /// Names of modules to leave switched off when they are added.
    public readonly HashSet<string> Off = new(); readonly Queue<Action> post = new();
    /// For tests: a fault in a built-in module is thrown, not just reported.
    public static bool Strict;
    readonly List<Module> all = new(); readonly Dictionary<Type, List<(Module who, Delegate what)>> ears = new(); Module[] order = []; public bool IsOnline; public event Action<Module>? Failed;
    public IReadOnlyList<Module> All => order;
    public T? Get<T>() where T : Module => all.OfType<T>().FirstOrDefault();
    public Module? Find(string name) => all.Find(m => m.Name == name);
    void Sort() => order = [.. all.OrderBy(m => m.Order)];
    public T Add<T>(T m, Dictionary<string, object>? memory = null) where T : Module { m.Host = this; all.Add(m); Sort(); if (Off.Contains(m.Name)) m.Enabled = false; if (memory != null) Try(m, () => m.Recall(memory)); if (m.Enabled) Try(m, m.Start); return m; }
    public void Remove(Module m) { if (!all.Contains(m)) return; Halt(m); all.Remove(m); Sort(); }
    public void Switch(Module m, bool on) { if (on == m.Enabled) return; if (on) { m.Error = null; m.Enabled = true; Try(m, m.Start); } else { Halt(m); m.Enabled = false; } }
    void Halt(Module m) { if (m.Enabled) { Try(m, m.Stop); Tidy(m); } foreach (var l in ears.Values) l.RemoveAll(x => x.who == m); }
    internal void Listen<T>(Module who, Action<T> hear) { if (!ears.TryGetValue(typeof(T), out var l)) ears[typeof(T)] = l = new(); l.Add((who, hear)); }
    static void Tidy(Module m) { try { m.Cleanup(); } catch (Exception e) { m.Error ??= e.Message; } }
    /// Tells everyone listening, at the start of the next update, so that a listener can safely change anything.
    public void Raise<T>(T what) where T : notnull { if (ears.ContainsKey(typeof(T)) && post.Count < 1000) post.Enqueue(() => Tell(what)); }
    void Tell<T>(T what) where T : notnull { if (!ears.TryGetValue(typeof(T), out var l)) return; foreach (var (who, f) in l.ToArray()) if (Runs(who)) Try(who, () => ((Action<T>)f)(what)); }
    bool Runs(Module m) => m.Enabled && (!IsOnline || m.Online);
    void Try(Module m, Action a) { try { a(); } catch (Exception e) { Fail(m, e); } }
    void Fail(Module m, Exception e) { if (Strict && m.Source == "built in") throw new InvalidOperationException(m.Name + ": " + e.Message, e); var f = new StackTrace(e, true).GetFrames().FirstOrDefault(q => q.GetFileLineNumber() > 0); m.Error = e.Message + (f != null ? $" ({System.IO.Path.GetFileName(f.GetFileName())} line {f.GetFileLineNumber()})" : ""); foreach (var l in ears.Values) l.RemoveAll(x => x.who == m); m.Enabled = false; Tidy(m); if (m.Source == "built in") Console.Error.WriteLine(e); Failed?.Invoke(m); }
    public void Update(float dt) { for (int n = post.Count; n > 0; n--) post.Dequeue()(); foreach (var m in order) { if (!Runs(m)) continue; long t = Stopwatch.GetTimestamp(); try { m.Update(dt); } catch (Exception e) { Fail(m, e); } m.Ms += (Stopwatch.GetElapsedTime(t).TotalMilliseconds - m.Ms) * .05; } }
    public void Draw() { foreach (var m in order) if (Runs(m)) try { m.Draw(); } catch (Exception e) { Fail(m, e); } }
    public void Hud(Ui ui) { foreach (var m in order) if (Runs(m)) try { m.Hud(ui); } catch (Exception e) { Fail(m, e); } }
    public bool Use() { foreach (var m in order) if (Runs(m)) try { if (m.Use()) return true; } catch (Exception e) { Fail(m, e); } return false; }
    public void Stop() { foreach (var m in order.Reverse()) Halt(m); }
}

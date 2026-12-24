using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;
namespace Bostin;

/// Compiles every .cs file in a folder into modules, and swaps them when the files change.
/// Files starting with an underscore are left alone. Scripts are ordinary programs with full access to the computer: only run ones you trust.
public sealed class Scripts(string dir, ModuleHost host, Assembly game, params string[] usings)
{
    sealed class Live { public DateTime Stamp; public string? Error; public List<Module> Modules = new(); public AssemblyLoadContext? Home; public Task<(byte[]? dll, byte[]? pdb, string? error)>? Job; }
    readonly Dictionary<string, Live> files = new(); float wait; static List<MetadataReference>? refs; static readonly object gate = new();
    public string Folder => dir; public event Action<string, string?>? Changed;
    public IEnumerable<(string file, string error)> Errors => files.Where(f => f.Value.Error != null).Select(f => (f.Key, f.Value.Error!));
    /// Looks for changes twice a second. Compiling happens in the background; the swap happens here.
    public void Poll(float dt)
    {
        foreach (var (n, l) in files.ToArray()) if (l.Job is { IsCompleted: true } j) { l.Job = null; Finish(n, l, j.IsFaulted ? (null, null, j.Exception!.InnerException?.Message ?? "Could not compile") : j.Result); }
        if ((wait -= dt) > 0) return; wait = .5f; var now = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.cs").Where(f => !System.IO.Path.GetFileName(f).StartsWith('_')).ToArray() : [];
        foreach (var gone in files.Keys.Except(now.Select(f => System.IO.Path.GetFileName(f)!)).ToArray()) { if (files[gone].Job != null) continue; Unload(files[gone]); files.Remove(gone); Changed?.Invoke(gone + " removed", null); }
        foreach (var f in now) { var n = System.IO.Path.GetFileName(f); var t = File.GetLastWriteTimeUtc(f); if (!files.TryGetValue(n, out var l)) files[n] = l = new(); if (l.Job != null || l.Stamp == t) continue; string src; try { src = File.ReadAllText(f); } catch (IOException) { continue; } l.Stamp = t; l.Job = Task.Run(() => Compile(n, src)); }
    }
    /// Loads everything now and waits for it.
    public void LoadAll() { wait = 0; Poll(0); Task.WaitAll([.. files.Values.Where(l => l.Job != null).Select(l => (Task)l.Job!)]); wait = 1; Poll(0); }
    void Finish(string n, Live l, (byte[]? dll, byte[]? pdb, string? error) r)
    {
        if (r.dll == null) { l.Error = r.error; Changed?.Invoke(n, r.error); return; } // the last version that worked stays in
        var home = new AssemblyLoadContext(n, true); var fresh = new List<Module>(); try { var a = home.LoadFromStream(new MemoryStream(r.dll), new MemoryStream(r.pdb!)); foreach (var t in a.GetTypes()) if (t.IsSubclassOf(typeof(Module)) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null) { var m = (Module)Activator.CreateInstance(t)!; _ = (m.Name, m.Order, m.Online, m.Optional); fresh.Add(m); } if (fresh.Count == 0) throw new InvalidOperationException("There is no public class : Script in this file"); }
        catch (Exception e) { home.Unload(); l.Error = (e as TargetInvocationException)?.InnerException?.Message ?? e.Message; Changed?.Invoke(n, l.Error); return; }
        var memory = Unload(l); l.Error = null; l.Home = home; l.Modules = fresh; foreach (var m in fresh) { m.Source = n; if (memory.TryGetValue(m.GetType().FullName!, out var was)) { if (!was.on) m.Enabled = false; host.Add(m, was.kept); } else host.Add(m); } Changed?.Invoke(n, null);
    }
    Dictionary<string, (bool on, Dictionary<string, object> kept)> Unload(Live l) { var o = new Dictionary<string, (bool, Dictionary<string, object>)>(); foreach (var m in l.Modules) { var k = new Dictionary<string, object>(); try { m.Keep(k); } catch (Exception) { k.Clear(); } o[m.GetType().FullName!] = (m.Enabled || m.Error != null, k); host.Remove(m); } l.Modules = new(); l.Home?.Unload(); l.Home = null; return o; }
    (byte[]?, byte[]?, string?) Compile(string name, string src)
    {
        var opt = new CSharpParseOptions(LanguageVersion.Latest); var text = SourceText.From(src.Replace("using Phyrexian;", "using Bostin;"), System.Text.Encoding.UTF8); var head = string.Concat(new[] { "System", "System.Collections.Generic", "System.Linq", "System.Numerics", "Bostin" }.Concat(usings).Select(u => $"global using {u};"));
        var c = CSharpCompilation.Create("script_" + System.IO.Path.GetFileNameWithoutExtension(name) + "_" + Guid.NewGuid().ToString("N")[..8], [CSharpSyntaxTree.ParseText(text, opt, name), CSharpSyntaxTree.ParseText(SourceText.From(head, System.Text.Encoding.UTF8), opt, "usings")], References(), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, nullableContextOptions: NullableContextOptions.Annotations));
        using var dll = new MemoryStream(); using var pdb = new MemoryStream(); var r = c.Emit(dll, pdb, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb)); if (r.Success) return (dll.ToArray(), pdb.ToArray(), null);
        var e = r.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).OrderBy(d => d.Location.SourceSpan.Start).ToList(); return (null, null, string.Join("\n", e.Take(4).Select(d => $"line {d.Location.GetLineSpan().StartLinePosition.Line + 1}: {d.GetMessage()}")) + (e.Count > 4 ? $"\nand {e.Count - 4} more" : ""));
    }
    /// Everything the game itself was built against, read from memory so that it also works from a single-file exe.
    unsafe List<MetadataReference> References()
    {
        lock (gate)
        {
            if (refs != null) return refs; var seen = new Dictionary<string, Assembly>(); var todo = new Stack<Assembly>([game, typeof(Module).Assembly, typeof(object).Assembly, typeof(Enumerable).Assembly, typeof(HashSet<int>).Assembly, typeof(Console).Assembly]);
            while (todo.Count > 0) { var a = todo.Pop(); if (a.GetName().Name is not { } n || n.StartsWith("Microsoft.CodeAnalysis") || !seen.TryAdd(n, a)) continue; foreach (var q in a.GetReferencedAssemblies()) try { todo.Push(Assembly.Load(q)); } catch (Exception) { } }
            var o = new List<MetadataReference>(); foreach (var a in seen.Values) if (a.TryGetRawMetadata(out byte* p, out int len)) o.Add(AssemblyMetadata.Create(ModuleMetadata.CreateFromMetadata((nint)p, len)).GetReference()); return refs = o;
        }
    }
}

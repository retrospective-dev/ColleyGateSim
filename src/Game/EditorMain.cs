using System.Diagnostics;
using System.Numerics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using Phyrexian;
using Phyrexian.Editing;
namespace ColleyGate.Game;

/// Opens the Phyrexian Editor on this game's map.
public static class EditorMain
{
    public static int Run(string[] args)
    {
        string? O(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        bool test = args.Contains("--shot"); string? content = O("--content"); string? temp = null; if (test && content == null) content = temp = Directory.CreateTempSubdirectory("phyrexian").FullName;
        try
        {
            string root = ""; var app = new EditorApp(1600, 900, test, f => { var s = new Sim(f, content); s.World.Upload(); root = s.Project.Root; return (s.World, s.Project); });
            if (test) return Drive(app, O("--shot")!);
            app.Editor.Play = eye => { var p = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }; if (System.IO.Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet") p.ArgumentList.Add(typeof(EditorMain).Assembly.Location); foreach (string a in new[] { "--content", root, "--at", FormattableString.Invariant($"{eye.X:0.0},{eye.Z:0.0}") }) p.ArgumentList.Add(a); Process.Start(p); };
            app.Run(); return 0;
        }
        finally { if (temp != null) Directory.Delete(temp, true); }
    }
    /// Uses the editor the way a person would, with scripted mouse and keys, and saves pictures of it.
    static int Drive(EditorApp app, string pic)
    {
        const int W = 1600, H = 900; var e = app.Editor; int fails = 0, shots = 0; var at = new Vector2(800, 520); void Check(string n, bool ok, string d) { if (!ok) fails++; Console.WriteLine($"{(ok ? "ok  " : "FAIL")} editor: {n}: {d}"); }
        void Frame(bool left = false, bool right = false, bool ctrl = false, bool shift = false, string text = "", string? drop = null, params Keys[] keys) { var io = new Input { Mouse = at, Left = left, Right = right, Ctrl = ctrl, Shift = shift, Text = text }; foreach (var k in keys) { io.Pressed.Add(k); io.Held.Add(k); } if (drop != null) io.Dropped.Add(drop); e.Update(io, 1 / 60f); last = app.Picture(W, H); }
        void Click(float x, float y, bool shift = false) { at = new(x, y); Frame(shift: shift); Frame(true, shift: shift); Frame(shift: shift); } void Shot() => App.Save(shots++ == 0 ? pic : pic.Replace(".png", $"{shots}.png"), last!, W, H);
        string f = System.IO.Path.Combine(e.Project.Root, "crate.glb"), txt = System.IO.Path.Combine(e.Project.Root, "notes.txt"); Directory.CreateDirectory(e.Project.Root); File.WriteAllBytes(f, EngineTest.SampleGlb(true)); File.WriteAllText(txt, "hello");
        Frame(drop: txt); Check("explains files it can't import", e.Message.Contains(".glb") && e.Project.Scene.Models.Count == 0, e.Message);
        Frame(drop: f); Check("imports by drag and drop", e.Project.Scene.Models.Count == 1 && e.Placing == "crate", e.Message); Frame(); var ground = e.GroundHit(at)!.Value; Click(800, 520); var c = e.Current; Check("click places it where the pointer is", c != null && MathF.Abs(c.X - ground.X) < .1f && MathF.Abs(c.Z - ground.Z) < .1f && e.Placing == null, $"{c?.X:0.00},{c?.Z:0.00}"); if (c == null) return 1; Shot();
        var id = c.Id; Click(500, 860 - 60); Check("clicking away deselects", e.Selected == -1, $"{e.Selected}"); var mid = e.Project2D(new(c.X, ground.Y + .5f, c.Z))!.Value; Click(mid.X, mid.Y); Check("clicking it selects it", e.Selected == id, $"{e.Selected}");
        float x0 = c.X; Frame(true); at += new Vector2(60, 0); Frame(true); at += new Vector2(60, 0); Frame(true); Frame(); Check("dragging moves it", e.Current is { } m && MathF.Abs(m.X - x0) + MathF.Abs(m.Z - ground.Z) > .5f, $"to {e.Current?.X:0.00},{e.Current?.Z:0.00}");
        Frame(ctrl: true, keys: Keys.Z); Check("undo puts it back", MathF.Abs(e.Current!.X - x0) < .001f, $"{e.Current!.X:0.00}"); Frame(ctrl: true, keys: Keys.Y); Check("redo", MathF.Abs(e.Current!.X - x0) > .01f || MathF.Abs(e.Current!.Z - c.Z) > .01f, $"{e.Current!.X:0.00}");
        Click(1500, 185); Frame(text: "45"); Frame(keys: Keys.Enter); Check("typing a value", e.Current!.Yaw == 45, $"turn {e.Current!.Yaw}, message {e.Message}"); Frame(keys: Keys.E); Check("E turns it", e.Current!.Yaw == 60, $"{e.Current!.Yaw}"); Frame(ctrl: true, keys: Keys.D); Check("duplicate", e.Project.Scene.Entities.Count == 2, "2"); Frame(keys: Keys.Delete); Check("delete", e.Project.Scene.Entities.Count == 1, "1");
        Click(610, 27); Click(900, 600); Check("adds a player start", e.Current?.Kind == "spawn", $"{e.Current?.Kind}"); Shot(); Frame(ctrl: true, keys: Keys.S); var back = Project.Open(e.Project.Root); Check("saves", !e.Dirty && back.Scene.Entities.Count == 2 && back.Scene.Models.Count == 1, $"{back.Scene.Entities.Count} things");
        Frame(keys: Keys.Q); e.AskQuit(); Frame(); Check("asks before losing work", !e.Quit, "asked"); Shot(); Click(800, 479); Check("don't save closes", e.Quit, $"{e.Quit}"); var gl = OpenTK.Graphics.OpenGL4.GL.GetError(); Check("graphics errors", gl == 0, $"{gl}"); Console.WriteLine(fails == 0 ? "ALL PASSED" : $"{fails} FAILED"); return fails == 0 ? 0 : 1;
    }
    static byte[]? last;
}

using System.Diagnostics;
using System.Numerics;
using OpenTK.Graphics.OpenGL4;
using Bostin;
namespace ColleyGate.Game;

/// Fixed views, timed on the processor and the graphics card, so two builds or two machines can be compared.
public sealed partial class App
{
    public static readonly Stopwatch Own = new();
    static readonly (string name, Vector2 at, float yaw, float pitch, float hour, int weather, bool car)[] Views = [
        ("High street", new(14, 40), 120, -3, 11, 0, false), ("Dusty Pixel", new(0, 0), 205, -4, 14.5f, 0, false), ("Trees and sky", new(-300, -420), 0, 4, 14.5f, 0, false),
        ("Driving", new(300, -100), 0, -6, 14.5f, 0, true), ("Sunset", new(-190, -60), 270, 2, 17.4f, 0, false), ("Night", new(14, 40), 300, -3, 22, 0, false), ("Rain", new(14, 40), 120, -3, 13, 2, false), ("Police chase", new(0, 60), 0, -8, 11, 0, false)];
    public int Bench(string[] a, int w, int h, bool offscreen)
    {
        int fi = Array.IndexOf(a, "--bench"), frames = fi + 1 < a.Length && int.TryParse(a[fi + 1], out int nf) ? nf : 240; string? only = Array.IndexOf(a, "--view") is var vi and >= 0 ? a[vi + 1] : null;
        int target = 0; if (offscreen) { int tex = GL.GenTexture(); target = GL.GenFramebuffer(); GL.BindTexture(TextureTarget.Texture2D, tex); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgb8, w, h, 0, PixelFormat.Rgb, PixelType.UnsignedByte, 0); GL.BindFramebuffer(FramebufferTarget.Framebuffer, target); GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, tex, 0); }
        sim.World.HideHidden = !a.Contains("--no-hiding"); win.VSync = OpenTK.Windowing.Common.VSyncMode.Off; paused = title = false; var text = new List<string> { $"Colley Gate benchmark, {w}x{h}, {GL.GetString(StringName.Renderer)}, {Environment.ProcessorCount} threads", "" }; var all = new List<double>(); var home = sim.Pos;
        foreach (var v in Views)
        {
            if (only != null && !v.name.Contains(only, StringComparison.OrdinalIgnoreCase)) continue; if (sim.Car != null) sim.Exit(); var p = v.at == default ? home : v.at; sim.MoveTo(p); sim.Sky.Hour = v.hour; sim.TimeScale = 60; sim.Weather = v.weather; sim.Sky.Cloud = v.weather > 0 ? 1 : .35f; sim.Sky.Rain = sim.Sky.Wet = v.weather == 2 ? 1 : 0; sim.Sky.Update(); bool chase = v.name == "Police chase"; if (chase) { stage = "chase"; staged = false; }
            sim.Fill(); if (v.car && sim.ParkedNear(p, 120).OrderBy(c => Vector2.Distance(c.Pos, p)).FirstOrDefault() is { } car) { sim.Enter(car); sim.ResetCar(); }
            sim.LookYaw = sim.Yaw = v.yaw * M.Pi / 180; sim.LookPitch = v.pitch * M.Pi / 180; var ms = new List<double>(); var cpu = new List<double>(); var pass = new Dictionary<string, double>(); var marks = new List<(string, int)>(); int warm = Math.Max(2, frames / 8), step = 0; long bytes = 0; var mem = new Dictionary<string, long>(); Controls Drive() { var c = new Controls { Move = new(0, v.car ? .35f : 1) }; if (chase) { Stage(step++ * .01f, 1e9f, ref c); if (sim.Car != null) sim.LookYaw = sim.Car.Yaw; } return c; } if (chase) for (int i = 0; i < 900; i++) sim.Update(1 / 100f, Drive()); var ours = new List<double>(); var own2 = new List<double>();
            for (int f = 0; f < frames + warm; f++)
            {
                if (!offscreen) OpenTK.Windowing.Desktop.NativeWindow.ProcessWindowEvents(false); marks.Clear(); rend.Mark = f >= warm && f % 4 == 0 ? n => { int q = GL.GenQuery(); GL.QueryCounter(q, QueryCounterTarget.Timestamp); marks.Add((n, q)); } : null;
                long had = GC.GetTotalAllocatedBytes(); long at = GC.GetAllocatedBytesForCurrentThread(); Alloc = n => { long z = GC.GetAllocatedBytesForCurrentThread(); if (f >= warm) mem[n] = mem.GetValueOrDefault(n) + z - at; at = z; }; var sw = Stopwatch.StartNew(); sim.LookYaw += .004f; sim.Update(1 / 100f, Drive()); Alloc("logic"); ours.Add(sw.Elapsed.TotalMilliseconds); Own.Reset(); time += .01f; Frame(1 / 100f, w, h, target); own2.Add(Own.Elapsed.TotalMilliseconds); rend.Mark?.Invoke("end"); double c = sw.Elapsed.TotalMilliseconds; if (offscreen) GL.Finish(); else win.Context.SwapBuffers(); if (f < warm) continue; bytes += GC.GetTotalAllocatedBytes() - had; cpu.Add(c); ms.Add(sw.Elapsed.TotalMilliseconds);
                long last = 0; string was = ""; foreach (var (n, q) in marks) { GL.GetQueryObject(q, GetQueryObjectParam.QueryResult, out long t); if (last != 0) pass[was] = pass.GetValueOrDefault(was) + (t - last) / 1e6; last = t; was = n; GL.DeleteQuery(q); }
            }
            stage = null; ms.Sort(); cpu.Sort(); ours.Sort(); own2.Sort(); all.AddRange(ms); int k = Math.Max(1, (frames + 3) / 4); double avg = ms.Average(), low = ms[(int)(ms.Count * .99) is var z && z < ms.Count ? z : ms.Count - 1];
            text.Add($"{v.name,-14} {1000 / avg,6:0} fps average, {1000 / low,6:0} fps slowest 1%   (processor {cpu[cpu.Count / 2]:0.0} ms, graphics {pass.Values.Sum() / k:0.0} ms: {string.Join(", ", pass.Select(x => $"{x.Key} {x.Value / k:0.0}"))}; scale {rend.Scale * 100:0}%); game logic {ours[ours.Count / 2]:0.00} ms, scene setup {own2[own2.Count / 2]:0.00} ms, {sim.People.All.Count} people, {sim.Traffic.Cars.Count} cars, {Movers().Sum(m => m.Triangles) / 1000}k triangles of them, {sim.World.DrawnTrees} trees, {sim.World.DrawnChunks} blocks, {sim.World.CountHidden()} of them hidden, {bytes / Math.Max(1, frames) / 1024} KB of memory a frame ({string.Join(", ", mem.Select(x => $"{x.Key} {x.Value / Math.Max(1, frames) / 1024}"))})");
        }
        text.Add(""); text.Add($"Overall {1000 / all.Average():0} fps"); foreach (var l in text) Console.WriteLine(l); try { File.WriteAllLines(System.IO.Path.Combine(AppContext.BaseDirectory, "benchmark.txt"), text); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return 0;
    }
}

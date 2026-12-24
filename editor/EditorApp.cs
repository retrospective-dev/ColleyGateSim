using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace Phyrexian.Editing;

/// Puts the editor in a window. `make` builds the game's stage once the graphics are ready.
public sealed class EditorApp
{
    readonly NativeWindow win; public readonly Editor Editor; readonly bool offscreen;
    public EditorApp(int w, int h, bool offscreen, Func<Font, (IStage, Project)> make)
    {
        this.offscreen = offscreen; win = new(new NativeWindowSettings { Title = "Phyrexian Editor", ClientSize = new(w, h), API = ContextAPI.OpenGL, APIVersion = new(4, 5), Profile = ContextProfile.Core, Flags = ContextFlags.ForwardCompatible, StartVisible = false, Vsync = offscreen ? VSyncMode.Off : VSyncMode.On, DepthBits = 0 });
        win.Context.MakeCurrent(); if (!offscreen) { GL.ClearColor(.07f, .08f, .09f, 1); GL.Clear(ClearBufferMask.ColorBufferBit); win.Context.SwapBuffers(); win.IsVisible = true; } var font = new Font(); var (stage, project) = make(font); Editor = new(stage, new Renderer { Font = font }, new Ui(font), project);
    }
    public void Run()
    {
        string text = ""; var dropped = new List<string>(); win.TextInput += e => text += e.AsString; win.FileDrop += e => dropped.AddRange(e.FileNames); win.Closing += e => { if (!Editor.Quit) { e.Cancel = true; Editor.AskQuit(); } }; if (OperatingSystem.IsWindows()) Editor.PickFile = Picker.Open;
        var clock = System.Diagnostics.Stopwatch.StartNew(); double last = 0; string title = "";
        while (!Editor.Quit)
        {
            win.NewInputFrame(); NativeWindow.ProcessWindowEvents(false); double now = clock.Elapsed.TotalSeconds; float dt = (float)Math.Min(now - last, .1); last = now; var fb = win.FramebufferSize; if (fb.X < 16 || fb.Y < 16) { Thread.Sleep(30); continue; } var k = win.KeyboardState; var m = win.MouseState; float px = (float)fb.X / Math.Max(1, win.ClientSize.X) / MathF.Max(.6f, fb.Y / 900f);
            var io = new Input { Mouse = new Vector2(m.X, m.Y) * px, Delta = new(m.Delta.X, m.Delta.Y), Wheel = m.ScrollDelta.Y, Left = m.IsButtonDown(MouseButton.Left), Right = m.IsButtonDown(MouseButton.Right), Ctrl = k.IsKeyDown(Keys.LeftControl) || k.IsKeyDown(Keys.RightControl), Shift = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift), Text = text };
            foreach (var q in Enum.GetValues<Keys>()) { if (q <= Keys.Unknown) continue; if (k.IsKeyPressed(q)) io.Pressed.Add(q); if (k.IsKeyDown(q)) io.Held.Add(q); } io.Dropped.AddRange(dropped); dropped.Clear(); text = "";
            win.CursorState = io.Right ? CursorState.Grabbed : CursorState.Normal; Editor.Update(io, dt); Editor.Draw(fb.X, fb.Y, 0); win.Context.SwapBuffers(); string t = "Phyrexian Editor" + (Editor.Dirty ? " - unsaved changes" : ""); if (t != title) win.Title = title = t;
        }
    }
    /// Draws to a picture instead of the screen, for tests.
    public byte[] Picture(int w, int h)
    {
        int tex = GL.GenTexture(), fbo = GL.GenFramebuffer(); GL.BindTexture(TextureTarget.Texture2D, tex); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgb8, w, h, 0, PixelFormat.Rgb, PixelType.UnsignedByte, 0); GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo); GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, tex, 0);
        Editor.Draw(w, h, fbo); GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo); var b = new byte[w * h * 3]; GL.PixelStore(PixelStoreParameter.PackAlignment, 1); GL.ReadPixels(0, 0, w, h, PixelFormat.Rgb, PixelType.UnsignedByte, b); GL.DeleteFramebuffer(fbo); GL.DeleteTexture(tex); return b;
    }
}

/// The standard Windows "open file" window.
static class Picker
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Ofn { public int Size; public nint Owner, Instance; public string Filter; public nint CustomFilter; public int MaxCust, FilterIndex; public nint File; public int MaxFile; public nint FileTitle; public int MaxFileTitle; public string? InitialDir; public string Title; public int Flags; public short FileOffset, FileExt; public string? DefExt; public nint CustData, Hook; public string? Template; public nint Reserved1; public int Reserved2, FlagsEx; }
    [DllImport("comdlg32", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")] static extern bool GetOpenFileName(ref Ofn o);
    public static string? Open()
    {
        string? r = null; var t = new Thread(() =>
        {
            const int N = 4096; nint b = Marshal.AllocHGlobal(N * 2); Marshal.WriteInt16(b, 0);
            try { var o = new Ofn { Filter = "3D models (*.glb, *.gltf)\0*.glb;*.gltf\0", File = b, MaxFile = N, Title = "Import a model", Flags = 0x1000 | 0x800 | 0x8 | 0x80000 }; o.Size = Marshal.SizeOf<Ofn>(); if (GetOpenFileName(ref o)) r = Marshal.PtrToStringUni(b); } finally { Marshal.FreeHGlobal(b); }
        }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return r;
    }
}

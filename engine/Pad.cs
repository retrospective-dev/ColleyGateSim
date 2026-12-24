using System.Numerics;
using System.Runtime.InteropServices;
namespace Bostin;

[Flags] public enum Btn : ushort { None = 0, Up = 1, Down = 2, Left = 4, Right = 8, Start = 16, Back = 32, LS = 64, RS = 128, LB = 256, RB = 512, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000 }
/// One reading, laid out as XInput's XINPUT_GAMEPAD.
[StructLayout(LayoutKind.Sequential)] public struct PadState { public Btn Buttons; public byte LT, RT; public short LX, LY, RX, RY; }

/// An Xbox-style controller through XInput. On anything but Windows there is simply never one plugged in.
public sealed unsafe class Pad : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Packet { public uint No; public PadState Pad; }
    [StructLayout(LayoutKind.Sequential)] struct Motors { public ushort Low, High; }
    delegate* unmanaged<uint, Packet*, uint> get; delegate* unmanaged<uint, Motors*, uint> set; nint lib;
    public string Library { get; private set; } = "none"; public int Slot { get; private set; } = -1; public bool Plugged => Slot >= 0;
    /// Stands in for the hardware in tests: given a slot, a reading or null if it is empty.
    public Func<int, PadState?>? Source;
    PadState s; Btn was, blocked; float probe, repeat; int look; Vector2 nav; Motors sent; float again;
    /// How far the sticks go before they count, and how gentle the middle is.
    public const float Dead = .22f; const float TriggerDead = .10f;

    public Pad(bool real = true)
    {
        if (!real || !OperatingSystem.IsWindows()) return;
        foreach (var n in new[] { "xinput1_4.dll", "xinput1_3.dll", "xinput9_1_0.dll" })
            if (NativeLibrary.TryLoad(n, typeof(Pad).Assembly, DllImportSearchPath.System32, out lib))
            {
                if (NativeLibrary.TryGetExport(lib, "XInputGetState", out var g) && NativeLibrary.TryGetExport(lib, "XInputSetState", out var m)) { get = (delegate* unmanaged<uint, Packet*, uint>)g; set = (delegate* unmanaged<uint, Motors*, uint>)m; Library = n; break; }
                NativeLibrary.Free(lib); lib = 0;
            }
        Scan();
    }
    /// Looks in all four slots at once. Only worth it when starting up.
    public void Scan() { for (int i = 0; i < 4 && Slot < 0; i++) if (Read(i) != null) Slot = i; }
    PadState? Read(int i) { if (Source != null) return Source(i); if (get == null) return null; Packet p; return get((uint)i, &p) == 0 ? p.Pad : null; }

    /// Once a frame. False on the frame a controller in use is unplugged. Empty slots are slow to ask, so only one is tried every half second.
    public bool Poll(float dt, bool listen = true)
    {
        was = s.Buttons; bool had = Plugged; if (had) { if (Read(Slot) is { } now) s = now; else { Slot = -1; s = default; blocked = 0; } }
        if ((probe -= dt) <= 0) { probe = .5f; look = (look + 1) % 4; if (look != Slot && Read(look) is { } q && (Slot < 0 || !Busy(s) && Busy(q))) { Slot = look; s = q; sent = default; } }
        if (!listen) { blocked = s.Buttons; s.LT = s.RT = 0; s.LX = s.LY = s.RX = s.RY = 0; }
        blocked &= s.Buttons; Nav = Step(dt); return !had || Plugged;
    }
    static bool Busy(PadState q) => q.Buttons != 0 || q.LT > 40 || q.RT > 40 || Curve(q.LX, q.LY, 1) != default || Curve(q.RX, q.RY, 1) != default;
    public bool Active => Busy(s);
    /// Whatever is held now does nothing until it is let go, so that choosing something in a menu does not also pull the handbrake.
    public void Swallow() { blocked = s.Buttons; nav = default; Nav = default; }
    public bool Down(Btn b) => (s.Buttons & ~blocked & b) != 0;
    public bool Pressed(Btn b) => (s.Buttons & ~blocked & ~was & b) != 0;
    static Vector2 Curve(short x, short y, float power) { var v = new Vector2(MathF.Max(x, -32767) / 32767f, MathF.Max(y, -32767) / 32767f); float l = v.Length(); if (l <= Dead) return default; return v / l * MathF.Pow(MathF.Min(1, (l - Dead) / (.96f - Dead)), power); }
    public Vector2 Left => Curve(s.LX, s.LY, 1);
    public Vector2 Right => Curve(s.RX, s.RY, 1.8f);
    /// Left and right only, so that leaning the stick up a bit does not take anything off the steering.
    public float Steer { get { float x = MathF.Max(s.LX, -32767) / 32767f, a = MathF.Abs(x); return a <= .12f ? 0 : MathF.Sign(x) * MathF.Pow(MathF.Min(1, (a - .12f) / .82f), 1.35f); } }
    static float Pull(byte t) => MathF.Max(0, (t / 255f - TriggerDead) / (1 - TriggerDead)); public float LT => Pull(s.LT); public float RT => Pull(s.RT);
    /// Steps through a menu from the D-pad or left stick, repeating while held. Up is +1.
    public Vector2 Nav { get; private set; }
    Vector2 Step(float dt)
    {
        var l = new Vector2(s.LX, s.LY) / 32767f; var n = new Vector2((Down(Btn.Right) ? 1 : 0) - (Down(Btn.Left) ? 1 : 0), (Down(Btn.Up) ? 1 : 0) - (Down(Btn.Down) ? 1 : 0));
        if (n == default && l.Length() > (nav == default ? .6f : .4f)) n = MathF.Abs(l.X) > MathF.Abs(l.Y) ? new(MathF.Sign(l.X), 0) : new(0, MathF.Sign(l.Y)); if (n.Y != 0) n.X = 0;
        if (n != nav) { nav = n; repeat = .42f; return n; } if (n == default || (repeat -= dt) > 0) return default; repeat = .11f; return n;
    }
    /// Strength from 0 to 1 for the heavy and the light motor.
    public (float low, float high) Rumbling { get; private set; }
    public void Rumble(float low, float high, float dt)
    {
        static ushort To(float f) => (ushort)(MathF.Round(Math.Clamp(f, 0, 1) * 16) * 4095); var m = new Motors { Low = To(low), High = To(high) }; Rumbling = (m.Low / 65520f, m.High / 65520f); again += dt;
        if (!Plugged || m.Low == sent.Low && m.High == sent.High && (again < 1 || m.Low + m.High == 0)) return; sent = m; again = 0; if (Source == null && set != null) set((uint)Slot, &m);
    }
    public void Dispose() { Rumble(0, 0, 0); get = null; set = null; Slot = -1; }
}

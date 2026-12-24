using System.Numerics;
using Bostin;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace ColleyGate.Game;

/// Stops the town and lets you walk the camera round it.
public sealed class Photographer
{
    public static readonly string[] Looks = ["Normal", "Black and white", "Old photo", "Comic dots", "Hot summer", "Cold morning"]; public Vector3 Eye; public float Yaw, Pitch, Tilt, Fov = 1; public int Look; public bool Frame, Help = true; Vector3 home; float reach;
    public void Open(Vector3 eye, float yaw, float pitch, Vector3 on, bool inside) { Eye = eye; Yaw = yaw; Pitch = M.Clamp(pitch, -1.4f, 1.4f); Tilt = 0; Fov = 1; home = on; reach = inside ? 5 : 30; }
    /// Moves the camera: x right, y ahead, z up. It stays near you and out of the ground.
    public void Move(Vector3 by, Vector2 turn, float dt, Func<Vector2, float> ground)
    {
        Yaw = M.Wrap(Yaw + turn.X); Pitch = M.Clamp(Pitch + turn.Y, -1.45f, 1.45f); var f = M.Fwd(Yaw); var r = M.Right(Yaw); float c = MathF.Cos(Pitch); var e = Eye + (new Vector3(f.X * c, MathF.Sin(Pitch), f.Y * c) * by.Y + new Vector3(r.X, 0, r.Y) * by.X + Vector3.UnitY * by.Z) * dt; var off = e - home; if (off.Length() > reach) e = home + off / off.Length() * reach; e.Y = MathF.Max(e.Y, ground(new(e.X, e.Z)) + .25f); Eye = e;
    }
    public void Zoom(float by) => Fov = M.Clamp(Fov * MathF.Exp(-by), .25f, 1.7f);
}
public sealed partial class App
{
    readonly Photographer photo = new(); bool photoing; Steam? steam; int goSlot;
    void StartPhoto() { if (title || sim.Filming || sim.Posing) return; paused = bigMap = false; pages.Clear(); var on = sim.Focus; photo.Open(eye, sim.LookYaw, -.1f, new(on.X, sim.Y + 1.3f, on.Y), sim.Inside); photoing = true; }
    void EndPhoto() { photoing = false; Free = null; camDist = 0; rend.Look = 0; rend.Frame = false; }
    void Hold() { Free = (photo.Eye, photo.Yaw, photo.Pitch); rend.Look = photo.Look; rend.Frame = photo.Frame; }
    void PhotoKeys(KeyboardState k, bool mouse, float dt)
    {
        if (Hit(Keys.Escape) || Hit(Keys.P)) { EndPhoto(); return; } float A(Keys p, Keys n) => (k.IsKeyDown(p) ? 1 : 0) - (k.IsKeyDown(n) ? 1 : 0); var g = pad.Pad; float fast = k.IsKeyDown(Keys.LeftShift) ? 9 : 3; var by = new Vector3(A(Keys.D, Keys.A) + g.Left.X, A(Keys.W, Keys.S) + g.Left.Y, A(Keys.E, Keys.Q) + g.RT - g.LT) * fast; var turn = g.Right * new Vector2(1.9f, 1.2f * (set.Invert ? -1 : 1)) * set.PadLook * dt * photo.Fov; if (mouse) turn += new Vector2(win.MouseState.Delta.X, -win.MouseState.Delta.Y) * .0022f * set.Mouse * photo.Fov;
        photo.Move(by, turn, dt, p => sim.Inside ? sim.Y : sim.Map.Ground(p)); photo.Zoom((mouse ? win.MouseState.ScrollDelta.Y * .1f : 0) + ((g.Down(Btn.RB) ? 1 : 0) - (g.Down(Btn.LB) ? 1 : 0)) * dt); photo.Tilt = M.Clamp(photo.Tilt + (A(Keys.X, Keys.Z) + (g.Down(Btn.Right) ? 1 : 0) - (g.Down(Btn.Left) ? 1 : 0)) * dt * .6f, -.8f, .8f);
        if (Hit(Keys.F) || Hit(Keys.Tab)) { photo.Look = (photo.Look + 1) % Photographer.Looks.Length; sim.Audio.Click(); } if (Hit(Keys.G)) photo.Frame = !photo.Frame; if (Hit(Keys.H)) photo.Help = !photo.Help; if (Hit(Keys.Enter) || mouse && win.MouseState.IsButtonPressed(MouseButton.Left)) { Snap(); sim.Audio.Click(); sim.Tally("Photos", 1); } Hold();
    }
    void Snap() { Directory.CreateDirectory(Shots); shot = System.IO.Path.Combine(Shots, $"ColleyGate-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png"); }
    void PhotoHud(float W, float H)
    {
        if (shot != null) return; if (sim.ToastT > 0) Outline(sim.Toast, W / 2, 34, 28, Sun); if (!photo.Help) return; string s = Prompt.Or("WASD  Move     Q E  Down, up     Wheel  Zoom     Z X  Tilt     F  Look     G  Border     H  Hide this     Click  Take it     Esc  Done", "Sticks  Move, look     LT RT  Down, up     LB RB  Zoom     D-pad  Tilt, border     X  Look     Y  Hide this     A  Take it     B  Done"); float w = ui.Width(s, 16) + 50; ui.Rect(W / 2 - w / 2, H - 58, w, 36, M.Hex(0x15101a, .75f), 8); ui.Text(s, W / 2, H - 50, 16, M.Hex(0xffffff), .5f); ui.Text(Photographer.Looks[photo.Look], W / 2, H - 86, 18, M.Hex(0xffd34a), .5f);
    }

    // ---- three saved games
    Settings?[]? slots; void OpenSaves() { slots = [.. Enumerable.Range(1, Settings.Slots).Select(i => i == set.Slot ? null : Settings.Peek(i))]; Open(Screen.Saves); }
    IEnumerable<(string, Action, string)> SaveRows()
    {
        for (int i = 1; i <= Settings.Slots; i++) { int n = i; if (n == set.Slot) yield return ($"Save {n}: playing", () => Wipe(Begin), Progress); else yield return (slots?[n - 1] is { Begun: true } s ? $"Save {n}: £{s.Cash:n0}" : $"Save {n}: empty", () => { goSlot = n; Again = quit = true; }, slots?[n - 1] is { Begun: true } q ? $"{Math.Min(q.Story, Sim.Jobs.Length)} of {Sim.Jobs.Length} jobs, {q.Garage.Count} cars, day {q.DayNo + 1}" : "Start a new game here. This one is kept"); }
    }
}

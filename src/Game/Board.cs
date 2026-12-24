using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// One line of a list: something to press, or something to change with left and right.
public sealed record Pick(string Text, string Note = "", bool Can = true, Action? Go = null, Action<int>? Turn = null, string Hint = "", int Dot = -1);
/// A list down the left of the screen that takes all the buttons while it is open. Works the same on keys and a pad.
public sealed class Sheet(string title, Func<List<Pick>> rows, Action? closed = null, string done = "Done") { public string Title = title; public Func<List<Pick>> Rows = rows; public Action? Closed = closed; public string Done = done; public int At; public string Sub = ""; }
public abstract partial class Feature
{
    protected Sheet? List; float repeat; bool pressed = true; public bool Listing => List != null;
    protected void Show(Sheet s) { List = s; pressed = true; Sim.Doing = Name; Sim.Seated = true; Sim.Vel = default; }
    protected void Shut() { var l = List; List = null; Sim.Seated = false; if (Sim.Doing == Name) Sim.Doing = null; l?.Closed?.Invoke(); }
    /// The rows with the way out added.
    public List<Pick> Lines() { var l = List!.Rows(); if (List.Done != "") l.Add(new(List.Done, "", true, Shut)); return l; }
    /// Chooses the first line starting with this, for tests.
    public bool Choose(string start, int turn = 0) { if (List == null || Lines().Find(r => r.Text.StartsWith(start)) is not { Can: true } r) return false; if (turn != 0) r.Turn?.Invoke(turn); else r.Go?.Invoke(); return true; }
    protected bool Browse(float dt)
    {
        if (List is not { } s) return false; Sim.Seated = true; Sim.Doing = Name; var c = Now; if (Pressed("Backspace") || c.Back) { Shut(); return true; } var l = Lines(); s.At = Math.Clamp(s.At, 0, l.Count - 1); int up = c.Move.Y > .5f ? -1 : c.Move.Y < -.5f ? 1 : 0, side = c.Move.X > .5f ? 1 : c.Move.X < -.5f ? -1 : 0; if (up == 0 && side == 0) repeat = 0; else if ((repeat -= dt) <= 0) { repeat = repeat < -.001f && !turning ? .32f : .13f; turning = true; if (up != 0) s.At = (s.At + up + l.Count) % l.Count; else l[s.At].Turn?.Invoke(side); Sim.Audio.Click(); } if (up == 0 && side == 0) turning = false;
        bool hit = c.Use || c.Jump || c.Fire; if (hit && !pressed) { var r = l[s.At]; if (r.Can && (r.Go != null || r.Turn != null)) { Sim.Audio.Click(); if (r.Go != null) r.Go(); else r.Turn!(1); } } pressed = hit; return true;
    }
    bool turning; protected void DrawList(Ui ui)
    {
        if (List is not { } s) return; var l = Lines(); float x = 54, w = 470, row = MathF.Min(44, 640f / l.Count), h = 96 + l.Count * row + 62, y = MathF.Max(20, 440 - h / 2); ui.Rect(x - 4, y - 4, w + 8, h + 8, M.Hex(0x15101a), 12); ui.Rect(x, y, w, h, M.Hex(0xfaf4e4, .97f), 9); uint ink = M.Hex(0x1d1a22), dim = M.Hex(0x6d6470); ui.BrushText(s.Title, x + 24, y + 14, MathF.Min(44, 44 * (w - 48) / MathF.Max(1, ui.BrushWidth(s.Title, 44))), M.Hex(0xc8202c)); if (s.Sub != "") ui.Text(s.Sub, x + 24, y + 62, MathF.Min(17, 17 * (w - 48) / MathF.Max(1, ui.Width(s.Sub, 17))), dim); y += 88;
        for (int i = 0; i < l.Count; i++, y += row) { var r = l[i]; bool on = i == s.At; if (on) ui.Rect(x + 10, y, w - 20, row - 3, M.Hex(0xffd34a), 6); float sz = MathF.Min(24, row * .56f); ui.BrushText(r.Text, x + 26, y + (row - sz * 1.25f) / 2 - 1, sz, r.Can ? ink : M.Hex(0xa79fa6)); float nx = x + w - 26; if (r.Dot >= 0) { ui.Rect(nx - 28, y + row / 2 - 11, 28, 20, ink, 4); ui.Rect(nx - 26, y + row / 2 - 9, 24, 16, M.Hex(r.Dot), 3); nx -= 38; } string n = r.Turn != null && r.Note != "" && on ? $"<  {r.Note}  >" : r.Note; if (n != "") ui.Text(n, nx, y + row / 2 - 11, 17, r.Can ? dim : M.Hex(0xa79fa6), 1); }
        string hint = l[Math.Clamp(s.At, 0, l.Count - 1)].Hint; if (hint != "") ui.Text(hint, x + 26, y + 14, MathF.Min(16, 16 * (w - 50) / MathF.Max(1, ui.Width(hint, 16))), dim);
    }
    /// Spots worth finding on the map. The colour is 0xRRGGBB.
    public virtual IEnumerable<(Vector2 at, int col, string name)> Marks => [];
}

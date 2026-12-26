using System.Numerics;
using Bostin;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace ColleyGate.Game;

/// Which device the player touched last, so that prompts name the right button.
public static class Prompt { public static bool Pad; public static string Or(string keys, string pad) => Pad ? pad : keys; }

/// What the controller's buttons mean, depending on what is on screen. No window needed, so it can be tested.
public sealed class PadInput(Pad pad)
{
    public enum On { Menu, Typing, Page, Talk, Phone, Foot, Car, Photo, Map, Bag }
    public readonly Pad Pad = pad; public readonly HashSet<Keys> Keys_ = new(); On last = On.Menu; float giveUp; bool gaveUp;
    public const float GiveUpTime = .7f;
    /// Turns this frame's buttons into the key presses the menus already understand.
    public void Read(On on, float dt, bool map, bool failed, bool title, bool list = false)
    {
        Keys_.Clear(); if (on != last) Pad.Swallow(); last = on; var p = Pad; void K(Btn b, Keys k) { if (p.Pressed(b)) Keys_.Add(k); }
        if (on is On.Foot or On.Car)
        {
            K(Btn.Start, Keys.Escape); K(Btn.Back, Keys.M); if (list) return; K(Btn.Up, Keys.N); if (map) K(Btn.B, Keys.Escape); else if (failed) K(Btn.B, Keys.Backspace);
            if (!p.Down(Btn.Down)) { giveUp = 0; gaveUp = false; } else if ((giveUp += dt) >= GiveUpTime && !gaveUp) { gaveUp = true; Keys_.Add(Keys.Backspace); } return;
        }
        if (on == On.Photo) { K(Btn.A, Keys.Enter); K(Btn.B, Keys.Escape); K(Btn.Start, Keys.Escape); K(Btn.X, Keys.F); K(Btn.Y, Keys.H); K(Btn.Up, Keys.G); return; }
        if (on == On.Map) { K(Btn.A, Keys.Enter); K(Btn.B, Keys.Escape); K(Btn.Start, Keys.Escape); K(Btn.Back, Keys.M); K(Btn.X, Keys.Tab); K(Btn.Y, Keys.C); return; } /* the sticks and triggers are read as they are */
        giveUp = 0; if (on == On.Typing) { K(Btn.A, Keys.Enter); K(Btn.Start, Keys.Enter); K(Btn.B, Keys.Escape); return; }
        var n = p.Nav; if (n.Y > 0) Keys_.Add(Keys.Up); if (n.Y < 0) Keys_.Add(Keys.Down); if (n.X > 0) Keys_.Add(Keys.Right); if (n.X < 0) Keys_.Add(Keys.Left);
        K(Btn.A, on == On.Talk ? Keys.E : Keys.Enter); K(Btn.X, Keys.Tab); K(Btn.Start, Keys.Escape); if (!(on == On.Menu && title)) K(Btn.B, on is On.Page or On.Phone ? Keys.Backspace : Keys.Escape); if (on == On.Bag) K(Btn.Back, Keys.M);
    }
    /// Adds the sticks and buttons to what the keyboard is already asking for.
    public void Play(ref Controls c, float dt, bool car, bool map, float speed, bool invert, bool sticky, bool list = false)
    {
        var p = Pad; float aim = !car && p.LT > .3f ? sticky ? .30f : .5f : 1; c.Look += new Vector2(p.Right.X * 3.4f, p.Right.Y * 2.1f * (invert ? -1 : 1)) * speed * aim * dt;
        c.Use |= p.Pressed(Btn.X); c.View |= p.Pressed(Btn.Y); c.Lights |= p.Pressed(Btn.Left); c.Cab |= p.Pressed(Btn.Right);
        if (car) { c.Move.X = Math.Clamp(c.Move.X + p.Steer, -1, 1); c.Move.Y = Math.Clamp(c.Move.Y + p.RT - p.LT, -1, 1); c.Hand |= p.Down(Btn.A | Btn.RB); c.Boost |= p.Down(Btn.B) && !map; c.Horn |= p.Down(Btn.LB | Btn.LS); c.Reset |= p.Pressed(Btn.RS); c.Radio |= p.Pressed(Btn.Down); return; }
        if (list) { c.Move += new Vector2((p.Down(Btn.Right) ? 1 : 0) - (p.Down(Btn.Left) ? 1 : 0), (p.Down(Btn.Up) ? 1 : 0) - (p.Down(Btn.Down) ? 1 : 0)); c.Lights = c.Cab = false; }
        var m = p.Left; c.Move += m; if (c.Move.LengthSquared() > 1) c.Move = Vector2.Normalize(c.Move); c.Run |= m.Length() > .9f; c.Jump |= p.Pressed(Btn.A); c.Back |= p.Pressed(Btn.B); c.Fire |= p.RT > .35f; c.Aim |= p.LT > .3f; if (p.Pressed(Btn.RB)) c.Cycle = 1; if (p.Pressed(Btn.LB)) c.Cycle = -1;
    }
    const string Letters = " ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789&'-.:!";
    /// Spelling with the D-pad: up and down change the last letter, right adds one, left takes one off.
    public static string Spell(string t, Vector2 nav, int most)
    {
        if (nav.X > 0) return t.Length < most ? t + (t.Length == 0 || t[^1] == ' ' ? 'A' : char.IsAsciiDigit(t[^1]) || t[^1] is '.' or ':' ? '0' : 'a') : t; if (nav.X < 0) return t.Length > 0 ? t[..^1] : t; if (nav.Y == 0) return t; if (t.Length == 0) return "A";
        int i = Math.Max(0, Letters.IndexOf(t[^1])); return t[..^1] + Letters[(i + (nav.Y > 0 ? 1 : Letters.Length - 1)) % Letters.Length];
    }
    /// Knocks come from the camera shake, with a light buzz for sliding and boosting.
    public static (float low, float high) Feel(Sim s) => (MathF.Min(1, s.Shake * 3.2f), MathF.Min(1, s.Shake * 1.6f + (s.Car is { } v ? (v.Drift != 0 ? .22f : 0) + (v.Boosting ? .28f : 0) : 0)));
}

public sealed partial class Sim
{
    /// Somebody worth shooting is just about in the middle of the screen: the stick slows down there.
    public bool OnTarget { get { bool Near(Vector2 p) { var d = p - Pos; float l = d.Length(); return l is > 1 and < 40 && MathF.Abs(M.Wrap(M.Yaw(d) - LookYaw)) < .05f + .5f / l; } return Heavies.Any(h => !h.Out && Near(h.P.Pos)) || Police.Officers.Any(o => Near(o.P.Pos)); } }
}

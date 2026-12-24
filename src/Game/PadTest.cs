using System.Globalization;
using System.Numerics;
using Bostin;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace ColleyGate.Game;

/// Plays the real game with a made-up controller: --pad-drill "1:A;2:RT+LX.5:3" presses A at 1 s, then drives for 3 s. Says what screen it is on whenever that changes, and quits at the end.
sealed class PadDrill
{
    readonly List<(float at, float to, PadState s)> steps = new(); float t; string said = "";
    public static PadDrill? From(string[] a)
    {
        int i = Array.IndexOf(a, "--pad-drill"); if (i < 0 || i + 1 >= a.Length) return null; var d = new PadDrill();
        foreach (var w in a[i + 1].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var q = w.Split(':'); float at = float.Parse(q[0], CultureInfo.InvariantCulture), len = q.Length > 2 ? float.Parse(q[2], CultureInfo.InvariantCulture) : .13f; var s = new PadState();
            foreach (var x in q[1].Split('+')) { if (x == "RT") s.RT = 255; else if (x == "LT") s.LT = 255; else if (x.Length > 2 && x[..2] is "LX" or "LY" or "RX" or "RY") { short v = (short)(float.Parse(x[2..], CultureInfo.InvariantCulture) * 32767); if (x[..2] == "LX") s.LX = v; else if (x[..2] == "LY") s.LY = v; else if (x[..2] == "RX") s.RX = v; else s.RY = v; } else s.Buttons |= Enum.Parse<Btn>(x); }
            d.steps.Add((at, at + len, s));
        }
        return d;
    }
    public PadState? Read(int slot) { if (slot != 0) return null; foreach (var q in steps) if (t >= q.at && t < q.to) return q.s; return default(PadState); }
    public bool Step(float dt, Sim s, string where, Pad pad)
    {
        t += MathF.Min(dt, .1f); string now = $"{where}{(s.Car != null ? "" : s.Aiming ? " aiming" : "")}"; if (now != said) { said = now; Console.WriteLine($"pad {t:0.0}s {now} at {s.Focus.X:0},{s.Focus.Y:0} {(s.Car?.Speed ?? s.Vel.Length()) * 2.237f:0} mph"); }
        if (t < steps.Max(q => q.to) + .5f) return false; Console.WriteLine($"pad end {said} at {s.Focus.X:0},{s.Focus.Y:0} rumble {pad.Rumbling.low:0.0}/{pad.Rumbling.high:0.0} library {new Pad().Library}"); return true;
    }
}

static class PadTest
{
    public static void Run(Action<string, bool, string> check, Sim s)
    {
        PadState st = default; bool there = true; int reads = 0; var pad = new Pad(false) { Source = i => { if (i != 1) { reads++; return null; } return there ? st : null; } }; const float dt = 1 / 60f; bool ok = true; for (int i = 0; i < 150; i++) ok &= pad.Poll(dt);
        check("finds a pad in any slot", pad.Slot == 1 && ok, $"slot {pad.Slot}"); check("empty slots are left alone", reads <= 5, $"{reads} asks in 2.5 s");
        st.LX = 5000; st.LY = -4000; st.RX = 3000; pad.Poll(dt); check("a resting stick does nothing", pad.Left == default && pad.Right == default && !pad.Active, ""); st.LX = -32768; st.LY = -32768; pad.Poll(dt); check("full tilt", MathF.Abs(pad.Left.Length() - 1) < .001f && pad.Left.X < 0 && pad.Steer == -1, $"{pad.Left}");
        float last = 0; bool rises = true; for (int x = 0; x <= 32767; x += 256) { st = new() { LX = (short)x }; pad.Poll(dt); rises &= pad.Steer >= last; last = pad.Steer; } st.LX = 16384; pad.Poll(dt); check("steering comes in smoothly", rises && last == 1 && pad.Steer is > .2f and < .45f, $"half stick gives {pad.Steer:P0}");
        st = new() { Buttons = Btn.A }; pad.Poll(dt); bool one = pad.Pressed(Btn.A); pad.Poll(dt); check("a press counts once", one && !pad.Pressed(Btn.A) && pad.Down(Btn.A), ""); pad.Swallow(); bool gone = !pad.Down(Btn.A); pad.Poll(dt); gone &= !pad.Down(Btn.A); st = default; pad.Poll(dt); st.Buttons = Btn.A; pad.Poll(dt); check("a held button is ignored until let go", gone && pad.Pressed(Btn.A), "");
        st = new() { Buttons = Btn.Down }; int n = 0; for (int i = 0; i < 60; i++) { pad.Poll(dt); if (pad.Nav.Y < 0) n++; } check("lists scroll while held", n is >= 5 and <= 8, $"{n} steps in a second"); st = default; pad.Poll(dt);

        var pi = new PadInput(pad); void To(PadInput.On on, bool map = false, bool failed = false, bool title = false) { st = default; pad.Poll(dt); pi.Read(on, dt, map, failed, title); }
        string Keys_(PadInput.On on, Btn b, bool map = false, bool failed = false, bool title = false) { To(on, map, failed, title); st.Buttons = b; pad.Poll(dt); pi.Read(on, dt, map, failed, title); return string.Join("+", pi.Keys_); }
        (PadInput.On on, Btn b, string want)[] table = [(PadInput.On.Menu, Btn.A, "Enter"), (PadInput.On.Menu, Btn.B, "Escape"), (PadInput.On.Menu, Btn.Start, "Escape"), (PadInput.On.Menu, Btn.Down, "Down"), (PadInput.On.Page, Btn.B, "Backspace"), (PadInput.On.Page, Btn.A, "Enter"), (PadInput.On.Talk, Btn.A, "E"), (PadInput.On.Talk, Btn.B, "Escape"), (PadInput.On.Phone, Btn.X, "Tab"), (PadInput.On.Phone, Btn.B, "Backspace"), (PadInput.On.Phone, Btn.Left, "Left"), (PadInput.On.Foot, Btn.A, ""), (PadInput.On.Foot, Btn.B, ""), (PadInput.On.Foot, Btn.Start, "Escape"), (PadInput.On.Car, Btn.Back, "M"), (PadInput.On.Car, Btn.Up, "N"), (PadInput.On.Typing, Btn.A, "Enter")];
        var bad = table.Where(q => Keys_(q.on, q.b) != q.want).Select(q => $"{q.on} {q.b}").ToList(); check("buttons on every screen", bad.Count == 0, bad.Count == 0 ? $"{table.Length} checked" : string.Join(", ", bad)); check("B closes the map, leaves a failed job and stays on the title", Keys_(PadInput.On.Car, Btn.B, map: true) == "Escape" && Keys_(PadInput.On.Foot, Btn.B, failed: true) == "Backspace" && Keys_(PadInput.On.Menu, Btn.B, title: true) == "", "");
        To(PadInput.On.Car); st.Buttons = Btn.Down; int quits = 0; float when = 0; for (int i = 0; i < 120; i++) { pad.Poll(dt); pi.Read(PadInput.On.Car, dt, false, false, false); if (pi.Keys_.Contains(Keys.Backspace)) { quits++; when = i * dt; } } check("giving up needs a hold", quits == 1 && when > .6f, $"after {when:0.0} s");

        { To(PadInput.On.Foot); st.Buttons = Btn.Down; pad.Poll(dt); pi.Read(PadInput.On.Foot, dt, false, false, false, true); var c = new Controls(); pi.Play(ref c, dt, false, false, 1, false, false, true); check("the D-pad works lists in the town", c.Move.Y == -1 && !c.Cab && pi.Keys_.Count == 0, $"{c.Move}"); }
        Controls C(bool car, PadState q) { To(car ? PadInput.On.Car : PadInput.On.Foot); st = q; pad.Poll(dt); pi.Read(car ? PadInput.On.Car : PadInput.On.Foot, dt, false, false, false); var c = new Controls(); pi.Play(ref c, dt, car, false, 1, false, false); return c; }
        var d1 = C(true, new() { RT = 140, LX = 32767, Buttons = Btn.A }); var d2 = C(true, new() { LT = 255, Buttons = Btn.B }); check("driving", d1.Move.Y is > .4f and < .6f && d1.Move.X == 1 && d1.Hand && !d1.Boost && d2.Move.Y == -1 && d2.Boost && !d2.Hand, $"half a trigger gives {d1.Move.Y:P0}"); var f1 = C(false, new() { LY = 32767, RT = 255, LT = 255, Buttons = Btn.A }); var f2 = C(false, new() { LY = 18000, RX = 32767 }); check("on foot", f1.Move.Y > .99f && f1.Run && f1.Fire && f1.Aim && f1.Jump && !f2.Run && f2.Move.Y is > .3f and < .6f && f2.Look.X > .05f, $"half stick walks at {f2.Move.Y:P0}");

        s.MoveTo(s.Start); s.Traffic.Target = s.People.Target = 0; s.Traffic.Cars.Clear(); s.People.All.Clear(); if (s.Mine is { } mine) s.Enter(mine); float Top(byte rt) { s.ResetCar(); s.Car!.Vel = default; for (int i = 0; i < 75; i++) s.Update(dt, C(true, new() { RT = rt }), false); return s.Car!.Speed; }
        if (s.Car != null) { float half = Top(128), full = Top(255); check("a gentle trigger pulls away gently", half > 1 && full > half * 1.3f, $"{half * 2.237f:0} against {full * 2.237f:0} mph after a second and a bit"); s.Car.Drift = 0; s.Shake = .3f; var (lo, hi) = PadInput.Feel(s); pad.Rumble(lo, hi, dt); check("a crash is felt", pad.Rumbling.low > .8f, $"{pad.Rumbling.low:0.00}"); pad.Rumble(0, 0, dt); check("and stops", pad.Rumbling == default, ""); } else check("driving with the pad", false, "no car");

        // starting again keeps what is the player's and nothing else; every setting has to be on one side or the other
        var old = new Settings { Cash = 900, Story = 5, Volume = .3f, Name = "Bev", Full = true, Rumble = false, Points = 40, Home = "The Semi", Feats = ["First job"], Gnomes = [1, 2] }; old.Tallies["x"] = 3; var fresh = old.Fresh(); check("a new game", old.Begun && !fresh.Begun && fresh.Home == null && fresh.Tallies.Count == 0 && fresh.Volume == .3f && fresh.Name == "Bev" && fresh.Full && !fresh.Rumble && fresh.Feats.Count == 1, "");
        string[] goes = ["Cash", "Best", "Story", "Numbers", "Ghosts", "Gnomes", "Won", "Garage", "Broken", "Spray", "Parts", "Property", "Home", "Turf", "Signs", "Staff", "Today", "Yesterday", "DayNo", "Nev", "Evidence", "Anger", "Points", "Clothes", "Boards", "Tallies", "Begun"]; var lost = typeof(Settings).GetProperties().Select(p => p.Name).Where(p => goes.Contains(p) == Settings.Lasting.Contains(p)).ToList(); check("every saved thing is kept or dropped on purpose", lost.Count == 0, string.Join(", ", lost));
        var au = new Audio { Master = .7f, Night = 1, Song = App.TitleTune() }; var pcm = new short[Audio.Rate * 2]; au.Mix(pcm); int quiet = pcm.Max(x => Math.Abs((int)x)); au.Tune = .6f; int peak = 0, clip = 0; double sum = 0; for (int i = 0; i < 28; i++) { au.Mix(pcm); peak = Math.Max(peak, pcm.Max(x => Math.Abs((int)x))); clip += pcm.Count(x => Math.Abs((int)x) > 29500); sum += pcm.Sum(x => (double)x * x) / pcm.Length; } au.Tune = 0; for (int i = 0; i < 2; i++) au.Mix(pcm); check("title music plays and stops", quiet < 500 && peak is > 5000 and < 29500 && clip == 0 && pcm[^4000..].Max(x => Math.Abs((int)x)) < 500, $"off {quiet}, peak {peak}, loudness {Math.Sqrt(sum / 28):0}");
        if (Environment.GetEnvironmentVariable("WAV") is { } wav) { var s2 = App.TitleTune(); File.WriteAllBytes(wav, Enumerable.Range(0, Audio.Rate * 15).SelectMany(_ => BitConverter.GetBytes(s2.Next())).ToArray()); }

        string w = ""; void Sp(params (int x, int y)[] m) { foreach (var (x, y) in m) w = PadInput.Spell(w, new(x, y), 5); } Sp((0, 1), (0, 1), (1, 0), (0, 1), (1, 0)); string abc = w; Sp((-1, 0), (-1, 0), (-1, 0), (-1, 0)); string none = w; for (int i = 0; i < 9; i++) Sp((1, 0)); check("spelling with the D-pad", abc == "Bba" && none == "" && w.Length == 5, $"{abc}, {w}");
        st = default; there = false; bool told = !pad.Poll(dt); there = true; for (int i = 0; i < 240; i++) pad.Poll(dt); check("unplugged and back again", told && pad.Plugged, ""); check("the real thing loads", !OperatingSystem.IsWindows() || new Pad().Library != "none", new Pad().Library);
    }
}

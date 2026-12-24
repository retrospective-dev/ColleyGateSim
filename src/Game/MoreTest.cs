using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// The add-ons, one at a time: `--selftest --more`, or MORE=Wireless for just one.
public static partial class MoreTest
{
    const float dt = 1 / 60f; static Action<string, bool, string> check = null!; static Sim s = null!;
    static void Wait(float t, Controls c = default) { for (int i = 0; i < t * 60; i++) { var q = c; if (i > 0) { q.Use = q.Radio = q.Cab = q.Swap = q.Jump = false; } s.Update(dt, q, false); } }
    static bool Until(Func<bool> done, float most, Func<Controls>? c = null) { for (int i = 0; i < most * 60 && !done(); i++) s.Update(dt, c?.Invoke() ?? default, false); return done(); }
    static void Tap(Controls c) => s.Update(dt, c, false); static void Use() => Tap(new() { Use = true });
    static Vehicle Ride(CarKind k = CarKind.Sports, Vector2? at = null, float yaw = 0) { Foot(); var v = new Vehicle(Models.Spec(k), at ?? s.Pos, yaw, new(1, 0, 0)); v.Snap(s.Map); s.Enter(v); return v; }
    static void Foot() { if (s.Car is { } c) { s.Pos = c.Pos; s.Unpark(c); s.Car = null; } }
    static void Tidy() { s.EndRace(); s.QuitJob(); s.Failed = null; s.Talking = null; s.Ringing = null; s.Heavies.Clear(); s.Heat = 0; s.Wanted = false; s.Police.Clear(); s.Doing = null; s.Hp = 100; Foot(); s.MoveTo(s.Start); Until(() => !s.Frozen, 12); s.Traffic.Cars.Clear(); }
    public static void Run(Action<string, bool, string> c, Sim sim)
    {
        check = c; s = sim; s.Traffic.Target = 0; var only = Environment.GetEnvironmentVariable("MORE"); foreach (var m in typeof(MoreTest).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Where(m => m.Name.StartsWith("T_")).OrderBy(m => m.Name)) if (only == null || only.Split(',').Contains(m.Name[2..])) { Tidy(); m.Invoke(null, null); }
    }
    static float[] Heard(Audio a, float secs) { var o = new List<float>(); var b = new short[2048]; while (o.Count < secs * Audio.Rate) { a.Mix(b); for (int i = 0; i < b.Length; i += 2) o.Add(b[i] / 32768f); } return [.. o]; }
    static float Loud(IEnumerable<float> x) => MathF.Sqrt(x.Average(v => v * v));

    static void T_Chatter()
    {
        var v = Voice.Say("Yow daft lump!", 120, .8f); check("a shout makes a sound", v.Max(MathF.Abs) is > .1f and < 1 && v.All(float.IsFinite) && v.Length > Audio.Rate * .5f, $"{(float)v.Length / Audio.Rate:0.0} s, peak {v.Max(MathF.Abs):0.00}, average {Loud(v):0.000}");
        float Pitch(float hz) { var w = Voice.Say("aaaaaaaa", hz, .1f); int a = w.Length / 3, best = 0; float bs = 0; for (int lag = 120; lag < 700; lag++) { float t = 0; for (int i = 0; i < 4000 && a + i + lag < w.Length; i++) t += w[a + i] * w[a + i + lag]; if (t > bs) { bs = t; best = lag; } } return (float)Audio.Rate / best; } float lo = Pitch(100), hi = Pitch(200); check("deep and high voices differ", hi > lo * 1.6f, $"{lo:0} and {hi:0} Hz");
        var c = s.Add_On<Chatter>(); int n = c.Said; var p = s.People.Extra(s.Pos + new Vector2(2, 0), -Vector2.UnitX); s.People.All.Add(p); Wait(.2f); People.Knock(p, new(3, 3, 0)); Wait(.1f); check("people cry out when hit", c.Said > n, c.Last); s.People.All.Remove(p);
        var a = new Audio(); a.Speak(Voice.Say("Oi! Watch where you're going!", 150, .8f), .8f); var h = Heard(a, 1); check("it reaches the speakers", Loud(h) > .02f && h.Max(MathF.Abs) < .999f, $"{Loud(h):0.000}, peak {h.Max(MathF.Abs):0.00}");
    }
    static void T_Wireless()
    {
        var w = s.Add_On<Wireless>(); foreach (var st in Wireless.Stations) { var l = new List<float>(); foreach (var f in st.Songs) { var g = f(); for (int i = 0; i < Audio.Rate * 16; i++) l.Add(g.Next()); } check($"{st.Name} plays", l.All(float.IsFinite) && Loud(l) is > .03f and < .8f, $"average {Loud(l):0.00}, peak {l.Max(MathF.Abs):0.00}"); }
        Ride(); Wait(1); int was = w.Tuned; var seen = new HashSet<int>(); for (int i = 0; i < 5; i++) { seen.Add(w.Tuned); Tap(new() { Radio = true }); } check("every station and off come round", seen.Count == 5 && w.Tuned == was, $"{seen.Count} positions"); while (w.Tuned < 0) Tap(new() { Radio = true }); Wait(1); check("it plays in a car", s.Audio.Radio > 0 && s.Audio.Airing != null, ""); s.Offend(5); Wait(.5f); check("a chase makes the news", w.Waiting > 0, ""); string b = w.Bulletin(); check("and says where", b.Contains("Police are chasing"), b);
        s.Heat = 0; s.Wanted = false; s.Police.Clear(); w.Bulletin(); s.Raises(new Headline("x")); Until(() => w.Text_ != "", 70); check("the presenter talks between songs", w.Text_ != "", w.Text_); Foot(); Wait(.2f); check("and stops when you get out", s.Audio.Radio == 0, "");
    }
}

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Plays the side stories: `--selftest --tales` (TALE=0..4 for one person, 5 for the last story, 6 and 7 for odd jobs).
public static class TalesTest
{
    public static void Run(Action<string, bool, string> check, Sim s, int only)
    {
        var t = s.Add_On<Tales>(); int people = Tales.All.Length;
        if (only <= 0)
        {
            check("everybody has somewhere to stand", t.Stood.All(l => l != null && !s.NearSchool(l.At) && s.Map.SurfaceAt(l.At) != Surf.Road && s.Map.SurfaceAt(l.Kerb) == Surf.Road), string.Join(", ", t.Stood.Select(l => l == null ? "nowhere" : $"{l.Name} on {s.Map.StreetAt(l.At, out _)}")));
            var l0 = t.Stood[0]!; s.MoveTo(l0.At + l0.Dir * 1.5f); for (int i = 0; i < 5; i++) s.Update(1 / 60f, default, false); s.Update(1 / 60f, new() { Use = true }, false); bool talk = s.Speaker == l0 && s.Talking != null; for (int i = 0; i < 20 && s.Talking != null; i++) s.Hear(); check("walking up and pressing use starts a story", talk && s.Job != null, s.Job?.Job.Name ?? "nothing"); s.QuitJob(); check("giving up loses nothing", t.Told(0) == 0 && s.Job == null, "");
        }
        for (int i = 0; i < people; i++) if (only < 0 || only == i)
        {
            for (int c = 0; c < Tales.All[i].Chapters.Length; c++) { if (Environment.GetEnvironmentVariable("FROM") is { } fr && c < int.Parse(fr)) { t.Give(i, c + 1); continue; } int want = c + 1; if (!One(check, s, t, i, $"{Tales.All[i].Name} {want}", () => t.Told(i) == want)) return; } check($"{Tales.All[i].Name} hands over a link", t.HasLink(i) && t.Income >= Tales.All[i].Daily, $"£{t.Income} a day");
        }
        if (only is < 0 or 5)
        {
            for (int i = 0; i < people; i++) t.Give(i); check("five links open the last story", t.Next(0).n == 100, t.Next(0).c.Title); for (int c = 0; c < Tales.Last.Length; c++) { int want = c + 1; if (!One(check, s, t, 0, $"finale {want}", () => t.Finale == want)) return; }
            check("the fund pays every day", t.Income >= Tales.LastDaily, $"£{t.Income} a day");
        }
        if (only is < 0 or 6 or 7) { for (int i = 0; i < people; i++) t.Give(i); t.Finish(); for (int k = only == 7 ? 1 : 0; k < 14; k += only < 0 ? 1 : 2) { t.Favour(k * 3); int was = t.Favours; One(check, s, t, k % people, $"odd job {k + 1}", () => t.Favours == was + 1); } }
    }
    static bool One(Action<string, bool, string> check, Sim s, Tales t, int i, string label, Func<bool> counted)
    {
        var (c, _) = t.Next(i); bool ok = false; MissionTest.Play((n, good, d) => { ok = good; check(n, good, d); }, s, label, new Job(c.Title, 0, c.Prize, c.Lines, [], c.After), () => t.Stood[i]!, () => { t.Talk(i); while (s.Talking != null) s.Hear(); }, counted); s.QuitJob(); return ok;
    }
}

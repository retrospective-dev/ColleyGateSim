using System.Collections.Concurrent;
namespace Bostin;

/// Turns words into a mumble with the right rhythm and pitch: a buzzing throat through three moving formants, plus hiss for the consonants. No recordings.
public static class Voice
{
    public const float LettersPerSecond = 15;
    static (float a, float b, float c) Vowel(char c) => c switch { 'a' => (760, 1250, 2550), 'e' => (520, 1850, 2550), 'i' => (330, 2250, 2950), 'o' => (500, 880, 2450), 'u' => (340, 900, 2300), 'y' => (320, 2200, 2900), _ => (580, 1250, 2450) };
    /// pitch is in Hz: about 110 for a deep voice and 220 for a high one. Force from 0 to 1 is talking to shouting.
    public static float[] Say(string text, float pitch, float force = .3f, float speed = 1, int seed = 1)
    {
        var bits = new List<(char ch, bool vowel, float len)>(); string t = text.ToLowerInvariant(); bool question = t.EndsWith('?'), shout = t.EndsWith('!');
        for (int i = 0; i < t.Length; i++)
        {
            char c = t[i]; if (c is ' ' or '\'') { if (c == ' ') bits.Add((' ', false, .035f)); continue; } if (c is ',' or '.' or '!' or '?' or ';' or ':') { bits.Add((' ', false, i == t.Length - 1 ? .05f : .22f)); continue; } if (char.IsDigit(c)) { bits.Add(("oueeoiieia"[c - '0'], true, .10f)); bits.Add(('n', false, .05f)); continue; } if (!char.IsLetter(c)) continue;
            bool v = "aeiou".Contains(c) || c == 'y' && i > 0; if (bits.Count > 0 && bits[^1].ch == c) { var l = bits[^1]; bits[^1] = l with { len = MathF.Min(l.len + (v ? .06f : .02f), .5f) }; continue; } if (c == 'h' && bits.Count > 0 && !bits[^1].vowel && bits[^1].ch != ' ') continue; bits.Add((c, v, v ? .085f : "stkpfcxqzh".Contains(c) ? .048f : .055f));
        }
        float total = bits.Sum(b => b.len) / speed; int n = (int)(MathF.Min(total + .06f, 14) * Audio.Rate); var o = new float[n]; uint s = (uint)(seed * 7919 + 17) | 1; float Noise() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xffff) / 32768f - 1; }
        float f1 = 500, f2 = 1300, f3 = 2500, ph = 0, amp = 0, hiss = 0, l1 = 0, b1 = 0, l2 = 0, b2 = 0, l3 = 0, b3 = 0, lp = 0, tilt = 0; int k = 0; float left = bits.Count > 0 ? bits[0].len / speed : 0, wob = seed % 7;
        for (int i = 0; i < n; i++)
        {
            float at = (float)i / Audio.Rate, along = at / MathF.Max(total, .01f); if (left <= 0 && k < bits.Count) { k++; if (k < bits.Count) left += bits[k].len / speed; } left -= 1f / Audio.Rate; var (ch, vow, _) = k < bits.Count ? bits[k] : (' ', false, 0);
            var (g1, g2, g3) = vow ? Vowel(ch) : ch switch { 'm' or 'n' => (280, 1300, 2300), 'l' or 'w' => (380, 1000, 2500), 'r' => (420, 1250, 1650), 'b' or 'p' or 'f' or 'v' => (300, 800, 2300), 'd' or 't' or 's' or 'z' => (300, 1750, 2650), 'k' or 'g' or 'c' => (300, 1500, 2100), _ => (f1, f2, f3) };
            const float q = .0009f; f1 += (g1 - f1) * q; f2 += (g2 - f2) * q; f3 += (g3 - f3) * q; float want = vow ? 1 : "mnlrwvzbdgj".Contains(ch) ? .45f : 0, air = "sfzxchtkpq".Contains(ch) ? ch is 's' or 'z' or 'x' ? .5f : .3f : 0; amp += (want - amp) * .0022f; hiss += (air - hiss) * .004f;
            float up = question ? M.Smooth(.6f, 1, along) * .45f : -.16f * along, tune = 1 + up + (shout ? .30f * MathF.Exp(-along * 2.2f) : 0) + .07f * MathF.Sin(at * 5.1f + wob) + .05f * MathF.Sin(at * 11.3f + wob * 2) + force * .16f; ph += pitch * tune / Audio.Rate; ph -= MathF.Floor(ph);
            // the throat: a sharp closing once a cycle, brighter when shouting
            float open = ph < .62f ? MathF.Sin(ph / .62f * M.Pi) : -.55f * (1 - (ph - .62f) / .38f); tilt += (open - tilt) * (.16f + .5f * force); float noise = Noise(), src = tilt * amp * (1 + .10f * noise) + noise * .05f * amp;
            float F(float hz) => 2 * MathF.Sin(M.Pi * MathF.Min(hz, 5200) / Audio.Rate); float a = F(f1); l1 += a * b1; b1 += a * (src - l1 - .16f * b1); a = F(f2); l2 += a * b2; b2 += a * (src - l2 - .13f * b2); a = F(f3); l3 += a * b3; b3 += a * (src - l3 - .13f * b3);
            lp += (noise - lp) * .55f; float edge = MathF.Min(1, MathF.Min(i / 300f, (n - i) / 900f)); o[i] = MathF.Tanh((b1 * .55f + b2 * .42f + b3 * .20f + (noise - lp) * hiss * .7f) * (1 + force * 1.6f)) * edge * .55f;
        }
        return o;
    }
    /// How long that would take to say, in seconds.
    public static float Length(string text) => MathF.Min(14, .4f + text.Length / LettersPerSecond);
}

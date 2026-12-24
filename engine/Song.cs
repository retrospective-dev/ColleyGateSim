namespace Bostin;

/// A looping tune made of notes, played by a tiny synth: bass, off-beat organ, horn and drums. There are sixteen steps to a bar.
public sealed class Song
{
    readonly float step; readonly (int root, bool minor)[] chords; readonly int[] horn, hold; readonly int hornBars, steps;
    readonly int style; double at; int now = -1; uint seed = 7; float bf, bp, be, bdk = .99990f, bl, of, ol, hf, hp1, hp2, he, hl, hv, kp, ke, se, ce, cl; readonly float[] op = new float[3], on = new float[3]; int left;
    /// chords: one a bar, like "Am F E". horn: bars split by |, each a list of step:length:note such as 0:3:A4.
    /// style: 0 ska, 1 night-drive synth, 2 slow and smooth, 3 rock.
    public Song(float bpm, string chords, string horn, int style = 0)
    {
        this.style = style; bdk = style == 2 ? .99996f : style == 0 ? .99990f : .9998f;
        step = Audio.Rate * 60 / bpm / 4; this.chords = chords.Split(' ').Select(c => (Note(c.TrimEnd('m') + "2"), c.EndsWith('m'))).ToArray(); steps = this.chords.Length * 16; this.horn = new int[steps]; hold = new int[steps]; var bars = horn.Split('|'); hornBars = bars.Length;
        for (int b = 0; b < bars.Length; b++) foreach (var w in bars[b].Split(' ', StringSplitOptions.RemoveEmptyEntries)) { var q = w.Split(':'); int i = b * 16 + int.Parse(q[0]); this.horn[i] = Note(q[2]); hold[i] = int.Parse(q[1]); }
    }
    public static int Note(string s) { int n = "C D EF G A B".IndexOf(s[0]); int i = 1; if (s[i] == '#') { n++; i++; } return n + 12 * (s[i] - '0' + 1); }
    static float Hz(int n) => 440 * MathF.Pow(2, (n - 69) / 12f);
    public void Rewind() { at = 0; now = -1; be = he = ke = se = ce = 0; Array.Clear(on); left = 0; }
    static float Saw(ref float p, float f) { p += f / Audio.Rate; p -= MathF.Floor(p); return p * 2 - 1; }
    public float Next()
    {
        int i = (int)(at / step) % steps; at++; if (at >= step * steps) at -= step * steps;
        if (i != now)
        {
            now = i; int s = i % 16; var (root, minor) = chords[i / 16]; int third = minor ? 3 : 4;
            if (style == 1) { if (s % 2 == 0) { bf = Hz(root + (s % 8 == 6 ? 12 : 0)); be = 1; } on[0] = Hz(root + 24 + (s % 4) switch { 0 => 0, 1 => 7, 2 => 12, _ => 12 + third }); on[1] = on[0] * 1.005f; on[2] = on[0] * .5f; of = .8f; if (s % 4 == 0) { ke = 1; kp = 0; } if (s % 4 == 2) ce = 1; }
            else if (style == 2) { if (s is 0 or 6 or 10) { bf = Hz(root + (s == 6 ? 7 : s == 10 ? 12 : 0)); be = 1; } if (s % 8 == 0) { on[0] = Hz(root + 24 + third); on[1] = Hz(root + 31); on[2] = Hz(root + 24 + (minor ? 10 : 11)); of = 1.1f; } if (s % 4 == 2) ce = .5f; if (s is 0 or 10) { ke = .7f; kp = 0; } }
            else if (style == 3) { if (s % 2 == 0) { bf = Hz(root); be = 1; } if (s % 4 == 0 || s == 6 || s == 14) { on[0] = Hz(root + 12); on[1] = Hz(root + 19); on[2] = Hz(root + 24); of = 1.7f; } if (s % 2 == 0) ce = .8f; }
            else if (s % 4 == 0 || s == 14) { bf = Hz(root + (s switch { 0 => 0, 4 => third, 8 => 7, 12 => minor ? 10 : 9, _ => 7 })); be = 1; }
            if (style == 0 && s % 4 == 2) { on[0] = Hz(root + 24); on[1] = Hz(root + 24 + third); on[2] = Hz(root + 31); of = 1; ce = 1; }
            if (horn[i] > 0) { hf = Hz(horn[i]); left = (int)(hold[i] * step * .92f); hv = 0; }
            if ((style is 0 or 3) && (s is 0 or 8)) { ke = 1; kp = 0; } if (s is 4 or 12) se = style == 2 ? .35f : 1;
        }
        seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; float n = (seed & 0xffff) / 32768f - 1, o = 0;
        be *= bdk; bp += bf / Audio.Rate; bp -= MathF.Floor(bp); bl += ((MathF.Abs(bp * 4 - 2) - 1 + (bp < .5f ? .25f : -.25f)) * be - bl) * .09f; o += bl * .62f;
        of *= .99955f; float c = 0; for (int k = 0; k < 3; k++) { op[k] += on[k] / Audio.Rate; op[k] -= MathF.Floor(op[k]); c += op[k] < .5f ? 1 : -1; } ol += (c * of - ol) * .16f; o += ol * .10f;
        hv += 1f / Audio.Rate; he += ((left-- > 0 ? 1 : 0) - he) * (left > 0 ? .004f : .0012f); float vib = 1 + .006f * MathF.Sin(hv * 34) * MathF.Min(1, hv * 4); hl += ((Saw(ref hp1, hf * vib) + Saw(ref hp2, hf * 1.004f)) * he - hl) * (.05f + .11f * he); o += hl * .17f;
        ke *= .99975f; kp += (42 + 90 * ke * ke) / Audio.Rate; o += MathF.Sin(kp * MathF.Tau) * ke * .45f; se *= .9994f; o += n * se * se * .20f; ce *= .9982f; cl += (n - cl) * .5f; o += (n - cl) * ce * .09f;
        return o;
    }
}

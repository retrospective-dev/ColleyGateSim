using System.Runtime.InteropServices;
namespace Bostin;

/// Procedural sound: every sample is synthesised, there are no audio files. Output is WinMM on Windows, silent elsewhere.
public sealed class Audio : IDisposable
{
    public const int Rate = 44100;
    // targets written by the game thread, smoothed on the audio thread
    public volatile float Rpm, Load, EngineVol, Skid, Wind, Rain, Horn, Master = .7f, Night, Siren, Rotor, Turbo, Tune, Radio, Mouths = 1; public Song? Song; public volatile Song? Airing; float tune, radio, duck; readonly System.Collections.Concurrent.ConcurrentQueue<(float[] s, float vol, bool radio)> queue = new(); readonly List<(float[] s, float vol, bool radio, int at)> talking = new(); public int Spoken;
    /// Plays something made by Voice. Radio voices go through a small speaker and turn the music down.
    public void Speak(float[] s, float vol, bool radio = false) { Interlocked.Increment(ref Spoken); if (queue.Count < 6) queue.Enqueue((s, vol, radio)); }
    /// Cuts off whoever is on the radio.
    public volatile bool Hush; float spk, spk2;
    int steps, thuds; float thudVol; public void Step() => Interlocked.Increment(ref steps); public void Thud(float v) { thudVol = MathF.Min(v, 1); Interlocked.Increment(ref thuds); }
    int shots, booms, pings, coins, beeps, clicks; float shotVol, boomVol, beepHz; public void Shot(float v) { shotVol = v; Interlocked.Increment(ref shots); } public void Boom(float v) { boomVol = v; Interlocked.Increment(ref booms); } public void Ping() => Interlocked.Increment(ref pings); public void Coin() => Interlocked.Increment(ref coins); public void Click() => Interlocked.Increment(ref clicks); public void Beep(float hz) { beepHz = hz; Interlocked.Increment(ref beeps); }
    int shotS, boomS, pingS, coinS, beepS, clickS; float shotE, shotV, shotLp, boomE, boomLp, boomLp2, pingE, pingPh, coinT = 9, coinPh, beepE, beepPh, clickE, siren, sirPh, turbo, turLp;
    float rpm, load, eng, skid, wind, rain, horn, ph, hp1, hp2, lp1, lp2, lpS, bpS, lpW, lpR, stepEnv, thudEnv, thudPh, lpF, bird, birdPh; int sSeen, tSeen; uint seed = 1; double t;
    float rotor, rotPh, rotLp; public volatile int HornKind; float toot, hornT; public void Toot(float secs) => toot = secs; static (float, float) Tune_(float at, params ReadOnlySpan<float> n) { float f = n[(int)at % n.Length]; return at % 1 > .86f ? (0, 0) : (f, f * 1.004f); }
    float Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xffff) / 32768f - 1; }

    public void Mix(short[] b)
    {
        if (Hush) { Hush = false; talking.RemoveAll(q => q.radio); } while (queue.TryDequeue(out var v)) if (talking.Count < 6) talking.Add((v.s, v.vol, v.radio, 0)); var air = Airing;
        for (int i = 0; i < b.Length; i += 2)
        {
            const float k = .0012f; rpm += (Rpm - rpm) * k; load += (Load - load) * k; eng += (EngineVol - eng) * k; skid += (Skid - skid) * .003f; wind += (Wind - wind) * k; rain += (Rain - rain) * k * .2f; horn += (Horn - horn) * .01f; t += 1.0 / Rate;
            float n = Noise();
            // four-cylinder: two firing pulses per revolution, uneven per cylinder, through a load-dependent low-pass
            ph += rpm / 60 / Rate; ph -= MathF.Floor(ph); float e = 0;
            for (int c = 0; c < 4; c++) { float p = ph * .5f * 4 + c * .97f; p -= MathF.Floor(p / 4) * 4; if (p < 1) e += MathF.Exp(-p * 5) * MathF.Sin(p * 9.4f) * (1 + c * .13f); }
            e += MathF.Sin(ph * M.Tau * 2) * .35f + n * .05f * load; float cut = .05f + load * .16f + rpm * .00002f; lp1 += (e - lp1) * cut; lp2 += (lp1 - lp2) * MathF.Min(cut * 1.6f, 1); float s = lp2 * eng * (.55f + load * .6f) * 1.1f;
            // tyre squeal: resonant band around 900 Hz
            float f = .13f + .02f * MathF.Sin((float)(t * 31)); lpS += f * bpS; bpS += f * (n - lpS - .12f * bpS); s += bpS * skid * .16f;
            lpW += (n - lpW) * (.02f + wind * .05f); s += lpW * wind * .5f; lpR += (n - lpR) * .5f; s += (n - lpR) * rain * .16f;
            if (toot > 0) { toot -= 1f / Rate; Horn = toot > 0 ? 1 : 0; } if (horn < .01f) hornT = 0; if (horn > .001f) { hornT += 1f / Rate; var (h1, h2) = HornKind switch { 1 => (185f, 233f), 2 => (hornT * 3 % 1 < .5f ? 620f : 440f, hornT * 3 % 1 < .5f ? 625f : 444f), 3 => Tune_(hornT * 7, 392, 392, 392, 523, 523, 659, 659, 659, 392, 392, 392, 523, 523, 659, 659, 0), 4 => Tune_(hornT * 5, 659, 784, 1047, 784, 659, 784, 523, 523, 587, 659, 587, 523, 494, 523, 392, 0), 5 => (700f, 705f), _ => (420f, 510f) }; hp1 += h1 / Rate; hp2 += h2 / Rate; hp1 -= MathF.Floor(hp1); hp2 -= MathF.Floor(hp2); s += ((hp1 < .5f ? 1 : -1) + (hp2 < .5f ? 1 : -1)) * horn * .11f; }
            if (sSeen != steps) { sSeen = steps; stepEnv = 1; } stepEnv *= .9985f; lpF += (n - lpF) * .12f; s += lpF * stepEnv * stepEnv * .5f;
            if (tSeen != thuds) { tSeen = thuds; thudEnv = thudVol; thudPh = 0; } thudEnv *= .99975f; thudPh += (45 + 70 * thudEnv) / Rate; s += (MathF.Sin(thudPh * M.Tau) * .8f + n * .5f * thudEnv) * thudEnv;
            // a crack, then a low thump behind it
            if (shotS != shots) { shotS = shots; shotE = 1; shotV = shotVol; } if (shotE > .0005f) { shotE *= .99965f - .0002f * (1 - shotV); shotLp += (n - shotLp) * (.10f + .55f * shotE * shotE); float cr = shotE * shotE * shotE; s += (shotLp * shotE * 1.1f + n * cr * .5f + MathF.Sin(shotE * 90) * cr * .6f) * shotV * .75f; }
            if (boomS != booms) { boomS = booms; boomE = 1; } if (boomE > .0005f) { boomE *= .99996f; boomLp += (n - boomLp) * (.015f + .12f * boomE * boomE); boomLp2 += (boomLp - boomLp2) * .2f; s += (boomLp2 * 4.2f + MathF.Sin(boomE * 160) * .5f * boomE) * boomE * boomE * boomVol; }
            if (pingS != pings) { pingS = pings; pingE = 1; } pingE *= .9993f; if (pingE > .001f) { pingPh += (2300 + 900 * pingE) / Rate; pingPh -= MathF.Floor(pingPh); s += MathF.Sin(pingPh * M.Tau) * pingE * pingE * .10f; }
            if (coinS != coins) { coinS = coins; coinT = 0; } if (coinT < .4f) { coinT += 1f / Rate; coinPh += (coinT < .07f ? 988 : 1319) / Rate; coinPh -= MathF.Floor(coinPh); s += (coinPh < .5f ? 1 : -1) * .07f * MathF.Exp(-coinT * 9); }
            if (beepS != beeps) { beepS = beeps; beepE = 1; } beepE *= .99985f; if (beepE > .01f) { beepPh += beepHz / Rate; beepPh -= MathF.Floor(beepPh); s += MathF.Sin(beepPh * M.Tau) * beepE * .16f; } if (clickS != clicks) { clickS = clicks; clickE = 1; } clickE *= .995f; s += n * clickE * clickE * .15f;
            rotor += (Rotor - rotor) * k; if (rotor > .002f) { rotPh += 11.5f / Rate; rotPh -= MathF.Floor(rotPh); float chop = MathF.Exp(-rotPh * 7); rotLp += (Noise() - rotLp) * .09f; s += (rotLp * (.25f + chop * 1.6f) + MathF.Sin(rotPh * M.Tau * 4) * chop * .5f) * rotor * rotor * .30f; }
            siren += (Siren - siren) * k; if (siren > .002f) { sirPh += (float)(850 + 330 * Math.Sin(t * 2 * Math.PI * (t % 9 < 5 ? .55 : 3.2))) / Rate; sirPh -= MathF.Floor(sirPh); s += MathF.Sin(sirPh * M.Tau + .6f * MathF.Sin(sirPh * M.Tau * 2)) * siren * siren * .13f; }
            turbo += (Turbo - turbo) * .002f; turLp += (n - turLp) * .16f; s += turLp * turbo * .45f;
            // the odd sparrow in daylight
            if (Night < .5f && rain < .2f) { double q = t % 7.3; bird = q < .5 && (int)(t / 7.3 * 1.7) % 2 == 0 ? .018f * MathF.Max(0, MathF.Sin((float)q * 75)) : 0; birdPh += (3300 + 900 * MathF.Sin((float)q * 47)) / Rate; birdPh -= MathF.Floor(birdPh); s += MathF.Sin(birdPh * M.Tau) * bird * (1 - eng); }
            tune += (Tune - tune) * .00012f; if (Song != null && (tune > .002f || Tune > 0)) s += Song.Next() * tune;
            float mouth = 0, set = 0; for (int q = talking.Count - 1; q >= 0; q--) { var v = talking[q]; if (v.radio) set += v.s[v.at] * v.vol; else mouth += v.s[v.at] * v.vol; if (++v.at >= v.s.Length) talking.RemoveAt(q); else talking[q] = v; }
            s += mouth * Mouths; radio += (Radio - radio) * .0006f; duck += ((set != 0 ? .28f : 1) - duck) * .0002f; if (radio > .002f || Radio > 0) { float r = (air != null ? air.Next() * duck : 0) + set * 1.3f; spk += (r - spk) * .42f; spk2 += (spk - spk2) * .02f; s += (spk - spk2) * radio; }
            s *= Master; s = MathF.Tanh(s); b[i] = b[i + 1] = (short)(s * 30000);
        }
    }

    // ---- WinMM output
    [StructLayout(LayoutKind.Sequential)] struct Fmt { public ushort Tag, Ch; public uint Rate, Bps; public ushort Align, Bits, Cb; }
    [StructLayout(LayoutKind.Sequential)] struct Hdr { public nint Data; public uint Len, Rec; public nint User; public uint Flags, Loops; public nint Next, Res; }
    [DllImport("winmm")] static extern int waveOutOpen(out nint h, uint dev, ref Fmt f, nint cb, nint inst, uint flags);
    [DllImport("winmm")] static extern int waveOutPrepareHeader(nint h, nint hdr, int size);
    [DllImport("winmm")] static extern int waveOutUnprepareHeader(nint h, nint hdr, int size);
    [DllImport("winmm")] static extern int waveOutWrite(nint h, nint hdr, int size);
    [DllImport("winmm")] static extern int waveOutReset(nint h);
    [DllImport("winmm")] static extern int waveOutClose(nint h);
    Thread? th; volatile bool run; public string Status = "off";
    public void Start()
    {
        if (!OperatingSystem.IsWindows()) { Status = "no audio output on this OS"; return; }
        run = true; th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "audio" }; th.Start();
    }
    unsafe void Loop()
    {
        try
        {
            var f = new Fmt { Tag = 1, Ch = 2, Rate = Rate, Bits = 16, Align = 4, Bps = Rate * 4 }; int r = waveOutOpen(out nint h, uint.MaxValue, ref f, 0, 0, 0); if (r != 0) { Status = "waveOutOpen error " + r; return; }
            const int N = 5, Frames = 1024; int bytes = Frames * 4, hs = Marshal.SizeOf<Hdr>(); var buf = new short[Frames * 2]; var hd = new nint[N]; Status = "playing";
            for (int i = 0; i < N; i++) { hd[i] = Marshal.AllocHGlobal(hs); *(Hdr*)hd[i] = new Hdr { Data = Marshal.AllocHGlobal(bytes), Len = (uint)bytes }; waveOutPrepareHeader(h, hd[i], hs); ((Hdr*)hd[i])->Flags |= 1; }
            while (run)
            {
                bool any = false;
                for (int i = 0; i < N; i++) { var p = (Hdr*)hd[i]; if ((Volatile.Read(ref p->Flags) & 1) == 0) continue; Mix(buf); Marshal.Copy(buf, 0, p->Data, buf.Length); p->Flags &= ~1u; waveOutWrite(h, hd[i], hs); any = true; }
                if (!any) Thread.Sleep(4);
            }
            waveOutReset(h); for (int i = 0; i < N; i++) { waveOutUnprepareHeader(h, hd[i], hs); Marshal.FreeHGlobal(((Hdr*)hd[i])->Data); Marshal.FreeHGlobal(hd[i]); } waveOutClose(h);
        }
        catch (Exception e) { Status = "failed: " + e.Message; }
    }
    public void Dispose() { run = false; th?.Join(500); }
}

using System.Runtime.InteropServices;
namespace ColleyGate.Engine;

/// Procedural sound: every sample is synthesised, there are no audio files. Output is WinMM on Windows, silent elsewhere.
public sealed class Audio : IDisposable
{
    public const int Rate = 44100;
    // targets written by the game thread, smoothed on the audio thread
    public volatile float Rpm, Load, EngineVol, Skid, Wind, Rain, Horn, Master = .7f, Night;
    int steps, thuds; float thudVol; public void Step() => Interlocked.Increment(ref steps); public void Thud(float v) { thudVol = MathF.Min(v, 1); Interlocked.Increment(ref thuds); }
    float rpm, load, eng, skid, wind, rain, horn, ph, hp1, hp2, lp1, lp2, lpS, bpS, lpW, lpR, stepEnv, thudEnv, thudPh, lpF, bird, birdPh; int sSeen, tSeen; uint seed = 1; double t;
    float Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xffff) / 32768f - 1; }

    public void Mix(short[] b)
    {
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
            if (horn > .001f) { hp1 += 420f / Rate; hp2 += 510f / Rate; hp1 -= MathF.Floor(hp1); hp2 -= MathF.Floor(hp2); s += ((hp1 < .5f ? 1 : -1) + (hp2 < .5f ? 1 : -1)) * horn * .11f; }
            if (sSeen != steps) { sSeen = steps; stepEnv = 1; } stepEnv *= .9985f; lpF += (n - lpF) * .12f; s += lpF * stepEnv * stepEnv * .5f;
            if (tSeen != thuds) { tSeen = thuds; thudEnv = thudVol; thudPh = 0; } thudEnv *= .99975f; thudPh += (45 + 70 * thudEnv) / Rate; s += (MathF.Sin(thudPh * M.Tau) * .8f + n * .5f * thudEnv) * thudEnv;
            // the odd sparrow in daylight
            if (Night < .5f && rain < .2f) { double q = t % 7.3; bird = q < .5 && (int)(t / 7.3 * 1.7) % 2 == 0 ? .018f * MathF.Max(0, MathF.Sin((float)q * 75)) : 0; birdPh += (3300 + 900 * MathF.Sin((float)q * 47)) / Rate; birdPh -= MathF.Floor(birdPh); s += MathF.Sin(birdPh * M.Tau) * bird * (1 - eng); }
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

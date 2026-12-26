using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Poses the people in `Folk` and picks what each of them is wearing.
public sealed partial class App
{
    struct Pose { public float Wind; public bool Guard, Aim, Up, Talk, Wheel, Sit, Jump, Roof; public float Pitch, Tilt, Lift, Punch, Kick, Seed; public int Gun; public Getup? As; public Matrix4x4? Seat; public Matrix4x4 Rest; public Vector3 Hold; }
    Dictionary<(char part, int kind, int level), SkinnedMesh> folk = new();
    static readonly Task<Dictionary<(char, int, int), Folk.Baked>> sculpting = Task.Run(Folk.All);
    void FolkMeshes() { foreach (var (k, b) in sculpting.Result) folk[k] = new(b.V, b.I); }
    static Matrix4x4 RX(float a) => Matrix4x4.CreateRotationX(a); static Matrix4x4 RY(float a) => Matrix4x4.CreateRotationY(a); static Matrix4x4 RZ(float a) => Matrix4x4.CreateRotationZ(a); static Matrix4x4 Tr(float x, float y, float z) => Matrix4x4.CreateTranslation(x, y, z); static Matrix4x4 Tr(Vector3 v) => Matrix4x4.CreateTranslation(v);
    static readonly Vector3[] Eyes = [new(.36f, .19f, .08f), new(.10f, .42f, .78f), new(.16f, .52f, .26f), new(.55f, .34f, .10f), new(.28f, .38f, .46f)];
    readonly Matrix4x4[] joint = new Matrix4x4[Folk.Count], skinB = new Matrix4x4[Folk.Count];

    /// Hip and knee angles that put an ankle at a point, forward and below the hip, with the knee to the front.
    static (float hip, float knee) Reach(float fwd, float down)
    {
        const float a = Folk.ThighLen, b = Folk.ShinLen; float d = M.Clamp(MathF.Sqrt(fwd * fwd + down * down), .30f, (a + b) * .9985f); float k = M.Pi - MathF.Acos(M.Clamp((a * a + b * b - d * d) / (2 * a * b), -1, 1)); return (MathF.Atan2(fwd, down) + MathF.Acos(M.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1)), k);
    }
    /// Where a foot is through a step: how far forward, how high, and how its sole is tipped.
    static (float fwd, float up, float tip, float toe) Step(float u, float stance, float stride, float lift, bool run)
    {
        u -= MathF.Floor(u); if (u < stance) { float t = u / stance, off = M.Smooth(.62f, 1, t), on = 1 - M.Smooth(0, .20f, t); return (stride * (1 - 2 * t), .085f * off * (run ? 1.2f : 1), -.75f * off + .28f * on * (run ? .3f : 1), .65f * off); }
        float s = (u - stance) / (1 - stance), e = s * s * (3 - 2 * s), arc = MathF.Sin(s * M.Pi); return (-stride + 2 * stride * e, .085f * (1 - M.Smooth(0, .5f, s)) * (run ? 1.2f : 1) + lift * arc, M.Lerp(-.75f, .28f, M.Smooth(.1f, .9f, s)) * (run ? 1.15f : 1), .65f * (1 - M.Smooth(0, .3f, s)));
    }

    /// Cartoon proportions, worked in as each joint is posed so nothing stretches: bigger head, hands and feet, wide shoulders, narrow waist.
    const float Big = 1.27f, Paw = 1.42f, Boot = 1.34f, Shoulder = 1.13f, Waist = .90f, Forearm = 1.22f;
    void Figure(Vector2 p, float y, float yaw, float ph, float amp, float sc, Vector3 skin, Vector3 top, Vector3 legs, Vector3 hr, bool run = false, int style = 0, Pose po = default)
    {
        bool down = po.Tilt != 0, cop = style >= 100, hero = !cop && po.Seed == 0; var gu = po.As ?? sim.Look; if (po.Seed == 0) { skin = Getup.Skins[gu.Skin]; hr = Getup.HairCols[gu.HairCol]; } if (po.Lift > 0 || down) amp = MathF.Max(amp, .8f); y += po.Lift - (down ? .42f * MathF.Abs(MathF.Sin(po.Tilt)) : 0); int pick = (int)MathF.Abs(po.Seed * 37), sort = style % 100;
        float build = cop ? 1.07f : hero ? gu.Build switch { 0 => .93f, 2 => 1.14f, _ => 1 } : (pick % 5) switch { 0 => 1.13f, 1 => .94f, 2 => 1.04f, 3 => .97f, _ => 1 }, tall = cop ? 1.02f : hero ? 1 : (pick / 5 % 4) switch { 0 => .96f, 1 => 1.04f, 2 => 1.01f, _ => 1 };
        var root = Matrix4x4.CreateScale(sc * tall) * (po.Seat is { } seat ? Tr(0, -.90f * sc * tall, 0) * seat : (down ? Tr(0, -.6f, 0) * RX(po.Tilt) * Tr(0, .6f, 0) : Matrix4x4.Identity) * RY(-yaw) * Tr(p.X, y, p.Y));
        float dist = Vector3.Distance(root.Translation, eye); int lv = dist < 7.5f ? 0 : dist < 24 ? 1 : 2; bool moving = amp > .02f && !po.Sit && !po.Jump && !down; float a1 = MathF.Min(amp, 1), sn = MathF.Sin(ph), t0 = time + po.Seed * 1.7f, breathe = MathF.Sin(t0 * 1.9f);
        // ---- trunk
        float lean = po.Jump ? -.12f : run ? -.24f : po.Up ? .05f : -.035f * a1, twist = po.Aim || po.Sit ? 0 : sn * (run ? .34f : .16f) * a1; if (po.Punch > 0) twist = .75f * MathF.Sin(MathF.Min(po.Punch, 1) * M.Pi); if (po.Aim) twist = po.Gun is 2 or 3 ? .32f : .16f;
        float idle = moving || po.Aim || po.Sit || down || po.Jump ? 0 : 1, shift = idle * MathF.Sin(t0 * .45f), bounce = run ? .030f * MathF.Cos(ph * 2) * a1 - .050f * a1 : .012f * MathF.Cos(ph * 2) * a1 - .026f * a1, drop = po.Sit || down ? 0 : po.Jump ? .02f : bounce - .012f - .004f * MathF.Abs(shift), sway = po.Sit || down ? 0 : (run ? .010f : .018f) * -sn * a1 * 0 + .014f * shift + (moving ? .016f * MathF.Cos(ph) * a1 : 0);
        var J = Folk.J; joint[Folk.Pelvis] = RZ(moving ? .05f * MathF.Cos(ph) * a1 : .025f * shift) * RY(-twist * .45f) * Tr(sway, J[0].Y + drop, 0) * root; joint[Folk.Spine] = RX(lean * .45f) * RZ(-.030f * shift) * RY(twist * .65f) * Tr(J[1] - J[0]) * joint[0]; joint[Folk.Chest] = RX(lean * .55f + breathe * .010f) * RY(twist * .80f) * Tr(J[2] - J[1]) * joint[1];
        float look = idle * .38f * MathF.Sin(t0 * .31f) * M.Smooth(.2f, .8f, MathF.Abs(MathF.Sin(t0 * .17f))), nod = po.Aim ? po.Pitch * .6f : po.Up ? .16f : po.Talk ? .06f * MathF.Sin(t0 * 3.1f) : 0; joint[Folk.Neck] = RX(-lean * .45f + nod * .4f) * RY(-twist * .5f + look * .4f) * Tr(J[3] - J[2]) * joint[2]; joint[Folk.Head] = RX(-lean * .45f + nod * .6f) * RZ(po.Talk ? .05f * MathF.Sin(t0 * 2.3f) : 0) * RY(-twist * .5f + look * .6f) * Tr(J[4] - J[3]) * joint[3];
        Matrix4x4 held = default; for (int s = 1; s >= 0; s--) // the right hand first, since it holds things the left one steadies
        {
            int k = s * 2 - 1, A = Folk.Arm + s * 6, L = Folk.Leg + s * 4; float legSn = sn * k;
            // ---- leg
            float hip, knee, foot, toe = 0, splay = k * .045f; if (po.Sit) { hip = 1.32f; knee = 1.05f; foot = .1f; splay = k * .10f; } else if (po.Jump) { hip = k > 0 ? 1.15f : -.20f; knee = k > 0 ? 1.55f : .80f; foot = -.45f; } else if (down) { hip = .25f * k + .3f; knee = .5f + .3f * k; foot = -.3f; }
            else
            {
                float st = run ? .40f : .60f; var (f, up, tip, tb) = moving ? Step(ph / M.Tau - .25f + (k < 0 ? .5f : 0), st, (run ? .43f : .36f) * a1, (run ? .20f : .075f) * a1, run) : (k * .035f, 0, 0, 0); (hip, knee) = Reach(f - (run ? -.02f : 0), J[L].Y + drop - J[L + 2].Y - up); foot = tip * a1; toe = tb * a1; foot -= hip - knee;
            }
            joint[L] = RX(hip) * RZ(splay) * Tr(J[L].X + sway, J[L].Y + drop, 0) * root; joint[L + 1] = RX(-knee) * Tr(J[L + 1] - J[L]) * joint[L]; joint[L + 2] = RX(foot) * RZ(-splay) * Tr(J[L + 2] - J[L + 1]) * joint[L + 1]; joint[L + 3] = RX(toe) * Tr((J[L + 3] - J[L + 2]) * Boot + new Vector3(0, (Boot - 1) * J[L + 2].Y, 0)) * joint[L + 2];
            // ---- arm, worked out as if hanging straight down
            float raise = moving ? -legSn * (run ? .95f : .42f) * a1 : .04f * breathe * .4f, outw = k * (run ? .20f : .135f), bend = run ? 1.55f + .25f * legSn : .26f + .20f * MathF.Max(0, -legSn) * a1, roll = 0, curl = .50f, tips = .45f, wrist = 0; bool two = po.Gun is 2 or 3, armed = po.Gun > 0;
            if (po.Aim && (k > 0 || two)) { if (k > 0) { raise = M.Pi / 2 + po.Pitch - (two ? .42f : .02f) + po.Kick * .22f - lean; outw = two ? .02f : -.13f; bend = two ? .46f : .06f; } else { raise = M.Pi / 2 + po.Pitch - .20f + po.Kick * .18f - lean; outw = .52f; bend = .34f; } curl = 1.35f; tips = 1.3f; }
            else if (po.Wind > 0) { raise = k > 0 ? po.Gun == 4 ? 2.7f : .15f - .5f * po.Wind : .9f; bend = k > 0 ? po.Gun == 4 ? .9f : 2.1f : 1.9f; outw = k > 0 ? .34f : -.1f; curl = 1.5f; tips = 1.5f; }
            else if (po.Guard) { raise = 1.12f; bend = 2.15f; outw = -k * .20f; curl = 1.5f; tips = 1.5f; }
            else if (po.Punch > 0) { float h = MathF.Sin(MathF.Min(po.Punch, 1) * M.Pi); raise = k > 0 ? M.Lerp(.6f, 1.52f, h) : .75f; bend = k > 0 ? M.Lerp(1.9f, .12f, h) : 2.05f; outw = k > 0 ? -.10f * h : -.12f; curl = 1.5f; tips = 1.5f; }
            else if (po.Up) { raise = 2.75f + .10f * MathF.Sin(ph * 2 + k); outw = -k * .34f; bend = .30f; curl = .1f; tips = .1f; }
            else if (po.Sit) { raise = .98f; outw = -k * .07f; bend = .52f; curl = 1.25f; tips = 1.1f; } else if (po.Jump) { raise = k > 0 ? -.75f : 1.45f; outw = k * .42f; bend = .9f; } else if (down) { bool flying = po.Lift > .05f, back = po.Tilt > 0; raise = flying ? 1.6f + .5f * k : back ? -.10f : 2.55f + .2f * k; outw = flying || back ? k * .75f : -k * .45f; bend = flying ? .35f : back ? .25f : .8f; curl = .2f; }
            else if (po.Talk) { float g = MathF.Sin(t0 * 2.6f + k), g2 = MathF.Sin(t0 * 1.7f + k * 2); raise = k > 0 ? .55f + .22f * g : .30f + .14f * g2; outw = k * .16f; bend = 1.35f + .28f * g2; roll = -k * .5f; curl = .25f; tips = .2f; }
            else if (po.Wheel) { raise = 1.05f; bend = .5f; curl = 1.2f; tips = 1.1f; } else if (run) { curl = 1.15f; tips = 1.2f; } if (armed && k > 0 && !po.Aim) { curl = 1.35f; tips = 1.3f; bend += .12f; }
            var U = RZ(-k * Folk.Slope); var Un = RZ(k * Folk.Slope); Matrix4x4 In(Matrix4x4 m) => U * m * Un; float shrug = .10f * MathF.Max(0, raise - 1.2f) + .025f * a1 * MathF.Abs(sn) * (run ? 1 : .4f);
            joint[A] = RZ(k * shrug * 1.6f) * RY(-raise * k * .06f) * Tr((J[A] - J[Folk.Chest]) * new Vector3(Shoulder, 1, 1)) * joint[Folk.Chest]; Vector3? grab = null; float flare = 0;
            if (po.Aim && k < 0 && two) { grab = Vector3.Transform(po.Gun == 2 ? new Vector3(.030f, -.300f, .030f) : new Vector3(.030f, -.115f, .075f), held); flare = .35f; } else if (po.Wheel && po.Seat != null) { grab = Vector3.Transform(po.Hold + new Vector3(k * .160f, .030f, .035f), po.Rest); flare = .30f; }
            var turn = RX(raise) * RZ(outw); if (grab is { } g0 && Matrix4x4.Invert(joint[A], out var inv))
            { // bend the elbow until the palm is there
                var t = Vector3.Transform(g0, inv) - (J[A + 1] - J[A]); const float ua = Folk.UpperLen, fa = Folk.ForeLen + .055f; float d = M.Clamp(t.Length(), .16f, (ua + fa) * .995f); bend = M.Pi - MathF.Acos(M.Clamp((ua * ua + fa * fa - d * d) / (2 * ua * fa), -1, 1)); float own = MathF.Atan2(fa * MathF.Sin(bend), ua + fa * MathF.Cos(bend)), th = MathF.Acos(M.Clamp(-t.Y / t.Length(), -1, 1)); var ax = Vector3.Normalize(t); turn = RX(th - own) * RY(MathF.Atan2(-t.X, -t.Z)) * Matrix4x4.CreateFromAxisAngle(ax, -k * flare); curl = 1.30f; tips = 1.25f;
            }
            joint[A + 1] = U * turn * Tr(J[A + 1] - J[A]) * joint[A]; joint[A + 2] = In(RX(bend)) * Tr(J[A + 2] - J[A + 1]) * joint[A + 1]; joint[A + 3] = In(RY(roll) * RX(wrist)) * Tr(J[A + 3] - J[A + 2]) * joint[A + 2];
            joint[A + 4] = In(RZ(-k * curl)) * Tr((J[A + 4] - J[A + 3]) * Paw) * joint[A + 3]; joint[A + 5] = In(RZ(-k * tips)) * Tr((J[A + 5] - J[A + 4]) * Paw) * joint[A + 4]; if (k > 0 && armed) { held = Matrix4x4.CreateScale(1.45f) * (po.Aim ? Matrix4x4.Identity : RX(.12f)) * Tr(-.012f, -.092f, -.004f) * Un * joint[A + 3]; gunM[po.Gun - 1].Add(held, new(1, 1, 1, 0)); }
        }
        // ---- stout or slight, without changing the length of anything
        var wide = Matrix4x4.CreateScale(build, 1, build); for (int i = 0; i < Folk.Count; i++) { int leg = i >= Folk.Leg ? (i - Folk.Leg) % 4 : -1, arm = leg < 0 && i >= Folk.Arm ? (i - Folk.Arm) % 6 : -1; skinB[i] = Tr(-J[i]) * (i == Folk.Chest ? Matrix4x4.CreateScale(build * Shoulder, 1, build * 1.05f) : i == Folk.Spine ? Matrix4x4.CreateScale(build * Waist, 1, build * .95f) : i == Folk.Pelvis || leg is 0 or 1 ? wide : i == Folk.Head ? (po.Roof ? Matrix4x4.CreateScale(1.10f, .98f, 1.10f) : Matrix4x4.CreateScale(Big)) : leg >= 2 ? Matrix4x4.CreateScale(Boot) * (leg == 2 ? Tr(0, (Boot - 1) * J[i].Y, 0) : Matrix4x4.Identity) : arm >= 3 ? Matrix4x4.CreateScale(Paw) : arm == 2 ? Matrix4x4.CreateScale(Forearm, 1, Forearm) : Matrix4x4.Identity) * joint[i]; }
        int at = rend.Skeletons.Add(skinB); static Vector4 T(Vector3 v) => new(v, 0); void Wear(char part, int kind, Vector4 tint, Vector4 a = default, Vector4 b = default) => folk[(part, kind, lv)].Add(at, tint, a, b);

        // ---- what they have on
        bool coated = !cop && sort > 5; int outfit = cop ? Folk.Uniform : hero ? gu.Top : coated ? Folk.Overcoat : pick % 5; Wear('t', outfit, T(top)); if (outfit == Folk.Tee) Wear('a', 0, T(skin)); Wear('b', cop ? Folk.Kit : (hero ? gu.Legs == 1 : outfit == Folk.Hoodie && pick % 2 == 0) ? Folk.Joggers : Folk.Jeans, T(legs)); Wear('p', 0, T(skin));
        Vector3 shoes = cop ? new(.035f, .035f, .045f) : hero ? gu.ShoeTint : coated ? pick % 3 == 0 ? new(.20f, .10f, .05f) : new(.045f, .04f, .05f) : (pick / 3 % 6) switch { 0 => new(.75f, .10f, .07f), 1 => new(.05f, .05f, .06f), 2 => new(.80f, .78f, .72f), 3 => new(.08f, .20f, .52f), 4 => new(.12f, .40f, .22f), _ => new(.36f, .20f, .09f) }; Wear('s', cop || coated || hero && gu.Shoe == 1 ? 1 : 0, T(shoes));
        int hair = cop ? Folk.Cop : hero ? gu.Kind : (sort % 6) switch { 1 => pick % 2 == 0 ? Folk.Long : Folk.Bob, 4 => (pick % 3) switch { 0 => Folk.Bun, 1 => Folk.Tail, _ => Folk.Curls }, 3 => pick % 2 == 0 ? Folk.Quiff : Folk.Parting, 0 => (pick % 3) switch { 0 => Folk.Crop, 1 => Folk.Spikes, _ => Folk.Parting }, var h => h }; bool hatted = hair is Folk.Beanie or Folk.Baseball; Wear('d', hair, hatted ? T(Vector3.Lerp(top, new(.5f), .15f) * .8f + new Vector3(.03f)) : T(hr));
        bool chap = hair is Folk.Quiff or Folk.Crop or Folk.Parting or Folk.Beanie or Folk.Baseball or Folk.Spikes; int head = cop ? 1 : hero ? gu.Head : chap ? pick / 7 % 3 : pick % 2 * 2;
        int face = down || po.Lift > .3f ? 4 : po.Up ? 3 : po.Aim || po.Punch > 0 ? 5 : run && !hero && !cop ? 2 : po.Talk && MathF.Sin(t0 * .9f) > .4f ? 2 : 0; float bk = (t0 % 3.7f) / .16f, blink = bk < 1 ? MathF.Sin(bk * M.Pi) : 0, mouth = po.Talk ? MathF.Max(0, MathF.Sin(t0 * 11) * .6f + MathF.Sin(t0 * 17.3f) * .4f) : run ? .45f : 0;
        static float Pack(Vector3 c) => MathF.Round(M.Clamp(c.X, 0, 1) * 255) + MathF.Round(M.Clamp(c.Y, 0, 1) * 255) * 256 + MathF.Round(M.Clamp(c.Z, 0, 1) * 255) * 65536; Wear('h', head, new(skin, Pack(hr)), new(blink, face, mouth, M.Clamp(look * 2.2f, -.8f, .8f)), T(po.Seed == 0 ? Getup.EyeCols[gu.Eyes] : Eyes[pick % Eyes.Length]));
        if (hero && gu.Extra > 0 && lv < 2) { int x = gu.Extra - 1; if (x != Folk.Pack || po.Seat == null) Wear('x', x, T(x == Folk.Pack ? new(.12f, .30f, .34f) : hr)); }
        if (!hero && !cop && lv < 2) { int x = pick / 15 % 9; if (x is 0 or 1) Wear('x', Folk.Specs, T(hr)); if (chap && x is 2 or 6) Wear('x', Folk.Beard, T(hr)); if (chap && x is 3) Wear('x', Folk.Tash, T(hr)); if (x is 4 && !hatted && hair != Folk.Curls) Wear('x', Folk.Cans, T(hr)); if (x is 5 && po.Seat == null && outfit != Folk.Overcoat) Wear('x', Folk.Pack, T(new Vector3(top.Z, top.X, top.Y) * .8f + new Vector3(.05f))); }
    }
    /// People on a plain sky for a good look at them: `--scene studio --pick n`.
    InstancedMesh? signBoard;
    void Studio()
    {
        foreach (var v in Showroom) DrawCar(v, false, false, true);
        if (stage == "signs") { var m = new MeshBuilder(); int k = 0; foreach (var e in Emblems.All) { Emblems.Stamp(m, e, new((k % 10 - 4.5f) * 1.25f, 403.3f - k / 10 * 1.35f, 0), Vector3.Transform(Vector3.UnitX, Matrix4x4.CreateRotationY(-.45f)), 1); k++; } signBoard ??= new(m); signBoard.Items.Clear(); signBoard.Add(Matrix4x4.Identity, new(1, 1, 1, 0)); }
        if (stage != "studio") return; float Y = 400; var r = new Random(5); int n = stageGoalCar; void One(float x, float yaw, float seed, int style, Pose q = default, float ph = 0, float amp = 0, bool run = false) { var rr = new Random((int)(seed * 77) + 1); q.Seed = seed; bool h = seed == 0; Figure(new(x, 0), Y, yaw, ph, amp, 1, h ? new(.88f, .69f, .57f) : People.Skins[rr.Next(5)], style >= 100 ? new(.80f, .92f, .12f) : h ? sim.TopNow : People.Clothes[rr.Next(People.Clothes.Length)], style >= 100 ? new(.07f, .08f, .13f) : h ? sim.LegsNow : People.Trousers[rr.Next(6)], h ? new(.16f, .1f, .06f) : People.Hairs[rr.Next(6)], run, style, q); }
        switch (n)
        {
            case 0: for (int i = 0; i < 4; i++) One(i * 1.05f - 1.575f, new[] { M.Pi, M.Pi - .75f, M.Pi / 2, 0 }[i], 0, 0); break; case 1: for (int i = 0; i < 6; i++) One(i * .78f - 1.95f, M.Pi + (i % 2 == 0 ? .25f : -.25f), 1.13f + i * .41f, i); break; case 2: for (int i = 0; i < 6; i++) One(i * .78f - 1.95f, M.Pi, 3.91f + i * .73f, i == 5 ? 100 : i + 6); break;
            case 3: for (int i = 0; i < 6; i++) One(i * .85f - 2.12f, M.Pi / 2, 0, 0, default, i * M.Tau / 6, 1); break; case 4: for (int i = 0; i < 6; i++) One(i * .95f - 2.37f, M.Pi / 2, 0, 0, default, i * M.Tau / 6, 1, true); break;
            case 5: One(-2.2f, M.Pi - .6f, 0, 0, new() { Aim = true, Gun = 1 }); One(-1.2f, M.Pi - .6f, 0, 0, new() { Aim = true, Gun = 2 }); One(-.2f, M.Pi - .6f, 0, 0, new() { Punch = .5f }); One(.7f, M.Pi, 0, 0, new() { Jump = true }); One(1.6f, M.Pi, 0, 0, new() { Up = true }); One(2.4f, M.Pi - .3f, 0, 0, new() { Talk = true }); break;
            case 8: One(-1.8f, M.Pi / 2, 1.4f, 1, new() { Tilt = M.Pi / 2 }); One(.2f, M.Pi / 2, 2.4f, 3, new() { Tilt = -M.Pi / 2 }); One(1.6f, M.Pi / 2, 3.4f, 5, new() { Tilt = 1.1f, Lift = .5f }, 2, 1); break;
            case 6: One(0, M.Pi, 0, 0); One(.52f, M.Pi - .2f, 2.2f, 1); One(-.52f, M.Pi + .2f, 3.1f, 3); break; case 7: One(0, M.Pi, 0, 0, new() { Up = true }); One(.55f, M.Pi, 0, 0, new() { Aim = true }); One(-.55f, M.Pi, 0, 0, new() { Talk = true }); break;
        }
    }
}

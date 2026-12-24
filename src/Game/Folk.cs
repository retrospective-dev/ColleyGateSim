using System.Numerics;
using Bostin;
using static Bostin.Clay;
namespace ColleyGate.Game;

/// The people: sculpted in clay, standing with their arms half out, and weighted to a skeleton that `App.Figure` poses.
public static class Folk
{
    public const int Pelvis = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, Arm = 5, Leg = 17, Count = 25; // each arm: collar, upper, fore, hand, fingers, tips; each leg: thigh, shin, foot, toes. Left first.
    public const int Collar = 0, Upper = 1, Fore = 2, Hand = 3, Fing = 4, Tip = 5;
    public const float Slope = M.Pi / 4, UpperLen = .265f, ForeLen = .245f, ThighLen = .42f, ShinLen = .395f; public static readonly Vector3[] J = Joints();
    static Vector3 V(float x, float y, float z) => new(x, y, z); static Vector3 Down(int k) => V(k * .70711f, -.70711f, 0); static Vector3 Side(int k, float x, float y, float z) => V(x * k, y, z);
    /// From a hand hanging at someone's side to where it is in the clay.
    static Vector3 Out(int k, Vector3 v) { float c = .70711f; return V(v.X * c - v.Y * k * c, v.X * k * c + v.Y * c, v.Z); } static Vector3 In(int k, Vector3 v) { float c = .70711f; return V(v.X * c + v.Y * k * c, -v.X * k * c + v.Y * c, v.Z); }
    static Vector3[] Joints()
    {
        var j = new Vector3[Count]; j[Pelvis] = V(0, .93f, 0); j[Spine] = V(0, 1.04f, 0); j[Chest] = V(0, 1.19f, .004f); j[Neck] = V(0, 1.43f, .016f); j[Head] = V(0, 1.505f, .012f);
        for (int s = 0; s < 2; s++) { int k = s * 2 - 1, a = Arm + s * 6, l = Leg + s * 4; j[a] = Side(k, .040f, 1.375f, .004f); j[a + 1] = Side(k, .164f, 1.352f, .008f); j[a + 2] = j[a + 1] + Down(k) * UpperLen; j[a + 3] = j[a + 2] + Down(k) * ForeLen; j[a + 4] = j[a + 3] + Out(k, V(0, -.098f, 0)); j[a + 5] = j[a + 3] + Out(k, V(0, -.140f, 0)); j[l] = Side(k, .092f, .90f, 0); j[l + 1] = Side(k, .097f, .48f, 0); j[l + 2] = Side(k, .100f, .085f, 0); j[l + 3] = Side(k, .104f, .035f, -.105f); }
        return j;
    }

    // ---------------------------------------------------------------- how the bones pull
    delegate void Pull(Vector3 p, Span<float> w); static float S(float a, float b, float x) => M.Smooth(a, b, x);
    static Pull Only(int bone) => (p, w) => w[bone] = 1; static Pull Each(int left, int right) => (p, w) => w[p.X < 0 ? left : right] = 1;
    /// Trunk, arms and as much of the thighs as a hem should follow.
    static Pull Trunk(float hem) => (p, w) =>
    {
        int s = p.X < 0 ? 0 : 1, k = s * 2 - 1, a = Arm + s * 6; var q = p - J[a + 1]; var d = Down(k); float along = Vector3.Dot(q, d), away = (q - d * along).Length(), arm = S(-.045f, .085f, along) * (1 - S(.085f, .150f, away)), rest = 1 - arm;
        float fore = S(UpperLen - .055f, UpperLen + .055f, along); w[a + 1] = arm * (1 - fore); w[a + 2] = arm * fore; float col = S(.05f, .17f, MathF.Abs(p.X)) * S(1.24f, 1.37f, p.Y) * .75f * rest; w[a] = col; rest -= col;
        float neck = S(1.415f, 1.475f, p.Y), chest = S(1.10f, 1.27f, p.Y), spine = S(.94f, 1.09f, p.Y), leg = (1 - S(.80f, .97f, p.Y)) * hem, right = S(-.05f, .05f, p.X); w[Neck] += rest * neck; rest *= 1 - neck; w[Chest] += rest * chest; rest *= 1 - chest; w[Spine] += rest * spine; rest *= 1 - spine; w[Leg] += rest * leg * (1 - right); w[Leg + 4] += rest * leg * right; w[Pelvis] += rest * (1 - leg);
    };
    static readonly Pull Legs = (p, w) =>
    {
        float r = S(-.022f, .022f, p.X), thigh = 1 - S(.83f, .97f, p.Y + MathF.Max(0, .10f - MathF.Abs(p.X)) * .5f), shin = 1 - S(.43f, .53f, p.Y), foot = 1 - S(.075f, .13f, p.Y); w[Pelvis] = 1 - thigh; for (int s = 0; s < 2; s++) { float m = (s == 0 ? 1 - r : r) * thigh; int l = Leg + s * 4; w[l] = m * (1 - shin); w[l + 1] = m * shin * (1 - foot * .5f); w[l + 2] = m * shin * foot * .5f; }
    };
    static readonly Pull Shoes = (p, w) => { int l = Leg + (p.X < 0 ? 0 : 4); float toe = 1 - S(-.135f, -.080f, p.Z), shin = S(.10f, .17f, p.Y); w[l + 3] = toe; w[l + 2] = (1 - toe) * (1 - shin); w[l + 1] = (1 - toe) * shin; };
    static readonly Pull Hands = (p, w) => { int s = p.X < 0 ? 0 : 1, a = Arm + s * 6; var h = In(s * 2 - 1, p - J[a + 3]); float f = 1 - S(-.106f, -.090f, h.Y), t = 1 - S(-.148f, -.132f, h.Y), thumb = S(.036f, .046f, -h.Z); f *= 1 - thumb; t *= 1 - thumb; float up = S(-.02f, .03f, h.Y); w[a + 5] = t; w[a + 4] = f - t; w[a + 3] = (1 - f) * (1 - up); w[a + 2] = (1 - f) * up; };
    static readonly Pull Skull = (p, w) => { float h = S(1.455f, 1.53f, p.Y), n = S(1.395f, 1.44f, p.Y); w[Head] = h; w[Neck] = (1 - h) * n; w[Chest] = (1 - h) * (1 - n); };

    // ---------------------------------------------------------------- the clay
    /// One lump: a shape, the space it fills, how fine to make it, its colour and what bends it.
    sealed record Lump(Shape F, Vector3 Lo, Vector3 Hi, float Fine, uint Col, Mat Mat, Pull Pull, int Line, int Until = 3); // Until: how many levels of detail it survives
    static uint Tone(float k) => M.Rgba(k, k, k); static readonly uint White = ~0u; static uint Hex(int c) => M.Hex(c);
    static Lump Trunky(Shape f, float hem = .35f, float fine = .0105f, float lo = .80f, uint? col = null) => new(f, V(-.62f, lo, -.24f), V(.62f, 1.50f, .27f), fine, col ?? White, Mat.Plain, Trunk(hem), 1);

    /// Chest, belly and sleeves of something worn loose or tight. `sleeve` is how far down the arm it runs.
    static float Torso(Vector3 p, float loose, float sleeve, float hem)
    {
        var a = V(MathF.Abs(p.X), p.Y, p.Z); float d = Egg(a, V(0, 1.285f, .004f), V(.168f + loose, .185f, .112f + loose)); d = Min(d, Egg(a, V(0, 1.03f, 0), V(.143f + loose, .215f, .106f + loose)), .10f); d = Min(d, Egg(a, V(.020f, .930f, .010f), V(.143f + loose, .135f, .125f + loose)), .05f); if (hem < .95f) d = Min(d, Egg(a, V(.070f, .905f, .052f), V(.082f + loose, .090f, .078f + loose)), .05f); d = Min(d, Cone(a, V(.045f, 1.385f, .010f), V(.158f, 1.350f, .008f), .050f + loose, .050f + loose), .060f); d = Min(d, Cone(a, V(0, 1.38f, .014f), V(0, 1.44f, .014f), .064f, .056f), .04f);
        var s = J[Arm + 7]; var dn = Down(1); float el = MathF.Min(sleeve, UpperLen); float arm = Cone(a, s, s + dn * el, .050f + loose * .8f, .047f + loose * .75f); if (sleeve > UpperLen) arm = Min(arm, Cone(a, s + dn * UpperLen, s + dn * sleeve, .047f + loose * .75f, .038f + loose * .85f), .02f); arm = Max(arm, Vector3.Dot(a - s, dn) - sleeve, .010f);
        d = Min(d, arm, .042f); d = Max(d, hem - p.Y, .012f); return d;
    }
    /// Soft folds where a sleeve bends, and where cloth gathers above the hem.
    static float Folds(Vector3 p, float d, float loose, float sleeve, float hem)
    {
        if (d > .03f) return d; var a = V(MathF.Abs(p.X), p.Y, p.Z); var s = J[Arm + 7]; var dn = Down(1); var q = a - s; float t = Vector3.Dot(q, dn), ac = Vector3.Dot(q, V(.70711f, .70711f, 0)), away = (q - dn * t).Length(), big = .0035f + loose * .10f; float e = 0; void Fold(float line, float where, float w = .011f) => e += big * MathF.Exp(-line * line / (w * w)) * where;
        if (sleeve > UpperLen && t > .1f && away < .11f) { float inner = S(.02f, -.03f, q.Z); Fold(t - .240f - q.Z * .5f, inner); Fold(t - .282f + q.Z * .4f, inner); Fold(t - sleeve + .046f + ac * .3f, .8f); Fold(t - sleeve + .080f - ac * .3f, S(.03f, -.03f, ac) * .8f); }
        else if (loose > .012f) { float y = p.Y - hem; Fold(y - .055f + a.X * .20f, .7f * S(.02f, .10f, a.X)); Fold(y - .100f - a.X * .35f, .6f * S(.05f, .13f, a.X)); } Fold(ac + .055f - (p.Y - 1.27f) * .3f, S(.10f, .03f, MathF.Abs(p.Y - 1.27f)) * .8f, .014f); return d + e;
    }
    static Shape Band(float y0, float y1, float grow, int ribs = 0) => p => { var a = V(MathF.Abs(p.X), p.Y, p.Z); float d = Egg(a, V(0, 1.03f, 0), V(.143f + grow, .215f, .106f + grow)); float r = MathF.Sqrt(p.X * p.X + p.Z * p.Z * (p.Z > 0 ? 1.22f : 1.7f)); d = Max(r - (.159f + grow), MathF.Max(y0 - p.Y, p.Y - y1), .012f); return ribs > 0 && d < .02f ? d + .0016f * MathF.Max(0, MathF.Cos(MathF.Atan2(p.Z * 1.3f, p.X) * ribs)) : d; };
    static Shape Cuff(float at, float len, float r, int ribs = 0) => p => { var a = V(MathF.Abs(p.X), p.Y, p.Z); var q = a - J[Arm + 7]; var dn = Down(1); float t = Vector3.Dot(q, dn); var o = q - dn * t; float d = Max(o.Length() - r, MathF.Abs(t - at - len / 2) - len / 2, .010f); return ribs > 0 && d < .02f ? d + .0013f * MathF.Max(0, MathF.Cos(MathF.Atan2(o.Z, Vector3.Dot(o, V(.70711f, .70711f, 0))) * ribs)) : d; };
    /// Follows the front of a garment: a thin raised line, strap or patch, drawn as the garment grown a little and trimmed.
    static Shape On(Shape under, float proud, Func<Vector3, float> trim, float soft = .004f) => p => { float t = trim(p); if (t > .05f) return t; return Max(MathF.Abs(under(p) + .010f) - proud - .010f, t, soft); };
    static float Neckline(Vector3 p, float r) => Vector3.Distance(p, V(0, 1.462f, -.015f)) - r;

    public const int Hoodie = 0, Jacket = 1, Tee = 2, Jumper = 3, Puffer = 4, Overcoat = 5, Uniform = 6, Tops = 7;
    static List<Lump> Top(int kind)
    {
        var l = new List<Lump>(); void Trim(Shape f, uint c, Vector3 lo, Vector3 hi, float fine = .007f, float hem = .35f, int until = 2, Mat m = Mat.Solid, int line = 2) => l.Add(new(f, lo, hi, fine, c, m, Trunk(hem), line, until)); Vector3 A = V(-.62f, .80f, -.24f), B = V(.62f, 1.50f, .27f), F0 = V(-.20f, .84f, -.24f), F1 = V(.20f, 1.47f, -.02f); float wrist = UpperLen + ForeLen;
        Vector3 C0 = V(-.62f, .94f, -.10f), C1 = V(.62f, 1.18f, .10f);
        switch (kind)
        {
            case Hoodie:
                { // drawstrings, a pouch in front and a hood lying on the shoulders
                    Shape body = p => Folds(p, Torso(p, .024f, wrist - .030f, .915f), .024f, wrist - .03f, .915f); Shape hood = p => { var q = p - V(0, 1.425f, .022f); q = V(q.X, q.Y * .94f + q.Z * .34f, q.Z * .94f - q.Y * .34f); float ring = MathF.Sqrt(q.X * q.X * .92f + q.Z * q.Z * 1.05f) - .096f; float d = new Vector2(ring, q.Y * .92f).Length() - .031f; d = Min(d, Egg(p, V(0, 1.375f, .128f), V(.108f, .100f, .050f)), .045f); return Groove(d, MathF.Abs(p.X) + S(1.40f, 1.44f, p.Y) * .02f + (p.Z < .06f ? .05f : 0), .0016f, .008f); };
                    l.Add(Trunky(body)); Trim(hood, White, V(-.19f, 1.22f, -.16f), V(.19f, 1.50f, .22f), .008f, .35f, 3, Mat.Plain); Trim(Band(.868f, .925f, .020f, 26), Tone(.86f), V(-.22f, .85f, -.18f), V(.22f, .94f, .18f), .0055f, .35f, 3, Mat.Plain, 3); Trim(Cuff(wrist - .040f, .048f, .046f, 13), Tone(.86f), C0, C1, .0055f, 0, 3, Mat.Plain, 3);
                    Trim(On(body, .006f, p => { var a = V(MathF.Abs(p.X), p.Y, p.Z); return p.Z > 0 ? 1 : MathF.Max(MathF.Max(a.Y - 1.075f, .94f - a.Y), a.X - .118f + MathF.Max(0, a.Y - .99f) * .55f); }, .008f), Tone(.95f), F0, V(.20f, 1.12f, -.02f), .0065f, .35f, 2, Mat.Plain); foreach (int k in new[] { -1, 1 }) { int kk = k; Trim(p => MathF.Min(Cone(p, Side(kk, .034f, 1.392f, -.128f), Side(kk, .042f, 1.265f, -.1465f), .0050f, .0044f), Cone(p, Side(kk, .042f, 1.268f, -.147f), Side(kk, .0425f, 1.240f, -.1475f), .0070f, .0060f)), Hex(0xf4efe4), Side(kk, .038f, 1.31f, -.14f) - V(.03f, .09f, .03f), Side(kk, .038f, 1.31f, -.14f) + V(.03f, .11f, .03f), .0040f, 0, 1); }
                    break;
                }
            case Jacket:
                { // zipped bomber with a ribbed collar
                    Shape body = p => Folds(p, Torso(p, .022f, wrist - .030f, .945f), .022f, wrist - .03f, .945f); l.Add(Trunky(body)); Trim(p => { var q = p - V(0, 1.445f, .006f); float r = MathF.Sqrt(q.X * q.X + q.Z * q.Z) - .070f; float d = MathF.Max(MathF.Abs(r) - .010f, MathF.Abs(q.Y) - .030f) - .006f; return Max(d, .018f - MathF.Abs(p.X) - (p.Z > 0 ? 1 : 0), .008f); }, Tone(.62f), V(-.11f, 1.39f, -.11f), V(.11f, 1.50f, .12f), .006f, 0, 3, Mat.Plain, 3);
                    Trim(Band(.905f, .955f, .017f, 26), Tone(.62f), V(-.22f, .89f, -.18f), V(.22f, .97f, .18f), .0055f, .35f, 3, Mat.Plain, 3); Trim(Cuff(wrist - .040f, .046f, .045f, 13), Tone(.62f), C0, C1, .0055f, 0, 3, Mat.Plain, 3); Trim(On(body, .0035f, p => p.Z > 0 ? 1 : MathF.Max(MathF.Abs(p.X) - .0075f, MathF.Max(.91f - p.Y, p.Y - 1.425f))), Hex(0xd8d4c8), F0, F1, .0042f, .35f, 1); Trim(On(body, .0040f, p => p.Z > 0 ? 1 : MathF.Abs(MathF.Abs(p.X) - .105f + (p.Y - 1.02f) * .45f) + MathF.Max(0, MathF.Abs(p.Y - 1.02f) - .05f) * 3 - .0060f), Tone(.55f), F0, F1, .0045f, .35f, 1, Mat.Plain); break;
                }
            case Tee: { Shape body = p => Folds(p, Max(Torso(p, .012f, .150f, .885f), -Neckline(p, .078f), .006f), .014f, .150f, .885f); l.Add(Trunky(body)); Trim(On(p => Torso(p, .013f, .150f, .885f), .0045f, p => MathF.Abs(Neckline(p, .083f)) - .0065f), Tone(.80f), V(-.12f, 1.33f, -.15f), V(.12f, 1.50f, .13f), .0050f, 0, 2, Mat.Plain); Trim(On(body, .004f, p => p.Z > 0 ? 1 : MathF.Abs(p.Y - 1.235f) + MathF.Max(0, MathF.Abs(p.X) - .16f) * 4 - .034f), Hex(0xf4efe4), F0, F1, .006f, 0, 2); break; }
            case Jumper: { Shape body = p => Folds(p, Torso(p, .017f, wrist - .030f, .925f), .017f, wrist - .03f, .925f); l.Add(Trunky(body)); Trim(p => { var q = p - V(0, 1.438f, .002f); float r = MathF.Sqrt(q.X * q.X + q.Z * q.Z) - .066f; return new Vector2(r, q.Y * .8f - q.Z * .18f).Length() - .0155f; }, Tone(.78f), V(-.11f, 1.38f, -.11f), V(.11f, 1.49f, .12f), .006f, 0, 3, Mat.Plain, 3); Trim(Band(.885f, .935f, .012f, 26), Tone(.78f), V(-.22f, .87f, -.18f), V(.22f, .95f, .18f), .0055f, .35f, 3, Mat.Plain, 3); Trim(Cuff(wrist - .040f, .044f, .042f, 13), Tone(.78f), C0, C1, .0055f, 0, 3, Mat.Plain, 3); foreach (float y in new[] { 1.205f, 1.255f }) { float yy = y; Trim(On(body, .0030f, p => MathF.Max(MathF.Abs(p.Y - yy) - .013f, MathF.Abs(p.X) - .205f)), yy > 1.23f ? Hex(0xf4efe4) : Tone(.55f), V(-.23f, 1.17f, -.2f), V(.23f, 1.29f, .2f), .0065f, 0, 2, yy > 1.23f ? Mat.Solid : Mat.Plain); } break; }
            case Puffer:
                { // fat quilted ribs
                    Shape body = p => { float d = Torso(p, .030f, wrist - .026f, .905f); if (d > .04f) return d; var a = V(MathF.Abs(p.X), p.Y, p.Z); var q = a - J[Arm + 7]; var dn = Down(1); float t = Vector3.Dot(q, dn), away = (q - dn * t).Length(); bool arm = t > .045f && away < .10f; float u = arm ? (t + .012f) / .066f : (p.Y - .905f) / .066f, r = MathF.Abs(u - MathF.Round(u)) * .066f; return d + .013f * MathF.Exp(-r * r / .00013f) - .004f; };
                    l.Add(Trunky(body, .35f, .0095f)); Trim(p => { var q = p - V(0, 1.450f, .008f); float r = MathF.Sqrt(q.X * q.X + q.Z * q.Z) - .078f; return new Vector2(r, q.Y * .62f).Length() - .024f; }, White, V(-.14f, 1.37f, -.13f), V(.14f, 1.52f, .15f), .007f, 0, 3, Mat.Plain); Trim(On(p => Torso(p, .032f, wrist, .905f), .0050f, p => p.Z > 0 ? 1 : MathF.Max(MathF.Abs(p.X) - .0085f, MathF.Max(.91f - p.Y, p.Y - 1.42f))), Tone(.35f), F0, F1, .0048f, .35f, 1, Mat.Plain); break;
                }
            case Overcoat:
                { // long coat, lapels, a shirt and tie or scarf showing
                    Shape body = p => { float d = Torso(p, .020f, wrist - .022f, .88f); var a = V(MathF.Abs(p.X), p.Y, p.Z); float y = M.Clamp((.98f - p.Y) / .42f, 0, 1), rx = .160f + .050f * y, rz = .128f + .045f * y; float sk = (new Vector2(p.X / rx, p.Z / rz).Length() - 1) * rz; sk = Max(sk, MathF.Max(.56f - p.Y, p.Y - 1.05f), .014f); d = Min(d, sk, .05f); d = Folds(p, d, .010f, wrist - .02f, .60f); if (p.Z > 0) d = Groove(d, MathF.Abs(p.X) + S(.80f, .90f, p.Y) * .03f, .004f, .008f); return d; };
                    l.Add(new(body, V(-.62f, .53f, -.26f), V(.62f, 1.50f, .28f), .0110f, White, Mat.Plain, Trunk(.62f), 1)); l.Add(new(On(body, .0030f, p => p.Z > 0 ? 1 : MathF.Max(MathF.Abs(p.X + .004f) - .0042f, MathF.Max(.575f - p.Y, p.Y - 1.22f))), V(-.03f, .55f, -.24f), V(.03f, 1.24f, -.05f), .0046f, Tone(.45f), Mat.Plain, Trunk(.62f), 1, 2)); Trim(On(p => Torso(p, .020f, wrist, .88f), .0040f, p => p.Z > 0 ? 1 : MathF.Max(MathF.Abs(p.X) - (p.Y - 1.215f) * .36f, p.Y - 1.45f)), Hex(0xf1ede2), F0, F1, .0055f, 0, 2); Trim(On(p => Torso(p, .024f, wrist, .88f), .0065f, p => p.Z > 0 ? 1 : MathF.Max(MathF.Abs(MathF.Abs(p.X) - .016f - (p.Y - 1.215f) * .36f) - .020f + MathF.Max(0, 1.27f - p.Y) * .3f, MathF.Max(p.Y - 1.43f, 1.205f - p.Y))), Tone(.72f), F0, F1, .0055f, 0, 2, Mat.Plain, 3);
                    Trim(p => { var q = p - V(0, 1.437f, .008f); float r = MathF.Sqrt(q.X * q.X + q.Z * q.Z) - .076f; return Max(new Vector2(r, q.Y * .55f).Length() - .015f, -p.Z - .045f, .01f); }, Tone(.72f), V(-.12f, 1.38f, -.11f), V(.12f, 1.50f, .13f), .006f, 0, 3, Mat.Plain, 3); Trim(On(p => Torso(p, .020f, wrist, .88f), .0085f, p => p.Z > 0 ? 1 : MathF.Max(MathF.Abs(p.X) - .0125f - MathF.Max(0, p.Y - 1.385f) * .25f, MathF.Max(1.205f - p.Y, p.Y - 1.425f))), Hex(0xa82a30), F0, F1, .0045f, 0, 1); foreach (float y in new[] { 1.13f, 1.01f, .89f }) { float yy = y; Trim(p => Egg(p, V(.040f, yy, yy > 1.1f ? -.133f : yy > 1 ? -.141f : -.151f), V(.0105f, .0105f, .006f)), Hex(0x2a2226), V(.02f, yy - .02f, -.18f), V(.06f, yy + .02f, -.11f), .0034f, .5f, 1); } break;
                }
            default:
                { // police: dark shirt under a hi-vis vest
                    Shape shirt = p => Folds(p, Torso(p, .012f, wrist - .025f, .90f), .012f, wrist, .90f); l.Add(Trunky(shirt, .35f, .0105f, .80f, Hex(0x1b2136)) with { Mat = Mat.Solid }); Shape vest = p => { var a = V(MathF.Abs(p.X), p.Y, p.Z); float d = Torso(p, .026f, .05f, .90f); d = Max(d, Min(Vector3.Dot(a - J[Arm + 7], Down(1)) + .012f, a.X - .185f + MathF.Max(0, 1.24f - a.Y) * -.6f, .02f), .010f); return Max(d, -(new Vector2(p.X, (p.Y - 1.47f) * (p.Z < 0 ? .55f : 1.4f)).Length() - .072f), .008f); };
                    Trim(vest, White, A, B, .0095f, .35f, 3, Mat.Plain); foreach (float y in new[] { .985f, 1.135f }) { float yy = y; Trim(On(vest, .0035f, p => MathF.Max(MathF.Abs(p.Y - yy) - .020f, MathF.Abs(p.X) - .19f)), Hex(0xe9eef2), V(-.23f, yy - .04f, -.2f), V(.23f, yy + .04f, .2f), .0065f, .35f, 2); } foreach (int k in new[] { -1, 1 }) { int kk = k; Trim(On(vest, .0035f, p => MathF.Max(MathF.Abs(p.X - kk * .098f) - .016f, 1.15f - p.Y)), Hex(0xe9eef2), Side(kk, .098f, 1.29f, 0) - V(.03f, .15f, .18f), Side(kk, .098f, 1.29f, 0) + V(.03f, .16f, .18f), .0065f, 0, 2); }
                    Trim(On(vest, .0032f, p => p.Z > 0 ? 1 : MathF.Max(MathF.Abs(p.X) - .0065f, MathF.Max(.92f - p.Y, p.Y - 1.36f))), Hex(0x2a2c34), F0, F1, .0042f, .35f, 1); Trim(p => Box(p, V(-.088f, 1.225f, -.150f), V(.024f, .036f, .014f), .006f), Hex(0x17181e), V(-.13f, 1.17f, -.18f), V(-.05f, 1.28f, -.12f), .0050f, 0, 2); Trim(p => Cone(p, V(-.102f, 1.25f, -.152f), V(-.102f, 1.315f, -.148f), .0050f, .0042f), Hex(0x17181e), V(-.12f, 1.23f, -.17f), V(-.085f, 1.34f, -.13f), .0040f, 0, 1); Trim(p => { var q = p - V(0, 1.430f, .006f); float r = MathF.Sqrt(q.X * q.X + q.Z * q.Z) - .068f; return new Vector2(r, q.Y * .6f).Length() - .014f; }, Hex(0x1b2136), V(-.11f, 1.38f, -.11f), V(.11f, 1.48f, .12f), .006f, 0, 3, Mat.Solid, 3);
                    break;
                }
        }
        return l;
    }

    public const int Jeans = 0, Joggers = 1, Kit = 2, Bottoms = 3;
    static List<Lump> Bottom(int kind)
    {
        float slack = kind == Jeans ? 0 : kind == Joggers ? .008f : .003f, ankle = kind == Joggers ? .115f : .070f; Shape legs = p =>
        {
            var a = V(MathF.Abs(p.X), p.Y, p.Z); float leg = Cone(a, V(.090f, .885f, .002f), V(.097f, .49f, -.006f), .086f + slack, .063f + slack); leg = Min(leg, Cone(a, V(.097f, .49f, -.004f), V(.100f, ankle + .02f, .006f), .062f + slack, (kind == Joggers ? .046f : .060f) + slack), .03f); leg = Min(leg, Egg(a, V(.098f, .36f, .020f), V(.060f + slack, .13f, .060f + slack)), .04f);
            float d = Min(leg, Egg(a, V(.030f, .935f, .006f), V(.128f + slack, .105f, .110f + slack)), .055f); d = Min(d, Egg(a, V(.070f, .905f, .055f), V(.078f, .085f, .070f)), .05f); d = Max(d, p.Y - .990f, .008f); d = Max(d, ankle - p.Y, .010f); if (d > .03f) return d;
            float front = S(.02f, -.02f, p.Z), back = 1 - front, e = 0; void Fold(float line, float where, float w = .011f) => e += .0042f * MathF.Exp(-line * line / (w * w)) * where; float ax = a.X - .098f; Fold(p.Y - .455f + ax * .5f, front); Fold(p.Y - .525f - ax * .4f, back); Fold(p.Y - .475f + ax * .3f, back); Fold(p.Y - ankle - .045f - ax * .7f, .9f); Fold(p.Y - ankle - .085f + ax * .6f, front * .8f); Fold(p.Y - .850f - a.X * .7f, S(.13f, .05f, a.X) * front); d += e;
            if (kind == Jeans) { d = Groove(d, MathF.Abs(new Vector2(a.X - .175f, p.Y - .985f).Length() - .070f) + back * .02f, .0016f, .006f); } return d;
        };
        var l = new List<Lump> { new(legs, V(-.24f, .05f, -.17f), V(.24f, 1.02f, .19f), .0105f, White, Mat.Plain, Legs, 4) };
        if (kind == Jeans) { l.Add(new(p => { var a = V(MathF.Abs(p.X), p.Y, p.Z) - V(.100f, .083f, .005f); return Max(MathF.Sqrt(a.X * a.X + a.Z * a.Z) - .0655f, MathF.Abs(a.Y) - .017f, .008f); }, V(-.19f, .05f, -.09f), V(.19f, .115f, .10f), .0065f, Hex(0xbfd0e2), Mat.Plain, Legs, 5, 2)); foreach (int k in new[] { -1, 1 }) { int kk = k; l.Add(new(On(legs, .0035f, p => p.Z < 0 ? 1 : MathF.Max(MathF.Abs(p.X - kk * .080f) - .036f, MathF.Abs(p.Y - .925f) - .042f + MathF.Abs(p.X - kk * .080f) * .25f)), Side(kk, .08f, .92f, .10f) - V(.05f, .06f, .09f), Side(kk, .08f, .92f, .10f) + V(.05f, .06f, .09f), .0055f, Tone(.93f), Mat.Plain, Legs, 5, 1)); } }
        else if (kind == Joggers) { l.Add(new(p => { var a = V(MathF.Abs(p.X), p.Y, p.Z) - V(.100f, .108f, .006f); float d = Max(MathF.Sqrt(a.X * a.X + a.Z * a.Z) - .0475f, MathF.Abs(a.Y) - .022f, .008f); return d < .02f ? d + .0013f * MathF.Max(0, MathF.Cos(MathF.Atan2(a.Z, a.X) * 13)) : d; }, V(-.17f, .07f, -.07f), V(.17f, .15f, .08f), .0055f, Tone(.80f), Mat.Plain, Legs, 5, 2)); l.Add(new(On(legs, .0032f, p => MathF.Max(MathF.Abs(MathF.Abs(p.Z) < .10f ? p.Z - .004f : .1f) - .0095f, MathF.Max(p.Y - .93f, .14f - p.Y) + (MathF.Abs(p.X) < .10f ? .1f : 0))), V(-.24f, .10f, -.05f), V(.24f, .96f, .06f), .0060f, Hex(0xf4efe4), Mat.Solid, Legs, 5, 2)); }
        else { l.Add(new(Band(.925f, .968f, .004f), V(-.20f, .90f, -.16f), V(.20f, .99f, .16f), .006f, Hex(0x101116), Mat.Solid, Legs, 5, 2)); foreach (var (x, z, w, h) in new[] { (.120f, -.085f, .024f, .030f), (-.125f, -.080f, .026f, .034f), (.155f, .030f, .018f, .040f), (-.150f, .035f, .018f, .034f) }) l.Add(new(p => Box(p, V(x, .935f, z), V(w, h, .022f), .008f), V(x - .05f, .88f, z - .05f), V(x + .05f, .99f, z + .05f), .0055f, Hex(0x15161c), Mat.Solid, Only(Pelvis), 6, 2)); }
        return l;
    }

    /// 0 trainers, 1 boots.
    static List<Lump> Shoe(int kind)
    {
        var l = new List<Lump>(); Vector3 lo = V(-.20f, -.01f, -.23f), hi = V(.20f, kind == 1 ? .20f : .16f, .12f); static Vector3 A(Vector3 p) => V(MathF.Abs(p.X) - .102f, p.Y, p.Z); void Add(Shape f, uint c, Mat m, int line, float fine = .0065f, int until = 3) => l.Add(new(f, lo, hi, fine, c, m, Shoes, line, until));
        static float Plan(Vector3 a, float g) => MathF.Min(Cone(V(a.X, 0, a.Z), V(-.002f, 0, .036f), V(.004f, 0, -.128f), .044f + g, .055f + g), 9); // seen from above
        Shape upper = p => { var a = A(p); float d = Cone(a, V(-.001f, .070f, .030f), V(.003f, .040f, -.125f), .043f, .043f); d = Min(d, Cone(a, V(0, .060f, .034f), V(0, kind == 1 ? .165f : .108f, .022f), .046f, kind == 1 ? .053f : .046f), .03f); d = Min(d, Cone(a, V(.001f, .098f, -.010f), V(.003f, .058f, -.090f), .030f, .036f), .03f); d = Max(d, p.Y - (kind == 1 ? .175f : .118f), .008f); return Max(d, .020f - p.Y, .006f); };
        Add(upper, White, Mat.Plain, 7); Add(p => { var a = A(p); float y = .015f + .010f * S(-.10f, -.17f, a.Z) + (kind == 1 ? .003f : .005f) * S(.0f, .05f, a.Z); float d = Max(Plan(a, .004f), MathF.Abs(p.Y - y - .004f) - .017f, .008f); return Groove(d, MathF.Abs(p.Y - y - .003f), .0010f, .003f); }, kind == 1 ? Hex(0x121216) : Hex(0xf4f0e6), Mat.Solid, 8);
        if (kind == 0)
        {
            Add(p => Max(MathF.Abs(upper(p) - .0015f) - .0040f, MathF.Max(A(p).Z + .118f, .025f - p.Y), .004f), Hex(0xf4f0e6), Mat.Solid, 9, .0055f, 2); Add(p => { var a = A(p); return Max(MathF.Abs(upper(p)) - .0040f, MathF.Min(MathF.Abs(a.Z + .018f + (p.Y - .05f) * .8f), MathF.Abs(a.Z - .012f + (p.Y - .05f) * .8f)) - .0070f + MathF.Max(0, p.Y - .078f) * 2 + (MathF.Abs(a.X) < .026f ? .1f : 0), .004f); }, Hex(0xf4f0e6), Mat.Solid, 10, .0050f, 1);
            Add(p => { var a = A(p); float d = 1; for (int i = 0; i < 4; i++) { float t = i / 3f; var c = Vector3.Lerp(V(.001f, .1300f, -.026f), V(.003f, .0905f, -.092f), t); d = MathF.Min(d, Rod(a, c - V(.024f, .008f, 0), c + V(0, .001f, 0), .0045f)); d = MathF.Min(d, Rod(a, c + V(0, .001f, 0), c + V(.024f, -.008f, 0), .0045f)); } return d; }, Hex(0xfffdf4), Mat.Solid, 11, .0042f, 1); Add(p => { var a = A(p); var q = a - V(0, .117f, .022f); float r = MathF.Sqrt(q.X * q.X + q.Z * q.Z) - .044f; return new Vector2(r, q.Y).Length() - .0085f; }, Tone(.62f), Mat.Plain, 12, .0052f, 2);
        }
        else Add(p => { var a = A(p); float d = 1; for (int i = 0; i < 5; i++) { float t = i / 4f; var c = Vector3.Lerp(V(.001f, .165f, -.032f), V(.003f, .0905f, -.090f), t); d = MathF.Min(d, Rod(a, c - V(.020f, .006f, 0), c + V(.020f, -.006f, 0), .0045f)); } return d; }, Hex(0x3a3a42), Mat.Solid, 11, .0044f, 1);
        return l;
    }

    static List<Lump> Palms()
    {
        var l = new List<Lump>(); for (int s = 0; s < 2; s++)
        {
            int k = s * 2 - 1; var o = J[Arm + s * 6 + 3]; Shape Mk(bool plain) => p =>
            {
                var h = In(k, p - o); h.X *= -k; // +x is now the palm side
                float d = Box(h, V(0, -.058f, .002f), V(.017f, .040f, .039f), .016f); d = Min(d, Cone(h, V(0, .030f, 0), V(0, -.030f, 0), .029f, .029f), .03f); d = Min(d, Egg(h, V(.012f, -.042f, -.024f), V(.017f, .030f, .018f)), .015f); // ball of the thumb
                if (plain) { d = Min(d, Cone(h, V(0, -.095f, 0), V(.012f, -.155f, 0), .024f, .018f), .03f); return Min(d, Cone(h, V(.004f, -.04f, -.03f), V(.012f, -.095f, -.056f), .015f, .012f), .015f); }
                for (int i = 0; i < 4; i++) { float z = -.0295f + i * .0205f, len = i switch { 0 => .058f, 1 => .066f, 2 => .062f, _ => .048f }, y = i == 3 ? -.090f : -.096f, r = i == 3 ? .0098f : .0112f; float f = MathF.Min(Cone(h, V(-.001f, y, z), V(.002f, y - len * .52f, z * 1.03f), r + .0008f, r), Cone(h, V(.002f, y - len * .52f, z * 1.03f), V(.010f, y - len, z * 1.0f), r, r * .86f)); d = Min(d, f, .0055f); }
                float th = Min(Cone(h, V(.006f, -.030f, -.030f), V(.012f, -.070f, -.056f), .0145f, .0122f), Cone(h, V(.012f, -.070f, -.056f), V(.013f, -.099f, -.060f), .0122f, .0100f), .004f); return Min(d, th, .010f);
            };
            var c = o + Out(k, V(0, -.07f, 0)); l.Add(new(Mk(false), c - new Vector3(.14f), c + new Vector3(.14f), .0052f, White, Mat.Skin, Hands, 13, 1)); l.Add(new(Mk(true), c - new Vector3(.14f), c + new Vector3(.14f), .0065f, White, Mat.Skin, Hands, 13, -1));
        }
        return l;
    }
    static List<Lump> BareArms() => [new(p => { var a = V(MathF.Abs(p.X), p.Y, p.Z); var s = J[Arm + 7]; var d = Down(1); float r = Min(Cone(a, s + d * .10f, s + d * UpperLen, .042f, .036f), Cone(a, s + d * UpperLen, s + d * (UpperLen + ForeLen), .036f, .029f), .02f); return Min(r, Egg(a, s + d * .325f, V(.040f, .040f, .040f) * 1.02f), .05f); }, V(-.60f, .96f, -.08f), V(.60f, 1.36f, .09f), .0085f, White, Mat.Skin, Trunk(0), 14)];

    // ---------------------------------------------------------------- heads
    /// 0 lean, 1 square, 2 round.
    static float Skully(Vector3 p, int kind, bool ears = true)
    {
        var a = V(MathF.Abs(p.X), p.Y, p.Z); float jaw = kind == 1 ? .012f : kind == 2 ? .005f : 0; float d = Egg(a, V(0, 1.668f, .014f), V(.128f, .124f, .138f)); d = Min(d, Egg(a, V(0, 1.590f, -.030f), V(.102f + jaw, .098f, .096f)), .050f); d = Min(d, Cone(a, V(.050f + jaw, 1.545f, -.030f), V(.012f + jaw * .8f, 1.508f, -.083f), .040f, kind == 2 ? .032f : .030f), .045f); d = Min(d, Egg(a, V(.060f, 1.572f, -.066f), V(.040f, .036f, .036f) * (kind == 2 ? 1.12f : 1)), .035f);
        d = Max(d, -Egg(a, V(.052f, 1.622f, -.178f), V(.050f, .036f, .062f)), .030f); d = Min(d, Cone(a, V(0, 1.628f, -.112f), V(0, 1.584f, kind == 1 ? -.142f : -.138f), .008f, kind == 2 ? .0150f : .0130f), .018f); d = Min(d, Egg(a, V(.0095f, 1.580f, -.128f), V(.0095f, .008f, .011f)), .008f);
        if (ears) { float e = Egg(a, V(.131f, 1.608f, .014f), V(.017f, .038f, .026f)); e = Max(e, -Egg(a, V(.150f, 1.610f, .006f), V(.014f, .026f, .016f)), .008f); d = Min(d, e, .010f); }
        return d;
    }
    static List<Lump> Skull_(int kind) => [new(p => Skully(p, kind), V(-.17f, 1.45f, -.18f), V(.17f, 1.82f, .18f), .0068f, White, Mat.Face, Skull, 15), new(p => { float r = kind == 1 ? .060f : .052f; return Min(Cone(p, V(0, 1.36f, .020f), V(0, 1.56f, .014f), r + .004f, r), Egg(p, V(0, 1.375f, .012f), V(.10f, .035f, .070f)), .04f); }, V(-.13f, 1.32f, -.10f), V(.13f, 1.60f, .11f), .0085f, White, Mat.Skin, Skull, 15)];

    /// A lock of hair: thick at the root, curving to a point.
    readonly record struct Lock(Vector3 A, Vector3 B, Vector3 C, float R, float Flat = 1)
    {
        public float At(Vector3 p, float now)
        {
            var mid = (A + C) * .5f; float reach = MathF.Max(Vector3.Distance(mid, A), Vector3.Distance(mid, B)) + R; if (Vector3.Distance(p, mid) - reach > now + .02f) return 1; float d = 1; var q0 = A; float r0 = R; const int n = 5;
            for (int i = 1; i <= n; i++) { float t = i / (float)n; var q1 = Vector3.Lerp(Vector3.Lerp(A, B, t), Vector3.Lerp(B, C, t), t); float r1 = R * MathF.Max(.10f, 1 - t * t * .95f); d = Min(d, Cone(p, q0, q1, r0, r1), .004f); q0 = q1; r0 = r1; }
            return d;
        }
    }
    static Shape Locks(Shape cap, List<Lock> k, float melt = .009f) => p => { float d = cap(p); foreach (var l in k) { float q = l.At(p, d); if (q < 1) d = Min(d, q, melt); } return d; };
    /// Hair lying close to the head, cut round the face at a hairline.
    static Shape Cap(float thick, float front = 1.705f, float nape = 1.560f, float side = 1.600f) => p =>
    {
        var a = V(MathF.Abs(p.X), p.Y, p.Z); float d = Egg(a, V(0, 1.668f, .016f), V(.129f + thick, .126f + thick, .140f + thick)); d = Min(d, Egg(a, V(0, 1.60f, .060f), V(.100f + thick * .6f, .085f, .076f + thick * .6f)), .04f); float line = M.Lerp(front, side, S(-.085f, -.035f, p.Z)); line = M.Lerp(line, nape, S(.0f, .055f, p.Z)); line -= S(.075f, .115f, a.X) * S(-.06f, -.09f, p.Z) * .035f; d = Max(d, line - p.Y, .010f); return Max(d, -Egg(a, V(.140f, 1.603f, .010f), V(.030f, .038f, .028f)), .008f);
    };
    public const int Dos = 12, Spikes = 0, Long = 1, Beanie = 2, Quiff = 3, Bun = 4, Baseball = 5, Cop = 6, Bob = 7, Curls = 8, Crop = 9, Parting = 10, Tail = 11;
    static List<Lump> Hair(int kind)
    {
        var l = new List<Lump>(); var k = new List<Lock>(); Vector3 lo = V(-.27f, 1.36f, -.27f), hi = V(.27f, 1.99f, .30f); void Both(Vector3 a, Vector3 b, Vector3 c, float r) { k.Add(new(a, b, c, r)); k.Add(new(V(-a.X, a.Y, a.Z), V(-b.X, b.Y, b.Z), V(-c.X, c.Y, c.Z), r)); } void Put(Shape f, uint c, Mat m, float fine = .0070f, int until = 3, int line = 16) => l.Add(new(f, lo, hi, fine, c, m, Skull, line, until)); void Done(Shape cap, float melt = .009f) => Put(Locks(cap, k, melt), White, Mat.Plain); Pull all = Only(Head);
        switch (kind)
        {
            case Spikes: // swept up and back, with a broken fringe
                k.Add(new(V(-.02f, 1.765f, -.075f), V(-.050f, 1.850f, -.120f), V(-.020f, 1.895f, -.185f), .046f)); k.Add(new(V(.045f, 1.765f, -.070f), V(.080f, 1.845f, -.100f), V(.115f, 1.868f, -.150f), .043f)); k.Add(new(V(-.075f, 1.755f, -.060f), V(-.120f, 1.815f, -.090f), V(-.168f, 1.822f, -.118f), .040f));
                k.Add(new(V(.0f, 1.785f, -.01f), V(.015f, 1.900f, -.020f), V(.060f, 1.958f, .020f), .056f)); k.Add(new(V(-.055f, 1.775f, .010f), V(-.105f, 1.875f, .010f), V(-.120f, 1.925f, .055f), .050f)); k.Add(new(V(.070f, 1.765f, .015f), V(.140f, 1.840f, .020f), V(.185f, 1.872f, .060f), .046f)); k.Add(new(V(.0f, 1.765f, .075f), V(-.010f, 1.870f, .120f), V(.010f, 1.890f, .200f), .054f)); k.Add(new(V(-.065f, 1.745f, .070f), V(-.130f, 1.805f, .110f), V(-.155f, 1.810f, .180f), .046f)); k.Add(new(V(.065f, 1.735f, .080f), V(.120f, 1.790f, .130f), V(.135f, 1.780f, .200f), .046f)); k.Add(new(V(.0f, 1.690f, .115f), V(.005f, 1.720f, .175f), V(-.015f, 1.680f, .225f), .048f));
                Both(V(.080f, 1.660f, .085f), V(.130f, 1.665f, .130f), V(.145f, 1.615f, .165f), .040f); Both(V(.040f, 1.610f, .110f), V(.060f, 1.580f, .150f), V(.070f, 1.520f, .150f), .036f); Both(V(.118f, 1.700f, .0f), V(.158f, 1.710f, .020f), V(.178f, 1.675f, .065f), .034f); Both(V(.112f, 1.690f, -.050f), V(.138f, 1.655f, -.070f), V(.126f, 1.592f, -.070f), .024f);
                k.Add(new(V(.01f, 1.762f, -.100f), V(.030f, 1.735f, -.160f), V(.052f, 1.672f, -.148f), .028f)); k.Add(new(V(-.045f, 1.755f, -.095f), V(-.060f, 1.725f, -.150f), V(-.040f, 1.668f, -.148f), .026f)); k.Add(new(V(.075f, 1.748f, -.080f), V(.108f, 1.715f, -.120f), V(.100f, 1.655f, -.112f), .025f)); Done(Cap(.012f)); break;
            case Long: Both(V(.030f, 1.770f, -.090f), V(.105f, 1.750f, -.120f), V(.128f, 1.640f, -.085f), .036f); Both(V(.105f, 1.700f, -.030f), V(.160f, 1.590f, -.050f), V(.128f, 1.440f, -.060f), .038f); Both(V(.115f, 1.670f, .030f), V(.170f, 1.560f, .040f), V(.140f, 1.395f, .030f), .046f); Both(V(.070f, 1.640f, .095f), V(.110f, 1.520f, .150f), V(.085f, 1.385f, .110f), .056f); k.Add(new(V(0, 1.640f, .110f), V(.0f, 1.520f, .175f), V(.010f, 1.375f, .130f), .062f)); Both(V(.050f, 1.785f, .020f), V(.120f, 1.790f, .050f), V(.140f, 1.700f, .080f), .044f); k.Add(new(V(-.02f, 1.775f, -.085f), V(-.05f, 1.765f, -.150f), V(-.085f, 1.690f, -.130f), .030f)); Done(Cap(.016f, 1.715f, 1.52f, 1.60f), .012f); break;
            case Bob: Both(V(.100f, 1.720f, -.030f), V(.168f, 1.640f, -.050f), V(.128f, 1.520f, -.080f), .046f); Both(V(.100f, 1.700f, .050f), V(.180f, 1.620f, .070f), V(.130f, 1.510f, .050f), .056f); k.Add(new(V(0, 1.690f, .100f), V(0, 1.600f, .190f), V(0, 1.505f, .120f), .072f)); Both(V(.06f, 1.68f, .09f), V(.12f, 1.60f, .15f), V(.09f, 1.505f, .11f), .058f); foreach (float x in new[] { -.075f, -.030f, .018f, .066f }) k.Add(new(V(x * .8f, 1.768f, -.080f), V(x, 1.755f, -.152f), V(x * 1.1f + .010f, 1.668f, -.142f), .030f)); Done(Cap(.018f, 1.70f, 1.53f, 1.60f), .012f); break;
            case Quiff: k.Add(new(V(-.030f, 1.760f, -.090f), V(-.050f, 1.850f, -.140f), V(.020f, 1.870f, -.060f), .044f)); k.Add(new(V(.025f, 1.762f, -.090f), V(.030f, 1.862f, -.135f), V(.075f, 1.852f, -.035f), .046f)); k.Add(new(V(-.070f, 1.752f, -.075f), V(-.110f, 1.815f, -.100f), V(-.060f, 1.850f, -.020f), .036f)); k.Add(new(V(.070f, 1.755f, -.070f), V(.115f, 1.810f, -.080f), V(.105f, 1.818f, .010f), .034f)); k.Add(new(V(0, 1.785f, .0f), V(.01f, 1.840f, .040f), V(.0f, 1.790f, .130f), .056f)); Both(V(.055f, 1.775f, .02f), V(.105f, 1.805f, .060f), V(.080f, 1.750f, .125f), .042f); Done(Cap(.007f, 1.715f, 1.555f, 1.605f)); break;
            case Bun: case Tail: Both(V(.012f, 1.770f, -.110f), V(.085f, 1.768f, -.115f), V(.122f, 1.675f, -.010f), .026f); Both(V(.030f, 1.782f, -.060f), V(.110f, 1.785f, -.030f), V(.105f, 1.720f, .080f), .034f); Both(V(.116f, 1.680f, -.060f), V(.136f, 1.620f, -.078f), V(.118f, 1.545f, -.072f), .013f); if (kind == Tail) { k.Add(new(V(0, 1.745f, .130f), V(.0f, 1.800f, .235f), V(.020f, 1.640f, .245f), .046f)); k.Add(new(V(0, 1.735f, .165f), V(-.02f, 1.700f, .245f), V(-.015f, 1.520f, .205f), .044f)); }
                Done(Cap(.010f, 1.715f, 1.575f, 1.612f)); if (kind == Bun) Put(p => { float d = Ball(p, V(0, 1.835f, .070f), .056f); if (d < .02f) { var q = p - V(0, 1.835f, .070f); d += .0035f * MathF.Max(0, MathF.Cos(MathF.Atan2(q.Z, q.X) * 5 + q.Y * 60)); } return d; }, White, Mat.Plain); Put(p => { var c = kind == Bun ? V(0, 1.795f, .056f) : V(0, 1.752f, .145f); var ax = Vector3.Normalize(kind == Bun ? V(0, 1, .35f) : V(0, .45f, 1)); var q = p - c; float t = Vector3.Dot(q, ax); return new Vector2((q - ax * t).Length() - .034f, t).Length() - .0095f; }, Hex(0xe0457a), Mat.Solid, .0055f, 2, 3); break;
            case Curls: { var r = new Random(4); var balls = new List<(Vector3, float)>(); for (int i = 0; i < 70; i++) { float y = 1 - 1.42f * (i + .5f) / 70, a = i * 2.39996f, q = MathF.Sqrt(MathF.Max(0, 1 - y * y)); var c = V(0, 1.672f, .024f) + V(MathF.Cos(a) * q * .142f, y * .138f, MathF.Sin(a) * q * .150f); if (c.Z < -.06f && c.Y < 1.725f || c.Y < 1.56f || MathF.Abs(c.X) > .11f && c.Y < 1.65f && c.Z < .045f) continue; balls.Add((c, .034f + .012f * r.NextSingle())); } var cap = Cap(.012f); Put(p => { float d = cap(p); foreach (var (c, rr) in balls) { float q = Ball(p, c, rr); if (q < d + .02f) d = Min(d, q, .009f); } return d; }, White, Mat.Plain); break; }
            case Crop: Put(Cap(.004f, 1.722f, 1.56f, 1.612f), White, Mat.Plain); break;
            case Parting: k.Add(new(V(-.055f, 1.782f, -.060f), V(.045f, 1.835f, -.135f), V(.128f, 1.700f, -.088f), .042f)); k.Add(new(V(-.055f, 1.790f, -.010f), V(.060f, 1.850f, -.050f), V(.142f, 1.720f, -.020f), .048f)); k.Add(new(V(-.045f, 1.788f, .045f), V(.060f, 1.835f, .060f), V(.128f, 1.700f, .070f), .050f)); k.Add(new(V(-.068f, 1.775f, -.050f), V(-.118f, 1.765f, -.070f), V(-.132f, 1.675f, -.040f), .028f)); k.Add(new(V(-.065f, 1.778f, .020f), V(-.128f, 1.765f, .040f), V(-.128f, 1.680f, .070f), .036f)); Done(Cap(.008f, 1.712f, 1.55f, 1.603f)); break;
            case Beanie:
                Put(Cap(.005f, 1.70f, 1.545f, 1.60f), Hex(0x4a3122), Mat.Solid, .0075f, 2, 5); Put(p => { var a = p; float d = Egg(a, V(0, 1.690f, .020f), V(.147f, .150f, .158f)); d = Max(d, 1.705f - p.Y + p.Z * .22f, .010f); return d < .02f ? d + .0022f * MathF.Max(0, MathF.Cos(MathF.Atan2(p.Z - .02f, p.X) * 22)) : d; }, White, Mat.Plain, .0070f); Put(p => { float y = p.Y - 1.712f + p.Z * .22f; float r = new Vector2(p.X / .150f, (p.Z - .018f) / .162f).Length() - 1; float d = Max(r * .152f, MathF.Abs(y) - .029f, .014f); return d < .02f ? d + .0026f * MathF.Max(0, MathF.Cos(MathF.Atan2(p.Z - .02f, p.X) * 28)) : d; }, Tone(.80f), Mat.Plain, .0062f, 3, 3); Put(p => { float d = Ball(p, V(0, 1.862f, .024f), .036f); return d + .004f * MathF.Sin(p.X * 210) * MathF.Sin(p.Y * 210) * MathF.Sin(p.Z * 210); }, Hex(0xf4efe4), Mat.Solid, .0062f, 2, 7); break;
            case Baseball:
                Put(Cap(.006f, 1.70f, 1.55f, 1.60f), Hex(0x3a261a), Mat.Solid, .0075f, 2, 5); Put(p => { float d = Egg(p, V(0, 1.690f, .016f), V(.142f, .136f, .154f)); d = Max(d, 1.706f - p.Y, .006f); return Groove(d, MathF.Abs(p.X) + S(.0f, .05f, -p.Y + 1.72f) * .02f, .0014f, .006f); }, White, Mat.Plain); Put(p => { float w = p.X / .118f, y = 1.716f - .026f * w * w - MathF.Max(0, -p.Z - .13f) * .22f; float plan = Egg(V(p.X, 0, p.Z), V(0, 0, -.110f), V(.118f, 1, .125f)); return Max(Max(plan, MathF.Abs(p.Y - y) - .0055f, .006f), p.Z + .085f, .006f); }, Tone(.72f), Mat.Plain, .0058f, 3, 3); Put(p => Egg(p, V(0, 1.827f, .016f), V(.013f, .008f, .013f)), Tone(.72f), Mat.Plain, .0045f, 1, 7); Put(p => Max(MathF.Abs(Egg(p, V(0, 1.690f, .016f), V(.142f, .136f, .154f))) - .0035f, new Vector2(p.X, p.Y - 1.758f).Length() - .026f + (p.Z > 0 ? 1 : 0), .003f), Hex(0xf4efe4), Mat.Solid, .0048f, 2, 9); break;
            case Cop:
                Put(Cap(.005f, 1.70f, 1.555f, 1.60f), Hex(0x2a1c14), Mat.Solid, .0075f, 2, 5); uint navy = Hex(0x171b2e); Put(p => { float r = new Vector2(p.X / .140f, (p.Z - .014f) / .152f).Length() - 1; return Max(r * .145f, MathF.Abs(p.Y - 1.735f) - .030f, .008f); }, navy, Mat.Solid, .0065f); Put(p => { float y = p.Y - 1.785f - p.Z * -.10f; float r = new Vector2(p.X / .180f, (p.Z - .010f) / .190f).Length(); return MathF.Max((r - 1) * .16f, MathF.Abs(y) - .026f * MathF.Sqrt(MathF.Max(0, 1 - r * r * .92f)) - .002f) * .8f; }, navy, Mat.Solid, .0070f, 3, 3);
                Put(p => { float w = p.X / .115f, y = 1.712f - .022f * w * w - MathF.Max(0, -p.Z - .13f) * .45f; float plan = Egg(V(p.X, 0, p.Z), V(0, 0, -.115f), V(.112f, 1, .095f)); return Max(Max(plan, MathF.Abs(p.Y - y) - .0055f, .006f), p.Z + .100f, .006f); }, Hex(0x0c0d12), Mat.Solid, .0056f, 3, 7); for (int row = 0; row < 2; row++) for (int half = 0; half < 2; half++) { int rr = row, hh = half; Put(p => { float r = new Vector2(p.X / .1415f, (p.Z - .014f) / .1535f).Length() - 1; float t = MathF.Atan2(p.Z - .014f, p.X) / M.Tau * 26 + rr; float f = t - MathF.Floor(t / 2) * 2; float sq = (MathF.Abs(f - .5f - hh) - .5f) * .034f; if (hh == 0 && f > 1.5f) sq = (MathF.Abs(f - 2.5f) - .5f) * .034f; return MathF.Max(MathF.Max(MathF.Abs(r * .145f) - .0022f, MathF.Abs(p.Y - 1.727f - rr * .0200f) - .0100f), sq); }, hh == 0 ? Hex(0xf2f2ee) : Hex(0x111216), Mat.Solid, .0050f, 2, hh == 0 ? 9 : 10); }
                Put(p => Egg(p, V(0, 1.775f, -.166f), V(.017f, .020f, .007f)), Hex(0xd8dce2), Mat.Solid, .0042f, 1, 11); break;
        }
        return [.. l.Select(x => x with { Pull = kind is Long or Bob or Tail ? x.Pull : all })];
    }

    public const int Specs = 0, Beard = 1, Tash = 2, Cans = 3, Pack = 4, Extras = 5;
    static List<Lump> Extra(int kind)
    {
        var l = new List<Lump>(); Pull h = Only(Head); Vector3 lo = V(-.20f, 1.44f, -.22f), hi = V(.20f, 1.86f, .18f); switch (kind)
        {
            case Specs: l.Add(new(p => { var a = V(MathF.Abs(p.X), p.Y, p.Z); var q = a - V(.0525f, 1.616f, -.134f + MathF.Max(0, a.X - .05f) * .55f); float ring = Box(V(q.X, q.Y, 0), default, V(.036f, .031f, 1), .020f); float d = new Vector2(ring, q.Z).Length() - .0048f; d = MathF.Min(d, Rod(a, V(0, 1.622f, -.140f), V(.018f, 1.622f, -.136f), .0046f)); return MathF.Min(d, Rod(a, V(.088f, 1.624f, -.115f), V(.138f, 1.622f, .010f), .0046f)); }, lo, hi, .0042f, Hex(0x1c1a22), Mat.Solid, h, 9, 2)); break;
            case Beard: l.Add(new(p => { float d = Skully(p, 0, false) - .011f; var a = V(MathF.Abs(p.X), p.Y, p.Z); float top = 1.556f + S(.045f, .095f, a.X) * .060f; if (d > .03f) return d; d = Max(d, p.Y - top, .010f); d = Max(d, p.Z - .010f, .010f); d = Max(d, -(new Vector2(p.X * .72f, p.Y - 1.543f).Length() - .0165f + (p.Z > -.06f ? 1 : 0)), .005f); return d; }, lo, hi, .0062f, White, Mat.Plain, h, 9)); break;
            case Tash: l.Add(new(p => { var a = V(MathF.Abs(p.X), p.Y, p.Z); return Min(Cone(a, V(.004f, 1.565f, -.136f), V(.026f, 1.559f, -.126f), .0088f, .0072f), Cone(a, V(.026f, 1.559f, -.126f), V(.041f, 1.548f, -.110f), .0072f, .0030f), .004f); }, V(-.06f, 1.53f, -.16f), V(.06f, 1.59f, -.08f), .0040f, White, Mat.Plain, h, 9, 2)); break;
            case Cans: l.Add(new(p => { var a = V(MathF.Abs(p.X), p.Y, p.Z) - V(0, 1.625f, .014f); float ang = MathF.Atan2(a.Y, a.X); if (ang < 0) return Vector3.Distance(a, V(.168f, 0, 0)) - .008f; return new Vector2(new Vector2(a.X / .168f, a.Y / .182f).Length() * .172f - .172f, a.Z).Length() - .0095f; }, lo - V(.02f, 0, 0), hi + V(.02f, .02f, 0), .0058f, Hex(0x24242c), Mat.Solid, h, 9)); l.Add(new(p => { var a = V(MathF.Abs(p.X), p.Y, p.Z) - V(.152f, 1.610f, .012f); return Max(MathF.Sqrt(a.Y * a.Y * .85f + a.Z * a.Z) - .040f, MathF.Abs(a.X) - .019f, .014f); }, lo - V(.02f, 0, 0), hi + V(.02f, 0, 0), .0062f, Hex(0xe0322a), Mat.Solid, h, 10)); break;
            default: { Pull b = Trunk(0); Vector3 q0 = V(-.24f, .90f, -.20f), q1 = V(.24f, 1.48f, .34f); l.Add(new(p => { float d = Box(p, V(0, 1.215f, .200f), V(.128f, .175f, .072f), .050f); d = Min(d, Box(p, V(0, 1.130f, .275f), V(.098f, .080f, .032f), .026f), .012f); return Groove(d, MathF.Abs(p.Y - 1.305f) + (p.Z < .15f ? .02f : 0), .0020f, .006f); }, q0, q1, .0085f, White, Mat.Plain, Only(Chest), 9)); l.Add(new(p => { var a = V(MathF.Abs(p.X), p.Y, p.Z); float t = Torso(p, .032f, .02f, .9f); float s = MathF.Abs(a.X - .108f - MathF.Max(0, 1.18f - a.Y) * .35f) - .021f; return Max(MathF.Abs(t + .010f) - .0185f, MathF.Max(s, MathF.Max(1.02f - a.Y, a.Y - 1.46f)), .006f); }, q0, q1, .0080f, Tone(.55f), Mat.Plain, b, 10)); break; }
        }
        return l;
    }

    // ---------------------------------------------------------------- into triangles
    public const int Levels = 3; public sealed record Baked(SkinVertex[] V, uint[] I);
    static Baked Bake(List<Lump> lumps, int level)
    {
        var V = new List<SkinVertex>(); var I = new List<uint>(); Span<float> w = stackalloc float[Count]; Span<int> q = stackalloc int[4]; Span<float> qw = stackalloc float[4]; foreach (var u in lumps)
        {
            if (u.Until < 0 ? level == 0 : level >= u.Until) continue; float h = level switch { 0 => u.Fine < .0056f ? u.Fine * 1.2f : u.Fine * 1.6f, 1 => MathF.Max(u.Fine * 2.7f, .0165f), _ => .042f }; /* tiny trims stay fine; big plain cloth doesn't need it */ var (P, N, T) = Wrap(u.F, u.Lo - new Vector3(h * 2), u.Hi + new Vector3(h * 2), h); uint at = (uint)V.Count; uint col = u.Col & 0xffffffu | (uint)(u.Line * 15 + 10) << 24;
            for (int k = 0; k < P.Count; k++)
            {
                w.Clear(); u.Pull(P[k], w); uint b = 0; float sum = 0; for (int j = 0; j < 4; j++) { int best = 0; for (int z = 1; z < Count; z++) if (w[z] > w[best]) best = z; q[j] = best; qw[j] = w[best]; w[best] = -1; if (qw[j] < 0) qw[j] = 0; sum += qw[j]; }
                int left = 255; uint ww = 0; for (int j = 3; j >= 0; j--) { int v = j == 0 ? left : Math.Min(left, (int)MathF.Round(qw[j] / sum * 255)); left -= v; ww |= (uint)v << j * 8; b |= (uint)q[j] << j * 8; } V.Add(new() { P = P[k], N = N[k], C = col, M = (float)u.Mat, Bones = b, Weights = ww });
            }
            foreach (var t in T) I.Add(at + t);
        }
        return new([.. V], [.. I]);
    }
    /// Hair is lit mostly as one round shape, so light and shade fall across the head and not on every lock.
    static Baked Combed(Baked b) { var c = J[Head] + new Vector3(0, .10f, 0); for (int i = 0; i < b.V.Length; i++) { ref var v = ref b.V[i]; v.N = Vector3.Normalize(v.N * .30f + Vector3.Normalize(v.P - c) * .70f); } return b; }
    /// Every part anyone can be made of, at each level of detail.
    public static Dictionary<(char part, int kind, int level), Baked> All()
    {
        var jobs = new List<(char, int, Func<List<Lump>>)>(); void J_(char c, int n, Func<int, List<Lump>> f) { for (int i = 0; i < n; i++) { int k = i; jobs.Add((c, k, () => f(k))); } } J_('t', Tops, Top); J_('b', Bottoms, Bottom); J_('s', 2, Shoe); J_('p', 1, _ => Palms()); J_('a', 1, _ => BareArms()); J_('h', 3, Skull_); J_('d', Dos, Hair); J_('x', Extras, Extra);
        return jobs.SelectMany(j => Enumerable.Range(0, Levels).Select(l => (j, l))).AsParallel().Select(q => ((q.j.Item1, q.j.Item2, q.l), q.j.Item1 == 'd' ? Combed(Bake(q.j.Item3(), q.l)) : Bake(q.j.Item3(), q.l))).ToDictionary(x => x.Item1, x => x.Item2);
    }
}

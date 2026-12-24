using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using Phyrexian;
using B = ColleyGate.Game.Motion.B;
namespace ColleyGate.Game;

/// The people: one continuous skinned body each, in three outfits, five heads of hair and three levels of detail.
public static class Figures
{
    public enum Dye : byte { Skin, Top, Legs, Hair, Shirt, Shoes }
    public const int Outfits = 3, Hairs = 5, Lods = 3; static readonly uint White = ~0u;
    static uint Grey(float v, float a = 1) => M.Rgba(v, v, v, a);
    static Skin W(B a, Dye d) => new((byte)a, 0, 0, (byte)d); static Skin W(B a, B b, float t, Dye d) => new((byte)a, (byte)b, (byte)(M.Clamp(t, 0, 1) * 255), (byte)d);
    /// Height, width, depth, forward offset, squareness and how creased the cloth is.
    record struct Key(float Y, float Rx, float Rz, float X = 0, float Z = 0, float Sq = 2, float Fold = .3f);
    static Key Mix(Key a, Key b, Key c, Key d, float t)
    { float H(float p, float q, float r, float s) { float m0 = (r - p) * .5f, m1 = (s - q) * .5f, u = t * t, v = u * t; return (2 * v - 3 * u + 1) * q + (v - 2 * u + t) * m0 + (3 * u - 2 * v) * r + (v - u) * m1; } return new(M.Lerp(b.Y, c.Y, t), MathF.Max(.002f, H(a.Rx, b.Rx, c.Rx, d.Rx)), MathF.Max(.002f, H(a.Rz, b.Rz, c.Rz, d.Rz)), H(a.X, b.X, c.X, d.X), H(a.Z, b.Z, c.Z, d.Z), M.Lerp(b.Sq, c.Sq, t), M.Lerp(b.Fold, c.Fold, t)); }
    static List<Key> Curve(Key[] k, int per) { var l = new List<Key>(); for (int i = 0; i + 1 < k.Length; i++) for (int j = 0; j < per; j++) l.Add(Mix(k[Math.Max(i - 1, 0)], k[i], k[i + 1], k[Math.Min(i + 2, k.Length - 1)], j / (float)per)); l.Add(k[^1]); return l; }
    static void Tube(SkinBuilder o, Key[] keys, int per, int seg, Func<float, Vector3, Skin> skin, Mat mat, uint col, Func<Vector3, float, Vector3>? shape = null)
    {
        var r = Curve(keys, per); Vector3 P(int i, int j) { float a = j % seg * M.Tau / seg, c = MathF.Cos(a), s = MathF.Sin(a), e = 2 / r[i].Sq; var q = new Vector3(r[i].X + MathF.Sign(c) * MathF.Pow(MathF.Abs(c), e) * r[i].Rx, r[i].Y, r[i].Z + MathF.Sign(s) * MathF.Pow(MathF.Abs(s), e) * r[i].Rz); return shape != null ? shape(q, a) : q; }
        o.Sheet(r.Count, seg + 1, P, (i, j) => skin(r[i].Y, P(i, j)), (i, j) => (new(j / (float)seg * M.Tau * (r[i].Rx + r[i].Rz) / 2, r[i].Y), (col & 0xffffff) | (uint)(M.Clamp(r[i].Fold, 0, 1) * 255) << 24), mat);
    }
    static void Ball(SkinBuilder o, Vector3 c, Vector3 r, int n, Skin w, Mat mat, uint col) => o.Sheet(n + 1, n * 2 + 1, (i, j) => { float t = i * M.Pi / n, a = j % (n * 2) * M.Pi / n; return c + new Vector3(MathF.Cos(a) * MathF.Sin(t), MathF.Cos(t), MathF.Sin(a) * MathF.Sin(t)) * r; }, (_, _) => w, (_, _) => (default, col), mat, c);

    /// Neck to toe. Outfit 0 is a hooded zip jacket and jeans, 1 a jumper, 2 a long coat.
    public static SkinBuilder Body(int outfit, int lod)
    {
        var o = new SkinBuilder(); int per = lod == 0 ? 4 : lod == 1 ? 2 : 1, big = lod == 0 ? 32 : lod == 1 ? 16 : 8, mid = lod == 0 ? 20 : lod == 1 ? 10 : 6; float bulk = outfit == 1 ? -.004f : 0;
        Skin Trunk(float y, Vector3 p) => y < 1.00f ? W(B.Pelvis, Dye.Top) : y < 1.12f ? W(B.Pelvis, B.Spine, (y - 1.00f) / .12f, Dye.Top) : y < 1.27f ? W(B.Spine, B.Chest, (y - 1.12f) / .15f, Dye.Top) : W(B.Chest, Dye.Top);
        // hips and trunk
        Tube(o, [new(.80f, .03f, .05f), new(.83f, .115f, .098f, Sq: 2.3f), new(.90f, .165f, .118f, Sq: 2.4f, Fold: .6f), new(.98f, .160f, .112f, Sq: 2.3f), new(1.02f, .150f, .105f)], per, big, (y, p) => { var l = p.X < 0 ? B.LegL : B.LegR; return y < .90f ? W(B.Pelvis, l, .5f * M.Smooth(.02f, .10f, MathF.Abs(p.X)) * (1 - M.Smooth(.83f, .90f, y)), Dye.Legs) : W(B.Pelvis, Dye.Legs); }, Mat.Cloth, White);
        var trunk = new Key[] { new(.905f, .168f + bulk, .122f, Z: .002f, Sq: 2.4f, Fold: .55f), new(.930f, .177f + bulk, .131f, Z: .002f, Sq: 2.4f, Fold: .8f), new(.985f, .178f + bulk, .133f, Z: .002f, Sq: 2.4f, Fold: .9f), new(1.08f, .163f + bulk, .120f, Z: 0, Sq: 2.4f, Fold: .7f), new(1.20f, .172f + bulk, .123f, Z: -.004f, Sq: 2.5f, Fold: .35f), new(1.29f, .184f + bulk, .124f, Z: -.002f, Sq: 2.5f, Fold: .35f), new(1.355f, .182f, .108f, Z: .006f, Sq: 2.4f, Fold: .25f), new(1.400f, .150f, .088f, Z: .012f, Sq: 2.2f, Fold: .2f), new(1.432f, .098f, .070f, Z: .014f, Fold: .1f), new(1.452f, .062f, .060f, Z: .012f, Fold: 0) };
        Tube(o, trunk, per, big, Trunk, Mat.Cloth, White);
        if (outfit != 2) Tube(o, [new(.897f, .160f, .114f, Z: .002f, Sq: 2.4f, Fold: 0), new(.899f, .172f + bulk, .126f, Z: .002f, Sq: 2.4f, Fold: 0), new(.940f, .175f + bulk, .129f, Z: .002f, Sq: 2.4f, Fold: 0), new(.944f, .170f + bulk, .124f, Z: .002f, Sq: 2.4f, Fold: 0)], 1, big, Trunk, Mat.Cloth, Grey(.80f));
        else Tube(o, [new(1.00f, .172f, .127f, Z: .002f, Sq: 2.4f, Fold: .3f), new(.90f, .186f, .142f, Z: .003f, Sq: 2.4f, Fold: .5f), new(.76f, .200f, .158f, Z: .004f, Sq: 2.3f, Fold: .7f), new(.60f, .212f, .172f, Z: .006f, Sq: 2.2f, Fold: .8f), new(.595f, .204f, .164f, Z: .006f, Sq: 2.2f, Fold: 0)], per, big, (y, p) => W(B.Pelvis, p.X < 0 ? B.LegL : B.LegR, (1 - M.Smooth(.62f, .92f, y)) * .62f * M.Smooth(.0f, .06f, MathF.Abs(p.X)), Dye.Top), Mat.Cloth, White, (p, a) => { float k = 1 - M.Smooth(.60f, .95f, p.Y); return p + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * .010f * k * MathF.Sin(a * 7 + 1); });
        // neck, and what shows at the collar
        Tube(o, [new(1.36f, .070f, .062f, Z: .012f), new(1.43f, .055f, .055f, Z: .012f), new(1.48f, .048f, .052f, Z: .012f), new(1.53f, .049f, .054f, Z: .010f)], Math.Min(per, 2), mid, (y, _) => W(B.Chest, B.Neck, (y - 1.40f) / .05f, Dye.Skin), Mat.Skin, White);
        if (outfit == 1) Tube(o, [new(1.435f, .088f, .072f, Z: .012f, Fold: 0), new(1.455f, .070f, .066f, Z: .011f, Fold: 0), new(1.468f, .062f, .062f, Z: .011f, Fold: 0), new(1.462f, .054f, .056f, Z: .011f, Fold: 0)], 1, mid, (y, _) => W(B.Chest, B.Neck, .35f, Dye.Top), Mat.Cloth, Grey(.84f));
        else
        {
            // a zip or a row of buttons down the front, and a collar that stands open over a T-shirt
            var line = Curve(trunk, 4); float Front(float y) { int i = 0; while (i < line.Count - 2 && line[i + 1].Y < y) i++; float t = M.Clamp((y - line[i].Y) / (line[i + 1].Y - line[i].Y), 0, 1); return M.Lerp(line[i].Z - line[i].Rz, line[i + 1].Z - line[i + 1].Rz, t); }
            if (lod < 2) { o.Sheet(12, 3, (i, j) => { float y = .905f + (1.300f - .905f) * i / 11f; return new((j - 1) * (outfit == 0 ? .0045f : .012f) + (outfit == 0 ? 0 : .012f), y, Front(y) - (j == 1 ? .0040f : .0022f)); }, (i, _) => Trunk(.905f + .395f * i / 11f, default), (_, _) => (default, outfit == 0 ? M.Rgba(.36f, .36f, .39f, 0) : Grey(.90f, 0)), Mat.Cloth, new(0, 1.1f, .1f), null, false); if (outfit == 2) for (int i = 0; i < 4; i++) { float y = .95f + i * .095f; Ball(o, new(.012f, y, Front(y) - .005f), new(.0075f, .0075f, .003f), 5, Trunk(y, default), Mat.Cloth, M.Rgba(.35f, .30f, .27f, 0)); } }
            if (lod < 2) foreach (int sd in new[] { -1, 1 }) o.Sheet(6, 4, (i, j) => { float v = i / 5f, u = j / 3f, y = 1.292f + v * .150f, ed = .003f + .042f * v; float x = ed + u * (.010f + .020f * MathF.Sin(v * 2.6f)); return new(sd * x, y, -(.1225f - .056f * MathF.Pow(v, 1.7f)) - .0035f - .0045f * MathF.Sin(u * 3) + .16f * x * x * 9 * v); }, (_, _) => W(B.Chest, Dye.Top), (i, j) => (new(j * .02f, i * .03f), Grey(.86f, 0)), Mat.Cloth, new(0, 1.36f, .10f), null, false);          // turned-back edges
            int n = lod == 0 ? 28 : 12; Vector3 C(int i, int j) { float u = j / (n - 1f) * 2 - 1, a = M.Pi / 2 + u * 2.55f, f = MathF.Abs(u), h = i / 3f; float rx = .092f - .012f * h + .012f * f * f, rz = .074f - .004f * h + .026f * f * f, y = 1.418f + h * (.056f - .026f * f * f) - .030f * f * f * f; float w = i == 3 ? .92f : 1; return new(MathF.Cos(a) * rx * w, y - (i == 3 ? .006f : 0), .012f + MathF.Sin(a) * rz * w); } o.Sheet(4, n, C, (_, _) => W(B.Chest, B.Neck, .15f, Dye.Top), (i, j) => (new(j * .02f, i * .02f), Grey(outfit == 2 ? .82f : .90f, 0)), Mat.Cloth, new(0, 1.43f, .012f), null, false);
            if (lod < 2) o.Sheet(4, 7, (i, j) => { float v = i / 3f, u = j / 6f * 2 - 1, y = 1.300f + v * .130f, hw = .003f + .040f * v; return new(u * hw, y, -(.1225f - .052f * MathF.Pow(v, 1.7f)) - .004f + .010f * u * u * v); }, (_, _) => W(B.Chest, Dye.Shirt), (i, j) => (new(j * .02f, i * .04f), Grey(1, 0)), Mat.Cloth, new(0, 1.36f, .10f), null, false);
        }
        if (outfit == 0 && lod < 2) { int n = lod == 0 ? 24 : 12, q = lod == 0 ? 10 : 6; o.Sheet(n, q + 1, (i, j) => { float u = i / (n - 1f) * 2 - 1, a = M.Pi / 2 + u * 1.75f, b = j % q * M.Tau / q, th = .036f * MathF.Sqrt(MathF.Max(.02f, 1 - u * u * .85f)); var c = new Vector3(MathF.Cos(a) * .098f, 1.418f - .030f * (1 - u * u), .030f + MathF.Sin(a) * .080f); return c + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * MathF.Cos(b) * th + Vector3.UnitY * MathF.Sin(b) * th * (1.0f); }, (_, _) => W(B.Chest, Dye.Top), (i, j) => (new(i * .02f, j * .02f), Grey(.93f, .5f)), Mat.Cloth, null); }          // hood lying on the shoulders
        foreach (int s in new[] { -1, 1 })
        {
            B ua = s < 0 ? B.ArmL : B.ArmR, th = s < 0 ? B.LegL : B.LegR; float x = s * Motion.ShoulderX; float cuff = outfit == 2 ? .004f : 0;
            // sleeve: the shoulder cap shares the chest's bone so the join never opens
            Tube(o, [new(1.424f, .012f, .012f, x - s * .050f, .008f, Fold: .1f), new(1.418f, .040f, .046f, x - s * .034f, .008f, Fold: .2f), new(1.392f, .056f, .060f, x - s * .014f, .006f, Fold: .35f), new(1.345f, .060f, .064f, x - s * .002f, .004f, Fold: .5f), new(1.27f, .054f, .058f, x, .002f, Fold: .4f), new(1.17f, .049f, .053f, x, 0, Fold: .7f), new(1.115f, .050f, .053f, x, -.002f, Fold: 1f), new(1.05f, .047f, .050f, x, -.002f, Fold: .7f), new(.95f, .041f + cuff, .044f + cuff, x, 0, Fold: .7f), new(.905f, .042f + cuff, .045f + cuff, x, 0, Fold: .9f), new(.892f, .036f + cuff, .039f + cuff, x, 0, Fold: .2f)], per, mid,
                (y, p) => y > 1.30f ? W(B.Chest, ua, M.Smooth(1.435f, 1.33f, y) * .55f + .45f * M.Smooth(.10f, .17f, MathF.Abs(p.X)), Dye.Top) : W(ua, ua + 1, M.Smooth(1.175f, 1.055f, y), Dye.Top), Mat.Cloth, White);
            Tube(o, [new(.896f, .030f, .033f, x, Fold: 0), new(.894f, .0365f + cuff, .040f + cuff, x, Fold: 0), new(.862f, .034f + cuff, .037f + cuff, x, Fold: 0), new(.859f, .026f, .029f, x, Fold: 0)], 1, mid, (_, _) => W(ua + 1, Dye.Top), Mat.Cloth, Grey(.80f));
            // hand
            var hb = W(ua + 2, Dye.Skin); Tube(o, [new(.885f, .0215f, .0255f, x), new(.850f, .0205f, .0275f, x), new(.815f, .0190f, .0380f, x, -.003f), new(.782f, .0165f, .0410f, x, -.004f), new(lod == 2 ? .69f : .762f, .0120f, lod == 2 ? .024f : .0390f, x, -.004f), new(lod == 2 ? .68f : .758f, .004f, .020f, x, -.004f)], Math.Min(per, 2), lod == 0 ? 14 : 6, (y, _) => y > .87f ? W(ua + 1, ua + 2, .5f, Dye.Skin) : hb, Mat.Skin, White);
            if (lod < 2) for (int f = 0; f < 5; f++)
                {
                    bool thumb = f == 4; float z0 = thumb ? -.036f : -.034f + f * .0195f, len = thumb ? .056f : new[] { .066f, .075f, .070f, .056f }[f], rad = thumb ? .0098f : .0086f - (f == 3 ? .0012f : 0), curl = thumb ? .35f : .45f + f * .10f; var root = new Vector3(x + (thumb ? -s * .004f : 0), thumb ? .824f : .772f, z0); int n = lod == 0 ? 7 : 4, q = lod == 0 ? 8 : 4;
                    Vector3 C(float u) { float a = curl * u * 1.4f; return thumb ? root + new Vector3(-s * .012f * u, -len * u * .86f, -.024f * u * (1.3f - u * .6f)) : root + new Vector3(-s * MathF.Sin(a) * len * u * .75f, -MathF.Cos(a * .7f) * len * u, (1.5f - f) * -.003f * u); }
                    o.Sheet(n, q + 1, (i, j) => { float u = i / (n - 1f), b = j % q * M.Tau / q, r = rad * (1 - .25f * u) * MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(M.Clamp((u - .72f) / .28f, 0, 1), 2.4f))) + .0002f; return C(u) + new Vector3(MathF.Cos(b) * r, 0, MathF.Sin(b) * r); }, (_, _) => hb, (_, _) => (default, White), Mat.Skin);
                }
            // trouser leg
            float lx = s * Motion.HipX; Tube(o, [new(.925f, .060f, .085f, lx * .92f, .004f, Fold: .4f), new(.88f, .082f, .100f, lx * .98f, .004f, 2.1f, .7f), new(.80f, .082f, .094f, lx * 1.02f, .002f, 2.1f, .5f), new(.66f, .070f, .078f, lx * 1.03f, 0, 2.1f, .35f), new(.545f, .061f, .067f, lx, 0, 2.1f, .7f), new(.485f, .060f, .064f, lx, -.004f, 2.1f, 1f), new(.41f, .058f, .064f, lx, .004f, 2.1f, .6f), new(.28f, .055f, .063f, lx, .008f, 2.1f, .5f), new(.16f, .054f, .062f, lx, .006f, 2.1f, 1f), new(.095f, .058f, .070f, lx, .002f, 2.1f, 1f), new(.070f, .057f, .070f, lx, .000f, 2.1f, .3f), new(.075f, .046f, .056f, lx, .002f, 2.1f, 0)], per, mid,
                (y, _) => y > .60f ? W(B.Pelvis, th, M.Smooth(.94f, .80f, y) * .5f + .5f * M.Smooth(.90f, .84f, y), Dye.Legs) : y > .16f ? W(th, th + 1, M.Smooth(.545f, .425f, y), Dye.Legs) : W(th + 1, th + 2, .35f * M.Smooth(.14f, .08f, y), Dye.Legs), Mat.Cloth, White);
            Shoe(o, lx, th + 2, lod);
        }
        return o;
    }
    static void Shoe(SkinBuilder o, float x, B foot, int lod)
    {
        // heel to toe: half width, top of the upper, forward position
        (float z, float w, float top)[] k = [(.078f, .006f, .060f), (.074f, .026f, .088f), (.055f, .036f, .104f), (.020f, .038f, .112f), (-.020f, .038f, .104f), (-.060f, .043f, .078f), (-.105f, .048f, .062f), (-.145f, .046f, .054f), (-.172f, .034f, .044f), (-.186f, .008f, .030f)]; int n = lod == 0 ? 19 : 10, m = lod == 0 ? 17 : lod == 1 ? 9 : 7;
        (float z, float w, float top) At(int i) { float u = i / (n - 1f) * (k.Length - 1); int a = Math.Min((int)u, k.Length - 2); float t = u - a; return (M.Lerp(k[a].z, k[a + 1].z, t), M.Lerp(k[a].w, k[a + 1].w, t), M.Lerp(k[a].top, k[a + 1].top, t)); }
        o.Sheet(n, m, (i, j) => { var c = At(i); float a = j % (m - 1) * M.Tau / (m - 1); float s = MathF.Sin(a), q = MathF.Cos(a); return new(x + MathF.Sign(q) * MathF.Pow(MathF.Abs(q), .75f) * c.w * (s > 0 ? 1 - .28f * s * s : 1), s > 0 ? .022f + (c.top - .022f) * MathF.Pow(s, .9f) : .022f + .006f * s, c.z); }, (_, _) => W(foot, Dye.Shoes), (i, j) => (new(j * .02f, i * .02f), Grey(1, 0)), Mat.Cloth);
        o.Sheet(n, m, (i, j) => { var c = At(i); float a = j % (m - 1) * M.Tau / (m - 1), s = MathF.Sin(a), q = MathF.Cos(a); return new(x + MathF.Sign(q) * MathF.Pow(MathF.Abs(q), .5f) * (c.w + .0035f), .014f + MathF.Sign(s) * MathF.Pow(MathF.Abs(s), .4f) * .013f, c.z * 1.015f); }, (_, _) => W(foot, Dye.Shoes), (_, _) => (default, M.Rgba(.93f, .92f, .89f, .12f)), Mat.Cloth);
        if (lod == 0) for (int i = 0; i < 4; i++) { float z = -.018f - i * .017f, y = .101f - i * .0088f; o.Sheet(2, 5, (a, j) => { float u = j / 4f * 2 - 1; return new(x + u * .020f, y - .006f * u * u + .0035f, z + (a - .5f) * .0055f); }, (_, _) => W(foot, Dye.Shoes), (_, _) => (default, M.Rgba(.96f, .96f, .94f, .12f)), Mat.Cloth, new(x, 0, z), null, false); }
    }

    const float HeadS = 1.07f; static readonly Vector3 Chin = new(0, Motion.HeadY, .002f);
    /// Half width and front/back depth of the skull, chin at 0, crown at .24.
    static readonly (float y, float rx, float rz, float z)[] Skull = [(0, .002f, .002f, -.062f), (.002f, .012f, .012f, -.061f), (.010f, .026f, .031f, -.048f), (.026f, .043f, .056f, -.031f), (.046f, .056f, .074f, -.018f), (.070f, .066f, .086f, -.008f), (.098f, .072f, .093f, -.003f), (.128f, .076f, .098f, .000f), (.160f, .077f, .101f, .003f), (.192f, .071f, .094f, .006f), (.219f, .052f, .070f, .008f), (.236f, .025f, .034f, .008f), (.240f, .002f, .002f, .008f)];
    static (float rx, float rz, float z) SkullAt(float y) { int i = 0; while (i < Skull.Length - 2 && Skull[i + 1].y < y) i++; var a = Skull[Math.Max(0, i - 1)]; var b = Skull[i]; var c = Skull[i + 1]; var d = Skull[Math.Min(i + 2, Skull.Length - 1)]; float t = M.Clamp((y - b.y) / (c.y - b.y), 0, 1); float H(float p, float q, float r, float s) { float m0 = (r - p) * .5f, m1 = (s - q) * .5f, u = t * t, v = u * t; return (2 * v - 3 * u + 1) * q + (v - 2 * u + t) * m0 + (3 * u - 2 * v) * r + (v - u) * m1; } return (MathF.Max(.001f, H(a.rx, b.rx, c.rx, d.rx)), MathF.Max(.001f, H(a.rz, b.rz, c.rz, d.rz)), H(a.z, b.z, c.z, d.z)); }
    static Vector3 Face(float y, float a)
    {
        var (rx, rz, z) = SkullAt(y); float c = MathF.Cos(a), s = MathF.Sin(a); var p = new Vector3(c * rx, y, s * rz + z); if (s > 0) return p; float x = p.X; float G(float cx, float cy, float sx, float sy) { float u = (x - cx) / sx, v = (y - cy) / sy; return MathF.Exp(-(u * u + v * v)); }
        float ax = MathF.Abs(x); p.Z -= .0135f * G(0, .0640f, .0070f, .0085f) + .0060f * G(0, .084f, .0050f, .0180f) + .0022f * G(0, .036f, .016f, .007f) + .0030f * G(0, .008f, .016f, .009f) + .0030f * MathF.Exp(-((ax - .036f) * (ax - .036f) / .0004f + (y - .066f) * (y - .066f) / .00035f)); p.Z += .0052f * MathF.Exp(-((ax - .0330f) * (ax - .0330f) / .00026f + (y - .099f) * (y - .099f) / .00022f)); return p;
    }
    /// The face is a smooth surface; its features are painted by the shader so they stay sharp at any size and can move.
    public static SkinBuilder Head(int lod)
    {
        var o = new SkinBuilder(); int n = lod == 0 ? 44 : lod == 1 ? 18 : 9, m = lod == 0 ? 56 : lod == 1 ? 24 : 12; var hb = W(B.Head, Dye.Skin); Vector3 At(float y, float a) => Chin + Face(y, a) * HeadS;
        o.Sheet(n, m + 1, (i, j) => { float u = i / (n - 1f), y = .24f * (u * .75f + .25f * (.5f - .5f * MathF.Cos(u * M.Pi))); float a = j % m * M.Tau / m; a += .24f * MathF.Sin(2 * a) * 0; return At(y, a); }, (i, j) => hb, (i, j) => { var p = At(.24f * (i / (n - 1f) * .75f + .25f * (.5f - .5f * MathF.Cos(i / (n - 1f) * M.Pi))), j % m * M.Tau / m) - Chin; return (new Vector2(p.X, p.Y) / HeadS, M.Rgba(1, 1, 1, p.Z < .01f ? 1 : 0)); }, Mat.Face, Chin + new Vector3(0, .12f, 0),
            (i, j, N) => { var p = At(.24f * (i / (n - 1f) * .75f + .25f * (.5f - .5f * MathF.Cos(i / (n - 1f) * M.Pi))), j % m * M.Tau / m) - Chin; return Vector3.Lerp(N, Vector3.Normalize((p - new Vector3(0, .115f, .010f)) * new Vector3(1.05f, .62f, .92f)), p.Z < 0 ? .72f : .4f); });          // drawn faces are lit as one simple form
        foreach (int s in new[] { -1, 1 }) { Ball(o, Chin + new Vector3(s * .0775f, .094f, .012f) * HeadS, new(.0075f, .026f, .0150f), lod == 0 ? 8 : 4, hb, Mat.Skin, White); if (lod == 0) Ball(o, Chin + new Vector3(s * .0815f, .096f, .010f) * HeadS, new(.0050f, .017f, .0085f), 6, hb, Mat.Skin, M.Rgba(.86f, .72f, .68f)); }
        return o;
    }
    /// 0 tousled crop, 1 long, 2 beanie, 3 bob, 4 ponytail.
    public static SkinBuilder Hair(int kind, int lod)
    {
        var o = new SkinBuilder(); var rnd = new Random(kind * 7 + 5); float R() => (float)rnd.NextDouble(); var hub = new Vector3(0, .130f, .006f);
        Vector3 On(float a, float t, float up) { float y = .150f + .100f * MathF.Cos(t), k = MathF.Sin(MathF.Min(t, 1.62f)); if (t > 1.57f) y = .150f - (t - 1.57f) * .105f; float nape = t > 1.57f ? M.Smooth(1.57f, 2.5f, t) * .016f * MathF.Max(0, MathF.Sin(a)) : 0; return new(MathF.Cos(a) * (.0790f + up) * k, y + up * MathF.Max(0, MathF.Cos(t)), MathF.Sin(a) * (.103f + up) * k + .006f - nape); }
        Skin Sway(Vector3 p, float root) { float w = M.Smooth(.150f, -.02f, p.Y) * M.Smooth(-.06f, .02f, p.Z) * root; return W(B.Head, B.Hair, w, Dye.Hair); }
        float Edge(float a) { float f = -MathF.Sin(a); return f > .45f ? 1.03f : f > .05f ? M.Lerp(1.72f, 1.03f, (f - .05f) / .40f) : kind == 0 ? 2.25f : 2.35f; }
        int seg = lod == 0 ? 40 : lod == 1 ? 20 : 10, ring = lod == 0 ? 14 : lod == 1 ? 8 : 5; o.Sheet(ring, seg + 1, (i, j) => { float a = j % seg * M.Tau / seg, t = .02f + (Edge(a) - .02f) * (1 - i / (ring - 1f)); return Chin + On(a, t, kind == 2 ? .009f : .0065f) * HeadS; }, (_, _) => W(B.Head, Dye.Hair), (i, j) => (new(j * .012f, (1 - i / (ring - 1f)) * .8f), Grey(.86f, .5f)), Mat.Hair, Chin + hub);
        if (kind == 2) { o.Sheet(10, seg + 1, (i, j) => { float u = 1 - i / 9f; return Chin + On(j % seg * M.Tau / seg, .02f + 1.17f * u, .018f + (u > .72f ? .006f : 0) + .010f * MathF.Cos(u * 1.6f)) * HeadS; }, (_, _) => W(B.Head, Dye.Shirt), (i, j) => (new(j * .013f, i * .02f), Grey(i < 3 ? .82f : 1, .25f)), Mat.Cloth, Chin + hub); if (lod == 0) Ball(o, Chin + new Vector3(0, .275f, .008f) * HeadS, new(.024f, .022f, .024f), 7, W(B.Head, Dye.Shirt), Mat.Cloth, Grey(1.0f, 1)); }
        void Lock(float a, float t0, float t1, float wide, float lift, float sweep, float drop = 0, float tip = 1.9f)
        {
            int n = lod == 0 ? 11 : lod == 1 ? 6 : 4; const int m = 5; float shade = .88f + .24f * R(), rnd1 = R(); Vector3 C(float u) { var q = On(a + sweep * u * u, M.Lerp(t0, t1, u), .0085f + lift * MathF.Sin(u * 2.4f)); q.Y -= drop * u * u; return q; }
            float Wd(float u) => wide * MathF.Pow(MathF.Max(0, 1 - MathF.Pow(u, tip)), .72f) * M.Smooth(-.30f, .30f, u) + .0002f; (Vector3 c, Vector3 s, Vector3 o) F(float u) { var c = C(u); var d = Vector3.Normalize(C(MathF.Min(u + .02f, 1.02f)) - C(u - .02f)); var ou = Vector3.Normalize(new Vector3(c.X, MathF.Max(0, c.Y - .15f), c.Z - .006f) + new Vector3(0, .0001f, 0)); var sd = Vector3.Normalize(Vector3.Cross(ou, d)); return (c, sd, Vector3.Cross(d, sd)); }
            o.Sheet(n, m, (i, j) => { float u = i / (n - 1f), e = j / (m - 1f) * 2 - 1; var (c, s, ou) = F(u); return Chin + (c + s * e * Wd(u) + ou * (1 - e * e) * Wd(u) * .42f) * HeadS; }, (i, j) => Sway(C(i / (n - 1f)), kind is 1 or 4 ? 1 : .35f), (i, j) => (new((j / (m - 1f) - .5f) * .05f + rnd1, i / (n - 1f)), Grey(shade, 1)), Mat.Hair, Chin + hub,
                (i, j, N) => { var (c, s, _) = F(i / (n - 1f)); float e = j / (m - 1f) * 2 - 1; return Vector3.Normalize(c - hub) + s * e * .60f; }, false);
        }
        if (kind == 2) { foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Lock(-M.Pi / 2 + s * (.35f + i * .40f), 1.05f, 1.50f + i * .22f, .015f, .004f, s * .15f); if (lod < 2) for (int i = 0; i < 9; i++) Lock(.2f + i * .345f, 1.15f, 2.30f + .15f * R(), .024f, .003f, (R() - .5f) * .2f, .010f); return o; }
        float front = -M.Pi / 2; int fringe = lod == 2 ? 6 : 15; if (lod < 2) for (int i = 0; i < 9; i++) { float k = i / 4f - 1; Lock(front + k * .98f, .30f, 1.52f + .06f * R() + .20f * k * k, .024f, .006f, (k < -.15f ? -.16f : .20f), 0, 2.6f); }
        for (int i = 0; i < fringe; i++) { float k = i / (fringe - 1f) * 2 - 1, part = k < -.15f ? -.20f : .24f; Lock(front + k * 1.02f, .36f + .10f * R(), 1.63f + .20f * R() + .16f * k * k, (lod == 2 ? .030f : .0165f) + .006f * R(), .009f + .006f * R(), part * (.5f + R() * .6f), 0, 1.8f + R()); }
        float side = kind switch { 1 => 2.75f, 3 => 2.52f, 4 => 2.20f, _ => 1.98f }; foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Lock(front + s * (1.12f + i * .20f), .50f, side - i * .06f + .05f * R(), .0150f, .005f, s * .07f, kind == 1 ? .055f : 0);
        int back = lod == 2 ? 7 : lod == 1 ? 14 : 22; float wb = lod == 2 ? .045f : lod == 1 ? .026f : .0195f; for (int i = 0; i < back; i++) { float a = .02f + (M.Pi - .04f) * i / (back - 1f); float end = kind switch { 1 => 2.9f, 3 => 2.62f, 4 => 2.1f, _ => 2.12f + .26f * R() }; Lock(a, .28f + .25f * R(), end, wb, kind == 0 ? .008f + .009f * R() : .008f, (R() - .5f) * (kind == 0 ? .42f : .12f), kind == 1 ? .105f + .04f * R() : kind == 3 ? .012f : 0, kind == 0 ? 1.7f : 3.4f); }
        int top = lod == 2 ? 5 : 13; for (int i = 0; i < top; i++) Lock(i * 2.4f, .03f, .92f + .35f * R(), lod == 2 ? .036f : .021f, .010f + .008f * R(), .30f);
        if (kind == 4) for (int i = 0; i < (lod == 2 ? 3 : 9); i++)
            {
                float f = i / 8f * 2 - 1, r0 = R(), sh = .88f + .2f * R(), len = .20f + .06f * R(); int n = lod == 0 ? 12 : 6; Vector3 C(float u) => new(f * .022f * (1 - u * .3f) + .010f * MathF.Sin(u * 3 + i), .165f + .030f * MathF.Sin(u * 2.2f) - len * u * u, .112f + .055f * MathF.Sin(u * 2.3f) + (i % 3) * .006f);
                o.Sheet(n, 5, (a, j) => { float u = a / (n - 1f), e = j / 2f - 1, w = .017f * MathF.Pow(1 - MathF.Pow(u, 2.2f), .7f) * M.Smooth(-.25f, .35f, u) + .0002f; return Chin + (C(u) + new Vector3(e * w, 0, (1 - e * e) * w * .6f)) * HeadS; }, (a, j) => W(B.Head, B.Hair, M.Smooth(0, .8f, a / (n - 1f)), Dye.Hair), (a, j) => (new(j * .012f + r0, a / (n - 1f)), Grey(sh, 1)), Mat.Hair, Chin + hub, (a, j, N) => new Vector3((j / 2f - 1) * .7f + f * .4f, .25f, 1), false);
            }
        return o;
    }
}

[StructLayout(LayoutKind.Sequential)] public unsafe struct FigureData { public fixed float Bone[18 * 16]; public Vector4 Skin, Top, Legs, Hair, Shirt, Shoes, Face, Gaze; }

/// What a figure remembers between frames, so that nothing about it snaps.
public sealed class Actor { public float Walk, Run, Air, Lean, Turn, LookYaw, LookPitch, Yaw, Speed, Smile, Rise, GazeX, GazeY, Open; public bool Ready; public long Seen; }

/// All the people on screen, posed on the processor and drawn in a handful of calls.
public sealed unsafe class Crowd
{
    readonly SkinnedMesh[,] body = new SkinnedMesh[Figures.Outfits, Figures.Lods], hair = new SkinnedMesh[Figures.Hairs, Figures.Lods]; readonly SkinnedMesh[] head = new SkinnedMesh[Figures.Lods]; readonly int buffer = GL.GenBuffer(); readonly List<FigureData> data = new(); readonly Dictionary<object, Actor> actors = new(); long frame;
    public int Count => data.Count; public float Detail = 1;
    public Crowd() { for (int l = 0; l < Figures.Lods; l++) { for (int i = 0; i < Figures.Outfits; i++) body[i, l] = new(Figures.Body(i, l)); for (int i = 0; i < Figures.Hairs; i++) hair[i, l] = new(Figures.Hair(i, l)); head[l] = new(Figures.Head(l)); } }
    IEnumerable<SkinnedMesh> All => body.Cast<SkinnedMesh>().Concat(hair.Cast<SkinnedMesh>()).Concat(head);
    public void Begin() { frame++; data.Clear(); foreach (var m in All) { m.View.Clear(); m.Cast.Clear(); } if (frame % 600 == 0) foreach (var k in actors.Where(a => a.Value.Seen < frame - 300).Select(a => a.Key).ToList()) actors.Remove(k); }
    public Actor For(object who) { if (!actors.TryGetValue(who, out var a)) actors[who] = a = new(); a.Seen = frame; return a; }
    public void Add(in Stance s, in Matrix4x4 root, in FigureData look, int outfit, int hairKind, float distance, bool visible, Func<float, float, float>? floor)
    {
        int lod = distance < 11 * Detail ? 0 : distance < 34 * Detail ? 1 : 2; bool casts = distance < 70; if (!visible && !casts) return; int id = data.Count; Span<Matrix4x4> b = stackalloc Matrix4x4[Motion.Bones]; Motion.Pose(s, b, lod < 2 ? floor : null); var d = look; for (int i = 0; i < Motion.Bones; i++) ((Matrix4x4*)d.Bone)[i] = b[i] * root; data.Add(d);
        if (visible) { body[outfit, lod].View.Add(id); head[lod].View.Add(id); hair[hairKind, lod].View.Add(id); } if (casts) { int l = Math.Min(lod + 1, 2); body[outfit, l].Cast.Add(id); head[l].Cast.Add(id); hair[hairKind, l].Cast.Add(id); }
    }
    public void Upload() { if (data.Count > 0) { GL.BindBuffer(BufferTarget.ShaderStorageBuffer, buffer); fixed (FigureData* p = CollectionsMarshal.AsSpan(data)) GL.BufferData(BufferTarget.ShaderStorageBuffer, data.Count * sizeof(FigureData), (nint)p, BufferUsageHint.StreamDraw); } foreach (var m in All) m.Upload(); }
    public void Draw(bool shadow) { if (data.Count == 0) return; GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 3, buffer); foreach (var m in All) m.Draw(shadow); }
}

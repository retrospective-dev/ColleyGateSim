using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// People close up: real clothes, hands with fingers, laced shoes, layered hair. ComicPeople.cs holds the plainer ones used further off.
public static partial class Detailed
{
    static readonly uint Thread = M.Hex(0x1c1a20), Steel = M.Hex(0xc9ced6), Bone = M.Hex(0xf6efe0), Blush = M.Rgba(1, .80f, .76f), Lip = M.Rgba(.86f, .55f, .52f);
    public const int Outfits = 6, Uniform = 5, Tee = 2;
    static (float, float, float) ChestAt(float y) => (Soft(ChX, y, .03f), Soft(ChZ, y, .03f), M.Lerp(.004f, .008f, M.Clamp(y / .6f, 0, 1)) - .010f * M.Smooth(.2f, .4f, y) * M.Smooth(.6f, .48f, y));
    static readonly float[] ChX = [-.10f, .212f, -.03f, .210f, .06f, .180f, .18f, .170f, .32f, .206f, .43f, .240f, .50f, .246f, .545f, .215f, .585f, .130f, .63f, .080f], ChZ = [-.10f, .176f, -.03f, .172f, .06f, .140f, .18f, .124f, .32f, .140f, .43f, .143f, .50f, .124f, .545f, .104f, .585f, .088f, .63f, .076f];
    /// Creases: slack above the hem, drag lines from the armpits, a soft break under the chest.
    static float Crease(float a, float y) => .0050f * M.Smooth(.20f, .02f, y) * M.Smooth(-.09f, -.02f, y) * MathF.Sin(y * 88 + 1.7f * MathF.Sin(a * 2 + .6f)) + .0045f * M.Smooth(.24f, .36f, y) * M.Smooth(.50f, .42f, y) * MathF.Pow(MathF.Abs(MathF.Cos(a)), 2) * MathF.Sin(y * 60 + MathF.Sin(a) * 9) + .006f * M.Smooth(.30f, .40f, y) * M.Smooth(.50f, .42f, y) * MathF.Max(0, -MathF.Sin(a)) * MathF.Abs(MathF.Cos(a));

    /// 0 hooded top, 1 shirt, 2 T-shirt, 3 jacket over a T-shirt, 4 jumper, 5 police vest.
    public static MeshBuilder Top(int kind)
    {
        var m = new MeshBuilder(); var c = new Cloth(m, ChestAt, kind == Uniform ? (a, y) => Crease(a, y) * .4f : Crease, .93f); uint w = White, dk = Shade(.80f), dd = Shade(.62f); bool rib = kind is 0 or 3 or 4;
        c.Body(-.10f, .63f, 44, 40, (a, y) => rib && y < -.035f ? ((int)(a / M.Tau * 40) % 2 == 0 ? dk : w, Mat.Plain) : kind == 4 && y is > .24f and < .40f ? ((int)((y - .24f) / .032f) % 2 == 0 ? (Bone, Mat.Solid) : (dd, Mat.Plain)) : kind == Tee && y is > .27f and < .33f ? (Bone, Mat.Solid) : (w, Mat.Plain)); m.Cylinder(X(0, -.099f, .004f), X(0, -.098f, .004f), .15f, .15f, 20, dd, Mat.Plain);
        foreach (int s in new[] { -1, 1 }) { c.Line([(s > 0 ? 0 : M.Pi, -.03f), (s > 0 ? 0 : M.Pi, .36f)], .0028f, dk, o: .001f); c.Line([(Front + s * .95f, .47f), (Front + s * 1.12f, .40f), (Front + s * 1.30f, .33f)], .0028f, dk, o: .001f); c.Line([(Back - s * .95f, .47f), (Back - s * 1.15f, .36f)], .0028f, dk, o: .001f); }
        if (rib) c.Line([.. Enumerable.Range(0, 13).Select(i => (i * M.Tau / 12, -.034f))], .0045f, dk, steps: 40);
        void Collar(float open, float h, uint col, Mat mat = Mat.Plain) { foreach (int s in new[] { -1, 1 }) { var g = new Vector3[2, 9]; for (int i = 0; i < 9; i++) { float a = Front + s * M.Lerp(open, M.Pi, i / 8f); g[0, i] = X(MathF.Cos(a) * .098f, .628f, MathF.Sin(a) * .094f + .012f); float d = i == 0 ? 1.25f : 1; g[1, i] = X(MathF.Cos(a) * (.135f + .012f * d), .628f - h * d * (i < 2 ? 1.25f : 1), MathF.Sin(a) * (.112f + .012f * d) + .012f); } Grid(m, g, (_, _) => (col, mat)); } }
        void Button(float y, uint col, float off = 0) { var p = c.At(Front + off, y, .004f); m.Cylinder(p, p + X(0, 0, -.004f), .0075f, .0065f, 10, col, Mat.Solid); }
        switch (kind)
        {
            case 0: // hood down the back, drawstrings, zip, and a pouch
                Tube(m, [X(-.075f, .575f, -.105f), X(-.140f, .600f, -.02f), X(-.115f, .625f, .085f), X(0, .635f, .125f), X(.115f, .625f, .085f), X(.140f, .600f, -.02f), X(.075f, .575f, -.105f)], [.018f, .030f, .040f, .046f, .040f, .030f, .018f], 22, 9, w); m.Blob(X(0, .555f, .135f), X(.115f, .085f, .042f), 3, w, Mat.Plain); Tube(m, [X(-.085f, .605f, .150f), X(0, .570f, .182f), X(.085f, .605f, .150f)], [.004f], 8, 5, dk);
                c.Line([(Front, -.09f), (Front, .56f)], .0050f, Thread, Mat.Solid, .001f, 14); for (int i = 0; i < 17; i++) { var p = c.At(Front, -.075f + i * .0375f, .0055f); m.Box(p, Vector2.UnitX, .0065f, .0045f, .002f, Steel, Mat.Solid, true); } { var p = c.At(Front, .515f, .010f); m.Box(p - X(0, .012f, 0), Vector2.UnitX, .006f, .014f, .003f, Steel, Mat.Solid, true); }
                foreach (int s in new[] { -1, 1 }) { c.Patch(Front + s * .06f, Front + s * .86f, .0f, .135f, .007f, w); c.Line([(Front + s * .86f, .01f), (Front + s * .60f, .135f)], .0040f, dd, o: .008f); Tube(m, [X(s * .050f, .572f, -.110f), c.At(Front + s * .24f, .50f, .010f), c.At(Front + s * .27f, .40f, .008f), c.At(Front + s * .25f, .33f, .010f)], [.0048f], 10, 6, Bone, Mat.Solid); var e = c.At(Front + s * .25f, .325f, .010f); m.Cylinder(e, e - X(0, .020f, 0), .0062f, .0052f, 7, Steel, Mat.Solid); }
                break;
            case 1: // collar, placket, buttons, chest pocket
                Collar(.16f, .040f, w); c.Patch(Front - .085f, Front + .085f, -.095f, .575f, .003f, Shade(.94f), ny: 16, na: 2); for (int i = 0; i < 7; i++) Button(-.05f + i * .092f, Bone); c.Patch(Front + .36f, Front + .84f, .30f, .41f, .004f, Shade(.95f)); c.Line([(Front + .36f, .395f), (Front + .84f, .395f)], .0025f, dk, o: .005f); c.Line([(Back - 1.1f, .47f), (Back, .455f), (Back + 1.1f, .47f)], .0028f, dk, o: .001f); break;
            case Tee: Ring(m, X(0, .612f, .006f), Vector3.UnitX, X(0, -.22f, 1), .102f, .0095f, dk, Mat.Plain, 26); c.Line([.. Enumerable.Range(0, 13).Select(i => (i * M.Tau / 12, -.078f))], .0024f, dk, steps: 40, o: .001f); break;
            case 3: // open jacket: lapels, inner shirt, pockets with flaps, yoke
                { float V(float y) => .13f + .34f * M.Smooth(.30f, .60f, y); int n = 18; for (int i = 0; i < n; i++) { float y0 = -.095f + i * .0385f, y1 = y0 + .0385f; for (int q = 0; q < 8; q++) { float f0 = q / 4f - 1, f1 = f0 + .25f; m.Quad(c.At(Front + f0 * V(y0), y0, .0035f), c.At(Front + f1 * V(y0), y0, .0035f), c.At(Front + f1 * V(y1), y1, .0035f), c.At(Front + f0 * V(y1), y1, .0035f), Bone, Mat.Solid); } }
                    foreach (int s in new[] { -1, 1 }) { c.Line([.. Enumerable.Range(0, 9).Select(i => { float y = -.095f + i * .082f; return (Front + s * V(y), y); })], .0085f, w, steps: 16, o: .003f); c.Patch(Front + s * .30f, Front + s * .74f, .30f, .56f, .009f, dk, ny: 6); c.Patch(Front + s * .50f, Front + s * .98f, .25f, .37f, .006f, w); c.Patch(Front + s * .48f, Front + s * 1.0f, .355f, .395f, .011f, dk, ny: 2); Button(.372f, Steel, s * .74f); c.Line([(Front + s * .45f, .02f), (Front + s * .80f, .13f)], .0055f, dd, o: .002f); for (int i = 0; i < 5; i++) Button(-.055f + i * .080f, Steel, s * (V(-.055f + i * .08f) + .07f)); }
                    Collar(.52f, .062f, dk); c.Line([(Back - 1.2f, .44f), (Back, .40f), (Back + 1.2f, .44f)], .0035f, dk, o: .001f); foreach (float q in new[] { -.5f, .5f }) c.Line([(Back + q, .41f), (Back + q * .8f, -.03f)], .0030f, dk, o: .001f); } break;
            case 4: Tube(m, [.. Enumerable.Range(0, 9).Select(i => { float a = i * M.Tau / 8; return X(MathF.Cos(a) * .096f, .617f, MathF.Sin(a) * .090f + .010f); })], [.017f], 26, 8, dk); for (int i = 0; i < 26; i++) { float a = i * M.Tau / 26; var p = X(MathF.Cos(a) * .112f, .617f, MathF.Sin(a) * .106f + .010f); m.Box(p, new(-MathF.Sin(a), MathF.Cos(a)), .0035f, .013f, .003f, dd, Mat.Plain); } break;
            default: // stab vest with pouches, radio and reflective bands
                Collar(.16f, .034f, w); uint vest = M.Hex(0x1b1f2a), pouch = M.Hex(0x262b38), hi = M.Hex(0xe3f02c); var v2 = new Cloth(m, y => { var (a, b, z) = ChestAt(y); return (MathF.Min(a, .205f) + .016f, b + .020f, z); }, null, .80f); v2.Body(-.03f, .47f, 16, 32, (a, y) => y is > .185f and < .235f ? (((int)(a / M.Tau * 32)) % 2 == 0 ? hi : Bone, Mat.Solid) : (vest, Mat.Solid)); foreach (int s in new[] { -1, 1 }) { Tube(m, [v2.At(Front + s * .75f, .46f), X(s * .135f, .575f, -.02f), v2.At(Back - s * .75f, .46f)], [.030f], 10, 8, vest, Mat.Solid, .4f, Vector3.UnitX); v2.Patch(Front + s * .20f, Front + s * .74f, .02f, .135f, .022f, pouch, Mat.Solid); v2.Patch(Front + s * .18f, Front + s * .76f, .115f, .150f, .027f, vest, Mat.Solid, ny: 2); }
                v2.Line([(Front, -.02f), (Front, .46f)], .005f, Steel, Mat.Solid, .001f); v2.Patch(Front + .26f, Front + .74f, .30f, .37f, .008f, hi, Mat.Solid); { var p = v2.At(Front - .52f, .36f, .020f); m.Box(p, Vector2.UnitX, .024f, .048f, .016f, Thread, Mat.Solid, true); Tube(m, p + X(.012f, .045f, 0), p + X(.014f, .110f, 0), .005f, Thread); Tube(m, [p + X(-.02f, .03f, -.012f), p + X(-.05f, .09f, -.02f), X(-.10f, .57f, -.09f)], [.004f], 8, 5, Thread, Mat.Solid); m.Box(p - X(0, .012f, .017f), Vector2.UnitX, .016f, .020f, .002f, pouch, Mat.Solid, true); } break;
        }
        return m;
    }
    /// From the shoulder down to the elbow, in metres. `kind`: 0 sleeve, 1 short sleeve and bare arm (tinted as skin).
    public static MeshBuilder Sleeve(int part)
    {
        var m = new MeshBuilder(); uint dk = Shade(.80f); float[] r = part switch { 0 => [-.31f, .050f, -.27f, .064f, -.20f, .066f, -.10f, .073f, -.02f, .080f, .03f, .070f, .065f, .034f, .08f, .004f], 1 => [-.31f, .034f, -.27f, .046f, -.20f, .049f, -.12f, .056f, -.05f, .052f], _ => [-.17f, .078f, -.10f, .078f, -.02f, .080f, .03f, .070f, .065f, .034f, .08f, .004f] };
        var c = new Cloth(m, y => { float q = Soft(r, y, .015f); return (q, q * 1.02f, 0); }, part == 1 ? null : (a, y) => .0045f * M.Smooth(-.10f, -.22f, y) * MathF.Sin(y * 105 + MathF.Cos(a) * 2.2f) + .003f * M.Smooth(-.05f, .02f, y) * MathF.Sin(a * 5)); c.Body(r[0], r[^2], part == 1 ? 10 : 26, 18, null); if (part == 0) c.Line([(Back, -.27f), (Back, .02f)], .0026f, dk, o: .001f); if (part == 2) { c.Line([.. Enumerable.Range(0, 9).Select(i => (i * M.Tau / 8, -.155f))], .0026f, dk, steps: 20, o: .001f); m.Cylinder(X(0, -.169f, 0), X(0, -.168f, 0), .074f, .074f, 16, Shade(.5f), Mat.Plain); } return m;
    }
    /// Elbow to wrist: 0 sleeve with a ribbed cuff, 1 bare arm, 2 shirt cuff with a button.
    public static MeshBuilder Forearm(int kind)
    {
        var m = new MeshBuilder(); uint dk = Shade(.80f); float[] r = kind == 1 ? [-.245f, .032f, -.21f, .036f, -.13f, .049f, -.06f, .054f, 0, .049f, .035f, .030f, .045f, .004f] : [-.225f, .046f, -.190f, .047f, -.180f, .068f, -.14f, .067f, -.05f, .063f, 0, .064f, .035f, .042f, .05f, .004f];
        var c = new Cloth(m, y => { float q = kind == 1 ? Soft(r, y, .012f) : Soft(r, y, .004f); return (q, q * 1.02f, 0); }, kind == 1 ? null : (a, y) => y < -.185f ? 0 : .0048f * MathF.Sin(y * 118 + MathF.Cos(a + .8f) * 2.4f) * (M.Smooth(-.03f, .02f, y) + M.Smooth(-.08f, -.17f, y))); c.Body(r[0], r[^2], 28, 18, (a, y) => kind == 0 && y < -.188f && (int)(a / M.Tau * 18) % 2 == 0 ? (dk, Mat.Plain) : (White, Mat.Plain)); if (kind != 1) m.Cylinder(X(0, r[0] + .001f, 0), X(0, r[0] + .002f, 0), .044f, .044f, 16, Shade(.45f), Mat.Plain); if (kind == 2) { var p = c.At(0, -.207f, .002f); m.Cylinder(p, p + X(.004f, 0, 0), .0065f, .0055f, 8, Bone, Mat.Solid); }
        if (kind == 1) { Ring(m, X(0, -.212f, 0), Vector3.UnitX, Vector3.UnitZ, .038f, .0075f, Thread, Mat.Solid, 18); m.Cylinder(X(.036f, -.212f, 0), X(.052f, -.212f, 0), .020f, .018f, 14, Steel, Mat.Solid); m.Cylinder(X(.052f, -.212f, 0), X(.053f, -.212f, 0), .014f, .014f, 12, Bone, Mat.Solid); } return m;
    }
    /// 0 relaxed, 1 a fist. Thumb to the front, palm inwards; mirrored for the left.
    public static MeshBuilder Palm(int kind)
    {
        var m = new MeshBuilder(); uint nail = M.Rgba(1, .90f, .86f); Tube(m, [X(0, .012f, 0), X(0, -.02f, 0), X(.002f, -.055f, 0), X(.002f, -.100f, 0)], [.036f, .040f, .056f, .058f, .050f], 9, 14, White, Mat.Plain, .55f, Vector3.UnitZ);
        for (int i = 0; i < 4; i++)
        {
            float z = -.040f + i * .0268f, len = new[] { .88f, 1, .94f, .74f }[i], r = i == 3 ? .0125f : .0148f; if (kind == 0) { var tip = X(-.030f, -.105f - .082f * len, z * 1.08f); Tube(m, [X(.004f, -.090f, z), X(.004f, -.090f - .040f * len, z * 1.05f), X(-.010f, -.098f - .066f * len, z * 1.07f), tip], [r * 1.05f, r, r * .96f, r * .72f], 9, 8, White); m.Blob(tip + X(.0085f, .010f, 0), X(.004f, .0095f, r * .62f), 1, nail, Mat.Plain); }
            else { Tube(m, [X(.016f, -.088f, z), X(.014f, -.128f, z), X(-.026f, -.136f, z), X(-.040f, -.104f, z), X(-.028f, -.082f, z)], [r * 1.12f, r * 1.12f, r * 1.05f, r, r * .8f], 13, 8, White); }
        }
        if (kind == 0) { var tip = X(-.026f, -.112f, -.076f); Tube(m, [X(-.002f, -.022f, -.026f), X(-.008f, -.055f, -.058f), X(-.018f, -.088f, -.073f), tip], [.021f, .021f, .0165f, .0125f], 9, 9, White); m.Blob(tip + X(.006f, .008f, -.008f), X(.006f, .010f, .005f), 1, nail, Mat.Plain); } else Tube(m, [X(-.004f, -.030f, -.030f), X(-.020f, -.068f, -.062f), X(-.046f, -.098f, -.046f), X(-.054f, -.108f, -.012f)], [.021f, .020f, .0165f, .012f], 10, 9, White);
        return m;
    }
    /// Seat and belt.
    public static MeshBuilder Waist(bool kit = false)
    {
        var m = new MeshBuilder(); uint dk = Shade(.76f), belt = M.Hex(0x33241c); var c = new Cloth(m, y => (Soft([-.18f, .10f, -.15f, .150f, -.08f, .178f, 0, .170f, .06f, .166f], y, .02f), Soft([-.18f, .08f, -.15f, .110f, -.08f, .134f, 0, .126f, .06f, .122f], y, .02f), .004f), (a, y) => .004f * M.Smooth(-.04f, -.14f, y) * MathF.Sin(a * 6 + y * 50), .95f); c.Body(-.18f, .06f, 14, 32, (a, y) => (White, Mat.Plain)); m.Cylinder(X(0, -.178f, .004f), X(0, -.177f, .004f), .10f, .10f, 16, dk, Mat.Plain);
        for (int i = 0; i < 28; i++) c.Patch(i * M.Tau / 28, (i + 1) * M.Tau / 28, .004f, .040f, .005f, belt, Mat.Solid, 1, 1); for (int i = 0; i < 7; i++) { float a = Front + .45f + i * .9f; c.Patch(a - .045f, a + .045f, -.004f, .047f, .009f, White, Mat.Plain, 1, 3); }
        { var p = c.At(Front, .022f, .012f); foreach (int s in new[] { -1, 1 }) { m.Box(p + X(s * .024f, 0, 0), Vector2.UnitX, .004f, .021f, .004f, M.Hex(0xe8c04a), Mat.Solid, true); m.Box(p + X(0, s * .019f, 0), Vector2.UnitX, .027f, .004f, .004f, M.Hex(0xe8c04a), Mat.Solid, true); } m.Box(p + X(.010f, 0, -.002f), Vector2.UnitX, .016f, .003f, .003f, M.Hex(0xe8c04a), Mat.Solid, true); }
        foreach (int s in new[] { -1, 1 }) { c.Line([(Front + s * .55f, 0), (Front + s * .80f, -.055f), (Front + s * 1.45f, -.075f)], .0035f, dk, o: .001f); c.Patch(Back - s * .30f, Back - s * .95f, -.125f, -.030f, .005f, Shade(.95f)); c.Line([(Back - s * .30f, -.045f), (Back - s * .62f, -.055f), (Back - s * .95f, -.045f)], .0025f, dk, o: .006f); } c.Line([(Front, .0f), (Front + .10f, -.09f), (Front, -.16f)], .0030f, dk, o: .001f);
        if (kit) { foreach (var (a, w, h) in new[] { (Front + 1.0f, .12f, .040f), (Front - .95f, .14f, .046f), (Back + .9f, .12f, .038f) }) c.Patch(a - w, a + w, .022f - h, .022f + h * .7f, .038f, Thread, Mat.Solid); var p = c.At(Front - 1.45f, -.01f, .022f); Tube(m, p + X(0, .05f, 0), p - X(0, .14f, 0), .013f, Thread); } return m;
    }
    /// Hip to knee, and knee to hem, in metres.
    public static MeshBuilder Trouser(bool shin)
    {
        var m = new MeshBuilder(); uint dk = Shade(.78f); float[] r = shin ? [-.405f, .084f, -.38f, .087f, -.33f, .078f, -.20f, .074f, -.08f, .079f, 0, .076f, .04f, .050f, .06f, .004f] : [-.50f, .040f, -.46f, .070f, -.38f, .076f, -.20f, .090f, -.05f, .099f, .02f, .090f, .07f, .060f, .09f, .004f];
        var c = new Cloth(m, y => { float q = Soft(r, y, .012f); return (q, q * 1.07f, shin ? .010f * M.Smooth(-.02f, -.14f, y) * M.Smooth(-.34f, -.2f, y) : 0); }, shin ? (a, y) => .0062f * M.Smooth(-.24f, -.35f, y) * M.Smooth(-.405f, -.385f, y) * MathF.Sin(y * 122 + 1.6f * MathF.Cos(a)) + .0040f * M.Smooth(-.09f, -.01f, y) * MathF.Sin(y * 95 + MathF.Sin(a) * 2) : (a, y) => .0050f * M.Smooth(-.30f, -.42f, y) * MathF.Sin(y * 96 + MathF.Sin(a) * 2) + .0042f * M.Smooth(-.10f, .0f, y) * MathF.Sin(y * 70 + a * 3)); c.Body(r[0], r[^2], 30, 20, null);
        foreach (float a in new[] { 0, M.Pi }) c.Line([(a, shin ? -.395f : -.46f), (a, shin ? .0f : .04f)], .0030f, dk, o: .001f, steps: 14); if (shin) { c.Line([.. Enumerable.Range(0, 9).Select(i => (i * M.Tau / 8, -.378f))], .0030f, dk, steps: 22, o: .001f); m.Cylinder(X(0, -.402f, 0), X(0, -.401f, 0), .080f, .080f, 16, Shade(.4f), Mat.Plain); } return m;
    }
    /// Laced trainer, in metres from the ankle.
    public static MeshBuilder Trainer()
    {
        var m = new MeshBuilder(); uint rubber = M.Hex(0xf0eadb), grey = M.Hex(0x9a958a); const int nz = 22, seg = 18; float Wd(float t) => Soft([0, .046f, .12f, .060f, .35f, .056f, .62f, .073f, .82f, .070f, .94f, .048f, 1, .018f], t, .04f); float Hi(float t) => Soft([0, .058f, .10f, .078f, .28f, .076f, .45f, .046f, .65f, .018f, .85f, .002f, 1, -.022f], t, .05f); float Z(float t) => M.Lerp(.105f, -.235f, t);
        void Shell(float grow, float y0, float y1, Func<float, float> top, Func<int, int, (uint, Mat)?> col) { var g = new Vector3[nz + 1, seg + 1]; for (int i = 0; i <= nz; i++) { float t = i / (float)nz, z = Z(t) * (1 + grow), w = Wd(t) + grow * .1f, h = top(t); for (int j = 0; j <= seg; j++) { float a = j * M.Tau / seg, s = MathF.Sin(a), c = MathF.Cos(a); g[i, j] = X(w * MathF.Sign(c) * MathF.Pow(MathF.Abs(c), .55f), s < 0 ? y0 + (y1 - y0) * (1 + s) * .25f : M.Lerp(y1, h, MathF.Pow(s, .8f)), z); } } Grid(m, g, col, true); foreach (int e in new[] { 0, nz }) for (int j = 0; j < seg; j++) m.Tri(X(0, (y0 + y1) / 2, g[e, 0].Z), g[e, j], g[e, j + 1], rubber, Mat.Solid); }
        Shell(.03f, -.074f, -.046f, _ => -.040f, (i, j) => j is > 9 and < 17 ? (grey, Mat.Solid) : i % 2 == 0 && j is 0 or 8 or 9 or 17 ? (grey, Mat.Solid) : (rubber, Mat.Solid)); Shell(0, -.050f, -.040f, Hi, (i, j) => i > 17 ? (rubber, Mat.Solid) : i < 3 && j is > 1 and < 7 ? (Shade(.72f), Mat.Plain) : i is 8 or 11 && j is 0 or 1 or 7 or 8 ? (Bone, Mat.Solid) : (White, Mat.Plain));
        Tube(m, [.. Enumerable.Range(0, 9).Select(i => { float a = i * M.Tau / 8; return X(MathF.Cos(a) * .054f, .070f + .010f * MathF.Sin(a), MathF.Sin(a) * .058f + .045f); })], [.013f], 22, 7, Shade(.72f)); Tube(m, [X(0, .020f, -.115f), X(0, .062f, -.050f), X(0, .100f, -.022f)], [.030f, .034f, .032f], 8, 9, Shade(.88f), Mat.Plain, .34f, Vector3.UnitX);
        for (int i = 0; i < 5; i++) { float z = -.045f - i * .0235f, y = .072f - i * .0135f; Tube(m, [X(-.036f, y - .016f, z), X(0, y + .008f, z - .004f), X(.036f, y - .016f, z)], [.0052f], 6, 6, Bone, Mat.Solid); foreach (int s in new[] { -1, 1 }) m.Blob(X(s * .037f, y - .017f, z), X(.0055f, .0055f, .0055f), 1, Steel, Mat.Solid); } foreach (int s in new[] { -1, 1 }) { Tube(m, [X(0, .078f, -.040f), X(s * .030f, .094f, -.055f), X(s * .040f, .076f, -.066f), X(0, .076f, -.042f)], [.0042f], 9, 5, Bone, Mat.Solid); Tube(m, [X(0, .078f, -.042f), X(s * .020f, .066f, -.078f), X(s * .034f, .044f, -.086f)], [.0040f], 6, 5, Bone, Mat.Solid); }
        return m;
    }
    /// 0 rounded, 1 broad and bristly, 2 slim.
    public static MeshBuilder Head(int kind)
    {
        var m = new MeshBuilder(); float jaw = kind == 1 ? 1.10f : kind == 2 ? .93f : 1; var nk = new Cloth(m, y => (Soft([-.075f, .052f, -.03f, .041f, .05f, .043f], y, .02f), Soft([-.075f, .050f, -.03f, .042f, .05f, .044f], y, .02f), .010f)); nk.Body(-.075f, .05f, 7, 16);
        float[] rx = [-.006f, .010f, .004f, .040f, .030f, .068f * jaw, .065f, .088f * (jaw * .5f + .5f), .11f, .098f, .15f, .098f, .19f, .084f, .22f, .056f, .236f, .006f], rz = [-.006f, .010f, .004f, .042f, .030f, .072f, .065f, .091f, .11f, .100f, .15f, .101f, .19f, .089f, .22f, .061f, .236f, .006f];
        var c = new Cloth(m, y => (Soft(rx, y, .012f), Soft(rz, y, .012f), Soft([-.006f, -.030f, .004f, -.027f, .03f, -.013f, .07f, 0, .236f, .005f], y, .01f)), (a, y) => { float f = MathF.Max(0, -MathF.Sin(a)), x = MathF.Cos(a); float eye_ = MathF.Exp(-(MathF.Pow((MathF.Abs(x) - .40f) / .16f, 2) + MathF.Pow((y - .110f) / .022f, 2))) * f, brow = MathF.Exp(-MathF.Pow((y - .148f) / .012f, 2)) * f * f, cheek = MathF.Exp(-(MathF.Pow((MathF.Abs(x) - .55f) / .20f, 2) + MathF.Pow((y - .068f) / .020f, 2))) * f, chin = MathF.Exp(-(MathF.Pow(x / .32f, 2) + MathF.Pow((y - .012f) / .014f, 2))) * f; return -.0050f * eye_ + .0035f * brow + .0050f * cheek + .0060f * chin * jaw; });
        c.Body(-.006f, .236f, 34, 36, (a, y) => { float f = -MathF.Sin(a), x = MathF.Abs(MathF.Cos(a)); if (kind == 1 && y < .062f && f > -.15f && !(y > .046f && x < .15f)) return (Shade(.84f), Mat.Plain); return (White, Mat.Plain); });
        Tube(m, [X(0, .134f, -.094f), X(0, .112f, -.106f), X(0, .086f, -.121f), X(0, .073f, -.109f)], [.0060f, .0085f, .0150f, .0080f], 10, 10, White); foreach (int s in new[] { -1, 1 })
        {
            m.Blob(X(s * .0115f, .078f, -.107f), X(.0085f, .0070f, .0095f), 2, White, Mat.Plain); m.Blob(X(s * .0065f, .0725f, -.1115f), X(.0035f, .0018f, .0040f), 1, M.Rgba(.45f, .25f, .24f), Mat.Plain);
            m.Blob(X(s * .099f, .094f, .010f), X(.0085f, .027f, .019f), 2, Blush, Mat.Plain); Tube(m, [X(s * .098f, .074f, -.004f), X(s * .106f, .096f, -.010f), X(s * .110f, .120f, .004f), X(s * .110f, .116f, .026f), X(s * .106f, .092f, .026f), X(s * .100f, .070f, .012f)], [.0055f, .0062f, .0065f, .0065f, .0060f, .0075f], 14, 7, White); m.Blob(X(s * .106f, .095f, .010f), X(.0030f, .0120f, .0080f), 1, M.Rgba(.70f, .46f, .44f), Mat.Plain);
        }
        if (kind == 2) foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 5; i++) { var p = c.At(Front + s * (.36f + (i % 3) * .10f), .080f + (i / 3) * .009f - (i % 2) * .004f, .0008f); m.Blob(p, X(.0022f, .0018f, .0012f), 1, M.Rgba(.76f, .52f, .44f), Mat.Plain); } return m;
    }
    /// Eyes, brows and mouth; tinted with the eye colour. Same six moods as Face().
    public static MeshBuilder Look(int f)
    {
        var m = new MeshBuilder(); uint black = M.Hex(0x1a1014), white = M.Hex(0xfffdf4), brow = M.Hex(0x2c1c16), mouth = M.Hex(0x6a1824), tongue = M.Hex(0xd86a68), teeth = M.Hex(0xfffaf0), lip = M.Hex(0xb0635a);
        foreach (int s in new[] { -1, 1 })
        {
            float ex = s * .040f, open = f switch { 3 => .037f, 5 => .021f, 2 => .028f, _ => .030f }; void Lash(float y, float bend, float r, uint c, float z = -.0960f, float w = .029f) => Tube(m, [X(ex - s * w, y - bend * .4f, z + .006f), X(ex - s * w * .4f, y + bend * .7f, z), X(ex + s * w * .4f, y + bend, z + .001f), X(ex + s * w * 1.08f, y - bend * .2f, z + .012f)], [r * .35f, r, r * 1.15f, r * .35f], 9, 6, c, Mat.Solid);
            if (f == 1) Lash(.104f, -.008f, .0048f, black); else if (f == 4) { Tube(m, X(ex - .020f, .092f, -.0955f), X(ex + .020f, .128f, -.0955f), .0055f, black); Tube(m, X(ex - .020f, .128f, -.0960f), X(ex + .020f, .092f, -.0960f), .0055f, black); }
            else
            {
                float ir = f == 3 ? .0125f : .0175f, ix = ex - s * .004f, iy = .109f; m.Blob(X(ex, .110f, -.0815f), X(.0265f, open, .0140f), 3, white, Mat.Solid); float hh = MathF.Min(ir * 1.25f, open * .90f); m.Blob(X(ix, iy, -.0915f), X(ir, hh, .0060f), 3, black, Mat.Solid); m.Blob(X(ix, iy, -.0922f), X(ir * .84f, hh * .86f, .0062f), 3, White, Mat.Plain); m.Blob(X(ix, iy - hh * .38f, -.0932f), X(ir * .55f, hh * .34f, .0058f), 2, M.Rgba(1.0f, 1.0f, 1.0f), Mat.Plain); m.Blob(X(ix, iy + .001f, -.0948f), X(ir * .46f, hh * .52f, .0048f), 2, black, Mat.Solid); m.Blob(X(ix - .0060f, iy + hh * .42f, -.0982f), X(.0046f, .0056f, .0022f), 1, white, Mat.Solid); m.Blob(X(ix + .0058f, iy - hh * .40f, -.0982f), X(.0022f, .0026f, .0016f), 1, white, Mat.Solid);
                Lash(.110f + open * .80f, open * .24f, .0046f, black); Lash(.110f - open * .92f, -open * .12f, .0016f, M.Hex(0x7a4a40), -.0925f, .020f);
            }
            float bi = f switch { 3 => .178f, 5 => .138f, 2 => .168f, 1 => .156f, _ => .160f }, bo = f switch { 3 => .160f, 5 => .164f, 2 => .160f, _ => .156f }, bm = (bi + bo) / 2 + (f == 5 ? .002f : .008f); Tube(m, [X(s * .011f, bi, -.0985f), X(s * .034f, bm, -.0990f), X(s * .056f, bm - .002f, -.0915f), X(s * .074f, bo - .002f, -.0765f)], [.0055f, .0075f, .0060f, .0015f], 9, 7, brow, Mat.Solid, .5f, Vector3.UnitY);
        }
        void Lips((float x, float y)[] k, float r, uint c) => Tube(m, [.. k.Select(q => X(q.x, q.y, -.0905f + 14 * q.x * q.x))], [r * .5f, r, r, r, r * .5f], 10, 6, c, Mat.Solid);
        switch (f)
        {
            case 2: m.Blob(X(0, .040f, -.0825f), X(.033f, .0165f, .0100f), 3, mouth, Mat.Solid); m.Blob(X(0, .0315f, -.0855f), X(.019f, .0065f, .0085f), 2, tongue, Mat.Solid); m.Blob(X(0, .0488f, -.0850f), X(.026f, .0058f, .0088f), 2, teeth, Mat.Solid); Lips([(-.036f, .048f), (-.018f, .0555f), (0, .0560f), (.018f, .0555f), (.036f, .048f)], .0026f, lip); break;
            case 3: m.Blob(X(0, .036f, -.0825f), X(.0165f, .0215f, .0105f), 3, mouth, Mat.Solid); m.Blob(X(0, .024f, -.0855f), X(.010f, .0075f, .0085f), 2, tongue, Mat.Solid); break;
            case 4: m.Blob(X(0, .040f, -.0830f), X(.014f, .010f, .010f), 2, mouth, Mat.Solid); m.Blob(X(.008f, .030f, -.0880f), X(.007f, .012f, .006f), 2, tongue, Mat.Solid); break;
            case 5: m.Box(X(0, .040f, -.0885f), Vector2.UnitX, .026f, .0090f, .004f, black, Mat.Solid, true); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) foreach (int q in new[] { -1, 1 }) m.Box(X(s * (.0042f + i * .0080f), .040f + q * .0038f, -.0920f), Vector2.UnitX, .0035f, .0032f, .002f, teeth, Mat.Solid, true); break;
            default: Lips([(-.024f, .0435f), (-.010f, .0425f), (0, .0415f), (.012f, .0430f), (.027f, .0475f)], .0030f, mouth); Lips([(-.012f, .0335f), (-.006f, .0325f), (0, .0320f), (.006f, .0325f), (.012f, .0335f)], .0024f, lip); break;
        }
        return m;
    }
    /// One lock of hair: rooted at `p`, curving from `d` towards `to`.
    static void Lock(MeshBuilder m, Vector3 p, Vector3 d, Vector3 to, float len, float w, uint c, int steps = 7) { var a = Vector3.Normalize(d); var b = Vector3.Normalize(to); var o = X(0, .12f, .005f); var outw = Vector3.Normalize(p - o); var side = Vector3.Cross(outw, a); if (side.LengthSquared() < .01f) side = Vector3.UnitX; Tube(m, [p - a * w * .5f, p + a * len * .35f, p + a * len * .62f + b * len * .12f, p + a * len * .72f + b * len * .38f], [w * .70f, w, w * .72f, .0012f], steps, 7, c, Mat.Plain, .48f, Vector3.Normalize(side)); }
    /// Same seven styles as Do(), built up in locks.
    public static MeshBuilder Hairdo(int kind)
    {
        var m = new MeshBuilder(); var r = new Random(kind * 17 + 3); float R(float a, float b) => a + (float)r.NextDouble() * (b - a); uint Tone(int i) => Shade(new[] { 1f, .84f, .93f, .74f }[i % 4]); static Vector3 At(float az, float el, float q = .098f) => X(MathF.Cos(az) * MathF.Cos(el) * q, .125f + MathF.Sin(el) * (q + .010f), MathF.Sin(az) * MathF.Cos(el) * q + .006f);
        void Scalp(float grow = 0) { var b = Hair(3); foreach (var v in b.V) { var q = v; q.P = X(0, .13f, .006f) + (q.P - X(0, .13f, .006f)) * (1 + grow); q.C = Shade(.80f); m.V.Add(q); } uint k = (uint)(m.V.Count - b.V.Count); foreach (uint i in b.I) m.I.Add(i + k); }
        void Sides(float down, float w) { int i = 0; foreach (int s in new[] { -1, 1 }) for (float a = -.75f; a < 1.5f; a += .26f) { float az = s > 0 ? a : M.Pi - a; Lock(m, At(az, .42f, .100f), X(MathF.Cos(az) * .35f, -1, MathF.Sin(az) * .3f + .25f), X(0, -1, .5f), down * R(.85f, 1.1f), w, Tone(i++)); } }
        switch (kind)
        {
            case 0:
                Scalp(); int n = 0; foreach (var (a, e, l, w) in new[] { (-1.57f, .5f, .105f, .044f), (-1.0f, .75f, .125f, .046f), (-2.15f, .75f, .125f, .046f), (-1.57f, 1.15f, .15f, .050f), (-.35f, .75f, .13f, .046f), (-2.8f, .75f, .13f, .046f), (.45f, .65f, .14f, .046f), (2.7f, .65f, .14f, .046f), (1.57f, .55f, .15f, .050f), (1.57f, 1.15f, .16f, .052f), (1.0f, .12f, .12f, .042f), (2.14f, .12f, .12f, .042f) })
                { var d = X(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e)); Lock(m, At(a, e, .084f), d + X(0, .15f, .10f), d + X(0, .65f, .25f), l * 1.30f, w * .98f, Tone(0), 9); for (int k = 0; k < 2; k++) { float a2 = a + R(-.34f, .34f), e2 = M.Clamp(e + R(-.30f, .22f), .1f, 1.4f); var d2 = X(MathF.Cos(a2) * MathF.Cos(e2), MathF.Sin(e2), MathF.Sin(a2) * MathF.Cos(e2)); Lock(m, At(a2, e2, .088f), d2, d2 + X(R(-.4f, .4f), .5f, .2f), l * R(.68f, .92f), w * R(.44f, .62f), Tone(1 + n++ % 3)); } }
                Sides(.060f, .017f); for (int i = 0; i < 6; i++) { float x = -.055f + i * .022f; Lock(m, X(x, .205f, -.080f), X(x * 4, -.35f, -1), X(x * 6 + .2f, -1, -.1f), .062f, .014f, Tone(i + 1)); } break;
            case 1:
                Scalp(.03f); for (int i = 0; i < 30; i++) { float a = M.Lerp(-.62f, M.Pi + .62f, i / 29f); var p = At(a, R(.35f, .60f), .103f); Lock(m, p, X(MathF.Cos(a) * .42f, -1, MathF.Sin(a) * .42f + .05f), X(MathF.Cos(a) * .5f, -1, MathF.Sin(a) * .5f), R(.27f, .33f), .025f, Tone(i), 9); } for (int i = 0; i < 9; i++) { float x = M.Lerp(-.078f, .078f, i / 8f); Lock(m, X(x * .8f, .226f, -.050f), X(x * 5 + .12f, -.15f, -1), X(x * 7 + .2f, -1, -.2f), .098f, .019f, Tone(i)); } for (int i = 0; i < 9; i++) { float a = i * .7f; Lock(m, At(a, 1.25f, .108f), X(MathF.Cos(a), -.15f, MathF.Sin(a)), X(MathF.Cos(a), -1, MathF.Sin(a)), .11f, .026f, Tone(i + 1)); } break;
            case 2:
                { var c = new Cloth(m, y => { float k = MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(M.Clamp((y - .165f) / .125f, 0, 1), 2.2f))); return (.108f * k + .002f, .111f * k + .002f, .007f + (y - .16f) * .12f); }, (a, y) => .0028f * MathF.Cos(a * 24)); c.Body(.13f, .289f, 16, 96, (a, y) => (MathF.Cos(a * 24) > -.2f ? White : Shade(.74f), Mat.Plain)); var f = new Cloth(m, y => (.117f - MathF.Pow((y - .155f) / .030f, 4) * .010f, .120f - MathF.Pow((y - .155f) / .030f, 4) * .010f, .006f), (a, y) => .0030f * MathF.Cos(a * 24)); f.Body(.126f, .184f, 6, 96, (a, y) => (MathF.Cos(a * 24) > -.2f ? Shade(.92f) : Shade(.64f), Mat.Plain)); for (int i = 0; i < 26; i++) { float a = R(0, M.Tau), e = R(-1.2f, 1.5f); var d = X(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e)); Tube(m, [X(0, .312f, .022f), X(0, .312f, .022f) + d * .040f], [.012f, .009f], 2, 5, Tone(i)); } c.Patch(Front - .22f, Front + .22f, .136f, .172f, .018f, Bone, Mat.Solid); } break;
            case 3:
                Scalp(); Sides(.050f, .015f); for (int i = 0; i < 15; i++) { float x = M.Lerp(-.070f, .070f, (i % 5) / 4f), z = -.070f + (i / 5) * .042f; Lock(m, X(x, .212f + (i / 5) * .012f, z), X(x * 3, 1, -.55f + (i / 5) * .25f), X(x * 5 + .35f, .30f, 1), .135f - (i / 5) * .016f, .031f, Tone(i), 9); } Lock(m, X(.02f, .225f, -.075f), X(.4f, .5f, -1), X(.6f, -1, -.2f), .105f, .013f, Tone(1)); break;
            case 4:
                Scalp(.015f); for (int i = 0; i < 26; i++) { float a = i * M.Tau / 26; var p = At(a, .28f, .105f); Tube(m, [p, At(a, .75f, .113f), At(a + .1f, 1.15f, .114f), X(MathF.Cos(a) * .018f, .240f, .050f + MathF.Sin(a) * .018f)], [.010f, .018f, .016f, .009f], 8, 6, Tone(i), Mat.Plain, .5f, Vector3.Normalize(X(-MathF.Sin(a), 0, MathF.Cos(a)))); } for (int k = 0; k < 4; k++) { float t = k * M.Pi / 4; Ring(m, X(0, .282f, .058f), Vector3.Normalize(X(MathF.Cos(t), 0, MathF.Sin(t))), Vector3.Normalize(X(-MathF.Sin(t) * .5f, .86f, MathF.Cos(t) * .5f)), .030f, .021f, Tone(k), Mat.Plain, 18, 8); } Ring(m, X(0, .247f, .052f), Vector3.UnitX, Vector3.UnitZ, .034f, .007f, M.Hex(0xd8405a), Mat.Solid, 18); foreach (int s in new[] { -1, 1 }) Lock(m, X(s * .086f, .165f, -.045f), X(s * .25f, -1, -.15f), X(-s * .2f, -1, .1f), .105f, .010f, Tone(s + 1)); break;
            default:
                bool cop = kind == CopHat; uint cc = cop ? M.Hex(0x15182a) : White; var cm = cop ? Mat.Solid : Mat.Plain; { var c = new Cloth(m, y => { float k = MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(M.Clamp((y - .150f) / .118f, 0, 1), 2.4f))); return (.112f * k + .002f, .115f * k + .002f, .006f); }); c.Body(.140f, cop ? .215f : .267f, 16, 36, (a, y) => (cc, cm)); Sides(.052f, .015f); if (!cop) { for (int i = 0; i < 6; i++) { float a = i * M.Pi / 3 + .52f; c.Line([(a, .150f), (a, .20f), (a, .245f), (a, .264f)], .0024f, Shade(.72f), steps: 12, o: .0005f); var h = c.At(a + .52f, .222f, .001f); m.Blob(h, X(.0045f, .0045f, .0045f), 1, Shade(.45f), Mat.Plain); } m.Blob(X(0, .270f, .006f), X(.012f, .007f, .012f), 2, Shade(.8f), Mat.Plain); c.Patch(Front - .34f, Front + .34f, .172f, .222f, .004f, Bone, Mat.Solid); c.Patch(Front - .16f, Front + .16f, .184f, .210f, .007f, M.Hex(0xe5401c), Mat.Solid); }
                    else { m.Cylinder(X(0, .212f, .006f), X(0, .250f, .006f), .114f, .150f, 30, cc, cm); m.Cylinder(X(0, .250f, .006f), X(0, .258f, .006f), .150f, .150f, 30, Shade(.2f), Mat.Solid); m.Cylinder(X(0, .258f, .006f), X(0, .276f, .006f), .148f, .110f, 30, cc, cm); for (int i = 0; i < 26; i++) for (int k = 0; k < 2; k++) { float a = i * M.Tau / 26, b = a + M.Tau / 26; m.Quad(c.At(b, .163f + k * .018f, .0025f), c.At(a, .163f + k * .018f, .0025f), c.At(a, .181f + k * .018f, .0025f), c.At(b, .181f + k * .018f, .0025f), (i + k) % 2 == 0 ? M.Hex(0xffffff) : M.Hex(0x101014), Mat.Solid); } var p = X(0, .228f, -.128f); for (int i = 0; i < 8; i++) { float a = i * M.Pi / 4; m.Tri(p, p + X(MathF.Cos(a), MathF.Sin(a), -.1f) * .021f, p + X(MathF.Cos(a + .39f), MathF.Sin(a + .39f), 0) * .010f, Steel, Mat.Solid); m.Tri(p, p + X(MathF.Cos(a), MathF.Sin(a), -.1f) * .021f, p + X(MathF.Cos(a - .39f), MathF.Sin(a - .39f), 0) * .010f, Steel, Mat.Solid); } m.Blob(p, X(.008f, .008f, .006f), 1, M.Hex(0x2a56c8), Mat.Solid); } }
                { // peak: curved down at the sides, with a stitched edge
                    const int u = 14, v = 6; foreach (int face in new[] { 0, 1 }) { var g = new Vector3[u + 1, v + 1]; for (int i = 0; i <= u; i++) for (int j = 0; j <= v; j++) { float a = Front + M.Lerp(-1.02f, 1.02f, i / (float)u), t = j / (float)v, q = MathF.Cos((a - Front) * 1.2f); g[i, j] = X(MathF.Cos(a) * (.111f + t * .018f), .157f - face * .005f - t * (cop ? .030f : .012f) - .020f * t * (1 - q), MathF.Sin(a) * .114f + .006f - t * .085f * MathF.Max(q, .05f)); } Grid(m, g, (i, j) => (face == 1 ? cop ? cc : Shade(.6f) : j == 4 && !cop ? Shade(.78f) : cc, cm)); if (face == 0) { var e = new Vector3[u + 1]; for (int i = 0; i <= u; i++) e[i] = g[i, v] - X(0, .0025f, 0); Tube(m, e, [.0036f], u, 6, cop ? Steel : Shade(.72f), cop ? Mat.Solid : Mat.Plain); } }
                } break;
        }
        return m;
    }
    /// 0 glasses, 1 beard, 2 moustache (both tinted as hair), 3 headphones round the neck, 4 rucksack.
    public const int Extras = 5;
    public static MeshBuilder Extra(int k)
    {
        var m = new MeshBuilder(); switch (k)
        {
            case 0: foreach (int s in new[] { -1, 1 }) { var c = X(s * .041f, .110f, -.106f); Ring(m, c, Vector3.UnitX, Vector3.UnitY, .031f, .0038f, Thread, Mat.Solid, 20); Tube(m, [X(s * .072f, .114f, -.104f), X(s * .100f, .116f, -.060f), X(s * .106f, .114f, .008f)], [.0032f], 6, 5, Thread, Mat.Solid); } Tube(m, [X(-.011f, .114f, -.108f), X(0, .119f, -.112f), X(.011f, .114f, -.108f)], [.0034f], 4, 5, Thread, Mat.Solid); break;
            case 1: for (int i = 0; i < 34; i++) { float a = Front + M.Lerp(-1.42f, 1.42f, (i % 17) / 16f), y = i < 17 ? .046f : .020f, f = MathF.Cos(a - Front); if (i < 17 && MathF.Abs(a - Front) < .30f) continue; var p = X(MathF.Cos(a) * (i < 17 ? .082f : .064f), y + (1 - f) * .040f, MathF.Sin(a) * (i < 17 ? .086f : .070f) - .008f); Lock(m, p, X(MathF.Cos(a) * .6f, -1, MathF.Sin(a) * .6f), X(0, -1, -.1f), .050f, .017f, Shade(i % 2 == 0 ? 1 : .82f), 5); } goto case 2;
            case 2: foreach (int s in new[] { -1, 1 }) Tube(m, [X(s * .002f, .061f, -.104f), X(s * .018f, .058f, -.103f), X(s * .034f, .046f, -.092f), X(s * .043f, .036f, -.082f)], [.0085f, .0105f, .0070f, .0012f], 8, 7, White, Mat.Plain, .7f, Vector3.UnitY); break;
            case 3: Tube(m, [X(-.100f, .600f, -.060f), X(-.125f, .625f, .03f), X(0, .645f, .120f), X(.125f, .625f, .03f), X(.100f, .600f, -.060f)], [.0095f], 18, 8, Thread, Mat.Solid); foreach (int s in new[] { -1, 1 }) { var c = X(s * .098f, .588f, -.092f); m.Cylinder(c - X(s * .016f, 0, 0), c + X(s * .014f, 0, 0), .040f, .037f, 16, Thread, Mat.Solid); Ring(m, c - X(s * .016f, 0, 0), Vector3.UnitY, Vector3.UnitZ, .030f, .011f, M.Hex(0x3a3d48), Mat.Solid, 16); m.Cylinder(c + X(s * .014f, 0, 0), c + X(s * .017f, 0, 0), .024f, .022f, 14, M.Hex(0xe5401c), Mat.Solid); } break;
            default:
                uint bag = M.Hex(0xd8582a), bd = M.Hex(0x8c3416); { var c = new Cloth(m, y => (Soft([.0f, .110f, .06f, .138f, .30f, .132f, .44f, .100f, .50f, .040f], y, .03f), Soft([.0f, .055f, .06f, .082f, .30f, .078f, .44f, .056f, .50f, .020f], y, .03f), .205f), null, .7f); c.Body(.0f, .50f, 18, 26, (a, y) => (bag, Mat.Solid)); m.Cylinder(X(0, .001f, .205f), X(0, .002f, .205f), .08f, .08f, 14, bd, Mat.Solid); c.Patch(Back - .75f, Back + .75f, .05f, .22f, .030f, bag, Mat.Solid); c.Line([(Back - .75f, .205f), (Back + .75f, .205f)], .0045f, Thread, Mat.Solid, .032f); c.Line([(Front + 1.0f, .30f), (0, .37f), (Back, .40f), (M.Pi, .37f), (Front - 1.0f + M.Tau, .30f)], .0045f, Thread, Mat.Solid, .003f, 24); Tube(m, [X(-.03f, .49f, .19f), X(0, .535f, .185f), X(.03f, .49f, .19f)], [.007f], 6, 6, bd, Mat.Solid); }
                foreach (int s in new[] { -1, 1 }) Tube(m, [X(s * .105f, .47f, .140f), X(s * .130f, .585f, .02f), X(s * .135f, .50f, -.120f), X(s * .155f, .34f, -.150f), X(s * .175f, .18f, -.095f), X(s * .185f, .08f, .09f), X(s * .110f, .06f, .16f)], [.024f, .026f, .026f, .024f, .012f, .010f, .010f], 24, 8, bd, Mat.Solid, .35f, Vector3.UnitX); break;
        }
        return m;
    }
}

public sealed partial class App
{
    /// Everything a person within `FineAt` metres is drawn with.
    const float FineAt = 24; InstancedMesh[] tops = [], sleeves = [], fores = [], palms = [], heads = [], looks = [], hairdos = [], extras = []; InstancedMesh waist = null!, waistKit = null!, thigh = null!, shin = null!, trainer = null!;
    void FineMeshes()
    {
        InstancedMesh[] Set(int n, Func<int, MeshBuilder> f) => Enumerable.Range(0, n).Select(k => new InstancedMesh(f(k))).ToArray(); tops = Set(Detailed.Outfits, Detailed.Top); sleeves = Set(3, Detailed.Sleeve); fores = Set(3, Detailed.Forearm); palms = Set(2, Detailed.Palm); heads = Set(3, Detailed.Head); looks = Set(6, Detailed.Look); hairdos = Set(7, Detailed.Hairdo); extras = Set(Detailed.Extras, Detailed.Extra);
        waist = new(Detailed.Waist()); waistKit = new(Detailed.Waist(true)); thigh = new(Detailed.Trouser(false)); shin = new(Detailed.Trouser(true)); trainer = new(Detailed.Trainer());
    }
    IEnumerable<InstancedMesh> FineMovers() => [.. tops, .. sleeves, .. fores, .. palms, .. heads, .. looks, .. hairdos, .. extras, waist, waistKit, thigh, shin, trainer];
    static readonly Vector3[] Eyes = [new(.36f, .20f, .10f), new(.16f, .42f, .72f), new(.22f, .50f, .28f), new(.50f, .34f, .14f), new(.30f, .38f, .44f)];
}

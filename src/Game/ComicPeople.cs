using System.Numerics;
using Phyrexian;
using OpenTK.Graphics.OpenGL4;
namespace ColleyGate.Game;

/// Chunky people: broad shoulders, flared cuffs, big fists and boots, spiky hair, and a handful of faces.
public static partial class Detailed
{
    /// Forearm or shin: hangs 1 unit down from the origin and flares into the cuff.
    public static MeshBuilder Cuff() { var m = new MeshBuilder(); Rings(m, [(.08f, .02f, .02f, 0), (.06f, .32f, .32f, 0), (-.05f, .44f, .44f, 0), (-.4f, .47f, .48f, 0), (-.78f, .56f, .58f, 0), (-.98f, .64f, .66f, 0), (-1.02f, .60f, .62f, 0), (-1.0f, .02f, .02f, 0)], 12, White); return m; }
    public static MeshBuilder Chest()
    {
        var m = new MeshBuilder(); uint line = M.Hex(0x1c1a20); Rings(m, [(-.08f, .02f, .02f, 0), (-.075f, .165f, .125f, .004f), (-.02f, .178f, .134f, .004f), (.06f, .160f, .118f, .004f), (.18f, .168f, .122f, 0), (.32f, .205f, .138f, -.004f), (.43f, .240f, .140f, -.004f), (.51f, .245f, .122f, 0), (.56f, .195f, .100f, .006f), (.60f, .115f, .085f, .010f), (.63f, .02f, .02f, 0)], 20, White);
        m.Cylinder(X(0, .555f, .012f), X(0, .635f, .020f), .125f, .108f, 14, White, Mat.Plain, false); for (int i = 0; i < 7; i++) { float y0 = -.05f + i * .085f, y1 = y0 + .085f; float Z(float y) => -(y < .06f ? .130f : y < .3f ? M.Lerp(.116f, .142f, (y - .06f) / .24f) : M.Lerp(.144f, .108f, M.Clamp((y - .40f) / .14f, 0, 1))) - .004f; m.Quad(X(-.007f, y0, Z(y0)), X(.007f, y0, Z(y0)), X(.007f, y1, Z(y1)), X(-.007f, y1, Z(y1)), line, Mat.Solid); }
        return m;
    }
    public static MeshBuilder Hips() { var m = new MeshBuilder(); Rings(m, [(-.16f, .02f, .02f, 0), (-.15f, .13f, .10f, .004f), (-.06f, .172f, .126f, .004f), (.03f, .168f, .124f, .004f), (.06f, .02f, .02f, 0)], 18, White); m.Cylinder(X(0, .005f, .004f), X(0, .040f, .004f), .170f, .170f, 18, M.Hex(0x2a2022), Mat.Solid, false); m.Box(X(0, .022f, -.168f), Vector2.UnitX, .028f, .020f, .008f, M.Hex(0xe8c04a), Mat.Solid, true); return m; }
    /// A long coat or hi-vis skirt, worn below the chest.
    public static MeshBuilder Skirt() { var m = new MeshBuilder(); Rings(m, [(.12f, .162f, .122f, 0), (0, .190f, .142f, .004f), (-.18f, .218f, .166f, .004f), (-.34f, .240f, .184f, .006f)], 18, White); return m; }
    public static MeshBuilder Skull()
    {
        var m = new MeshBuilder(); Rings(m, [(-.06f, .042f, .042f, .008f), (.04f, .040f, .040f, .004f)], 10, White);
        Rings(m, [(-.004f, .006f, .006f, -.030f), (.004f, .040f, .044f, -.026f), (.028f, .068f, .074f, -.012f), (.065f, .089f, .092f, 0), (.11f, .099f, .099f, 0), (.15f, .097f, .099f, .003f), (.19f, .083f, .088f, .005f), (.22f, .055f, .06f, .006f), (.236f, .004f, .004f, .006f)], 22, White);
        m.Blob(X(0, .080f, -.102f), X(.016f, .013f, .021f), 2, White, Mat.Plain); foreach (int s in new[] { -1, 1 }) m.Blob(X(s * .100f, .092f, .010f), X(.015f, .030f, .021f), 2, White, Mat.Plain); return m;
    }
    /// 0 calm, 1 blinking, 2 grinning, 3 frightened, 4 out cold, 5 cross.
    public static MeshBuilder Face(int f)
    {
        var m = new MeshBuilder(); uint black = M.Hex(0x1a1014), eye = M.Hex(0xfffdf4), mouth = M.Hex(0x7a1f2a), teeth = M.Hex(0xfffaf0);
        foreach (int s in new[] { -1, 1 })
        {
            float ex = s * .040f, open = f switch { 3 => .041f, 5 => .025f, _ => .034f }; void Bar(Vector3 a, Vector3 b, float t) { var up = X(0, t, 0); m.Quad(a - up, b - up, b + up, a + up, black, Mat.Solid); }
            if (f is 1 or 4) { if (f == 1) Bar(X(ex - .024f, .108f, -.0915f), X(ex + .024f, .108f, -.0915f), .0045f); else { Bar(X(ex - .020f, .092f, -.0955f), X(ex + .020f, .128f, -.0955f), .006f); Bar(X(ex - .020f, .128f, -.0960f), X(ex + .020f, .092f, -.0960f), .006f); } }
            else { float p = f == 3 ? .009f : .0145f; m.Blob(X(ex, .110f, -.0815f), X(.0265f, open, .014f), 2, eye, Mat.Solid); m.Blob(X(ex - s * .004f, .109f, -.0925f), X(p, MathF.Min(p * 1.75f, open * .8f), .0062f), 2, black, Mat.Solid); m.Blob(X(ex - s * .004f - .005f, .119f, -.0985f), X(.0045f, .006f, .0025f), 1, eye, Mat.Solid); }
            float bi = f switch { 3 => .176f, 5 => .136f, 2 => .164f, _ => .158f }, bo = f switch { 3 => .160f, 5 => .164f, 2 => .160f, _ => .156f }; Bar(X(s * .013f, bi, -.0945f), X(s * .068f, bo, -.0800f), f == 5 ? .0085f : .0065f);
        }
        void Mouth(float w, float h, float y, uint c) => m.Blob(X(0, y, -.0830f), X(w, h, .010f), 2, c, Mat.Solid);
        switch (f) { case 2: Mouth(.032f, .017f, .041f, mouth); m.Box(X(0, .049f, -.0925f), Vector2.UnitX, .022f, .005f, .002f, teeth, Mat.Solid, true); break; case 3: Mouth(.017f, .022f, .036f, mouth); break; case 4: Mouth(.014f, .010f, .040f, mouth); break; case 5: m.Box(X(0, .040f, -.0885f), Vector2.UnitX, .026f, .009f, .004f, black, Mat.Solid, true); m.Box(X(0, .040f, -.0920f), Vector2.UnitX, .022f, .0055f, .002f, teeth, Mat.Solid, true); break; default: m.Box(X(.004f, .042f, -.0880f), Vector2.UnitX, .021f, .0035f, .004f, mouth, Mat.Solid, true); break; }
        return m;
    }
    public const int Styles = 6, CopHat = 6;
    /// 0 spikes, 1 long, 2 beanie, 3 quiff, 4 bun, 5 baseball cap, 6 police cap.
    public static MeshBuilder Do(int kind)
    {
        var m = new MeshBuilder(); void Spike(float x, float y, float z, float dx, float dy, float dz, float r) => m.Cylinder(X(x, y, z), X(x + dx, y + dy, z + dz), r, .002f, 7, White, Mat.Plain, false);
        if (kind is 0 or 1 or 2) { m = Hair(kind == 0 ? 3 : kind); if (kind == 1) { Spike(-.055f, .20f, -.055f, -.030f, -.055f, -.050f, .034f); Spike(.02f, .215f, -.070f, .040f, -.050f, -.040f, .036f); foreach (int s in new[] { -1, 1 }) { Spike(s * .085f, .05f, .03f, s * .035f, -.11f, .015f, .040f); Spike(s * .045f, .0f, .085f, s * .025f, -.12f, .035f, .042f); } } if (kind != 0) return m; }
        switch (kind)
        {
            case 0: foreach (var (a, e, l, r) in new[] { (-1.57f, .5f, .105f, .044f), (-1.0f, .75f, .125f, .046f), (-2.15f, .75f, .125f, .046f), (-1.57f, 1.15f, .15f, .050f), (-.35f, .75f, .13f, .046f), (-2.8f, .75f, .13f, .046f), (.45f, .65f, .14f, .046f), (2.7f, .65f, .14f, .046f), (1.57f, .55f, .15f, .050f), (1.57f, 1.15f, .16f, .052f), (1.0f, .12f, .12f, .042f), (2.14f, .12f, .12f, .042f) }) { var d = X(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e)); var p = X(0, .145f, .006f) + d * .080f; var q = p + d * l + X(0, .02f, .03f); m.Cylinder(p, q, r, .002f, 7, White, Mat.Plain, false); } break;
            case 3: m = Hair(3); m.Blob(X(-.01f, .258f, -.055f), X(.080f, .055f, .070f), 2, White, Mat.Plain, .12f, 2); m.Blob(X(.015f, .290f, -.030f), X(.062f, .045f, .065f), 2, White, Mat.Plain, .12f, 5); Spike(.03f, .285f, -.07f, .045f, .045f, -.05f, .034f); break;
            case 4: m = Hair(3); m.Blob(X(0, .275f, .055f), X(.052f, .050f, .052f), 2, White, Mat.Plain); Spike(-.04f, .205f, -.065f, -.05f, -.03f, -.040f, .036f); Spike(.035f, .21f, -.065f, .055f, -.03f, -.035f, .036f); foreach (int s in new[] { -1, 1 }) Spike(s * .092f, .10f, -.02f, s * .008f, -.075f, -.012f, .020f); break;
            default:
                uint c = kind == 6 ? M.Hex(0x15182a) : White; var mat = kind == 6 ? Mat.Solid : Mat.Plain; Rings(m, [(.150f, .112f, .114f, .004f), (.185f, .113f, .115f, .004f), (.225f, .098f, .100f, .006f), (.255f, .062f, .064f, .008f), (.266f, .003f, .003f, .008f)], 18, c, mat); foreach (int s in new[] { -1, 1 }) m.Blob(X(s * .085f, .10f, .035f), X(.022f, .045f, .045f), 1, M.Hex(0x3a261a), Mat.Solid);
                if (kind == 6) { m.Cylinder(X(0, .225f, .004f), X(0, .255f, .004f), .118f, .150f, 18, c, mat); m.Cylinder(X(0, .255f, .004f), X(0, .272f, .004f), .150f, .120f, 18, c, mat); for (int i = 0; i < 18; i++) for (int k = 0; k < 2; k++) { float a = i * M.Tau / 18, b = a + M.Tau / 18; Vector3 P(float t, float y) => X(MathF.Cos(t) * .1175f, y, MathF.Sin(t) * .1175f + .004f); m.Quad(P(b, .165f + k * .02f), P(a, .165f + k * .02f), P(a, .185f + k * .02f), P(b, .185f + k * .02f), (i + k) % 2 == 0 ? M.Hex(0xffffff) : M.Hex(0x101014), Mat.Solid); } }
                else m.Blob(X(0, .270f, .008f), X(.014f, .010f, .014f), 1, White, Mat.Plain);
                m.Blob(X(0, .158f, -.135f), X(.080f, .010f, .062f), 2, c, mat); break;
        }
        return m;
    }
    public static MeshBuilder Fist() { var m = new MeshBuilder(); m.Blob(X(0, -.048f, 0), X(.030f, .046f, .040f), 2, White, Mat.Plain); for (int i = 0; i < 4; i++) m.Blob(X(-.006f, -.078f, -.028f + i * .0185f), X(.027f, .021f, .0125f), 1, White, Mat.Plain); m.Blob(X(-.012f, -.045f, -.040f), X(.017f, .032f, .016f), 1, White, Mat.Plain); return m; }
    public static MeshBuilder Boot() { var m = new MeshBuilder(); m.Cylinder(X(0, .075f, .012f), X(0, -.01f, .008f), .062f, .058f, 12, White, Mat.Plain); m.Blob(X(0, .002f, -.070f), X(.058f, .050f, .118f), 2, White, Mat.Plain); m.Blob(X(0, -.004f, .020f), X(.056f, .046f, .060f), 2, White, Mat.Plain); m.Box(X(0, -.040f, -.052f), Vector2.UnitX, .056f, .015f, .128f, M.Hex(0xe8e2d4), Mat.Solid, true); return m; }
}

public sealed partial class App
{
    struct Pose { public bool Aim, Up, Talk, Wheel, Sit, Jump, Roof; public float Pitch, Tilt, Lift, Punch, Kick, Seed; public int Gun; public Matrix4x4? Seat; }
    InstancedMesh cuff = null!, hips = null!, flap = null!, bay = null!; InstancedMesh[] faces = [];
    void ComicMeshes()
    {
        FineMeshes(); FineCarMeshes(); cuff = new(Detailed.Cuff()); hips = new(Detailed.Hips()); faces = Enumerable.Range(0, 6).Select(k => new InstancedMesh(Detailed.Face(k))).ToArray();
        var b = new MeshBuilder(); b.Box(new(0, 0, -.5f), Vector2.UnitX, .5f, .5f, .5f, ~0u, Mat.Paint, true); flap = new(b); b = new(); b.Box(default, Vector2.UnitX, .5f, .5f, .5f, M.Hex(0x1b1b20), Mat.Solid, true); foreach (var (x, z, r) in new[] { (-.2f, -.1f, .16f), (.22f, .12f, .14f) }) b.Blob(new(x, .5f, z), new(r, .5f, r), 1, M.Hex(0x767c86), Mat.Solid); bay = new(b);
    }
    IEnumerable<InstancedMesh> ComicMovers() => faces.Concat([cuff, hips, flap, bay]).Concat(FineMovers()).Concat(FineCars());
    static Matrix4x4 RX(float a) => Matrix4x4.CreateRotationX(a); static Matrix4x4 Tr(float x, float y, float z) => Matrix4x4.CreateTranslation(x, y, z);

    void Figure(Vector2 p, float y, float yaw, float ph, float amp, float sc, Vector3 skin, Vector3 top, Vector3 legs, Vector3 hr, bool run = false, int style = 0, Pose po = default)
    {
        static Vector4 T(Vector3 v) => new(v, 0); bool down = po.Tilt != 0; if (po.Lift > 0 || down) amp = MathF.Max(amp, .8f); y += po.Lift - (down ? .42f * MathF.Abs(MathF.Sin(po.Tilt)) : 0); int hat = style >= 100 ? Detailed.CopHat : style % Detailed.Styles; bool coated = style is > 5 and < 100;
        float build = style >= 100 ? 1.12f : (style % 4) switch { 1 => 1.20f, 3 => 1.03f, _ => 1.05f }, tall = (style % 4) switch { 1 => .97f, 3 => 1.05f, _ => 1 }, sn = MathF.Sin(ph), breathe = MathF.Sin(time * 2.1f + po.Seed) * .006f;
        float bob = MathF.Abs(sn) * (run ? .075f : .035f) * MathF.Min(amp, 1.2f), sq = run ? .035f * MathF.Cos(ph * 2) * MathF.Min(amp, 1) : 0, wide = sc * 1.06f * (1 + sq);
        var root = Matrix4x4.CreateScale(wide, sc * .95f * tall * (1 - sq), wide) * (po.Seat is { } seat ? Tr(0, -.90f * sc * .95f * tall, 0) * seat : (down ? Tr(0, -.6f, 0) * RX(po.Tilt) * Tr(0, .6f, 0) : Matrix4x4.Identity) * Matrix4x4.CreateRotationY(-yaw) * Tr(p.X, y + bob, p.Y));
        float lean = po.Jump ? -.10f : run ? -.30f : po.Up ? .05f : -.05f * MathF.Min(amp, 1), twist = po.Aim || po.Sit ? 0 : sn * (run ? .30f : .13f) * MathF.Min(amp, 1.2f); if (po.Punch > 0) twist = .55f * MathF.Sin(MathF.Min(po.Punch, 1) * M.Pi);
        var up = Tr(0, -.92f, 0) * RX(lean) * Matrix4x4.CreateRotationY(twist) * Tr(0, .92f + breathe, 0) * root; 
        bool fine = Vector3.DistanceSquared(root.Translation, eye) < FineAt * FineAt, cop = style >= 100; int pick = (int)MathF.Abs(po.Seed * 37), outfit = cop ? Detailed.Uniform : po.Seed == 0 ? 0 : pick % (Detailed.Outfits - 1); float tuck = !fine ? 1 : cop || outfit == 3 ? build : build * .91f; (fine ? cop ? waistKit : waist : hips).Add(Matrix4x4.CreateScale(tuck, 1, tuck) * Tr(0, .92f, 0) * root, T(legs)); (fine ? tops[outfit] : torso).Add(Matrix4x4.CreateScale(build, 1, build * 1.02f) * Tr(0, .88f, 0) * up, T(top)); if (coated) coat.Add(Matrix4x4.CreateScale(build * 1.07f, 1, build * 1.09f) * Tr(0, .88f, 0) * root, T(top));
        var hm = Matrix4x4.CreateScale(1.85f) * RX(-lean * .8f + (po.Aim ? po.Pitch * .5f : po.Up ? .18f : 0)) * Matrix4x4.CreateRotationZ(sn * .05f * MathF.Min(amp, 1) + (po.Talk ? .07f * MathF.Sin(time * 3 + po.Seed) : 0)) * Matrix4x4.CreateRotationY(-twist * .8f) * Tr(0, 1.47f, -.015f) * up; if (fine)
        {
            int face = cop ? 0 : po.Seed == 0 ? 0 : pick / 5 % 3; heads[face].Add(hm, T(skin)); hairdos[hat].Add((po.Roof ? Matrix4x4.CreateScale(.94f, .80f, .94f) * Tr(0, .018f, 0) : Matrix4x4.Identity) * hm, T(hr)); if (po.Seed != 0 && !cop) { int x = pick / 15 % 9; if (x is 0 or 1) extras[0].Add(hm, T(hr)); bool chap = hat is 0 or 2 or 3 or 5; if (x is 2 && face == 1 && chap) extras[1].Add(hm, T(hr)); if (x is 3 && face != 2 && chap) extras[2].Add(hm, T(hr)); if (x is 4 && !coated) extras[3].Add(Matrix4x4.CreateScale(build, 1, build) * Tr(0, .88f, 0) * up, T(hr)); if (x is 5 or 6 && po.Seat == null) extras[4].Add(Matrix4x4.CreateScale(build, 1, build) * Tr(0, .88f, 0) * up, T(hr)); }
        }
        else { head.Add(hm, T(skin)); hairs[hat].Add(hm, T(hr)); }
        if (Vector3.DistanceSquared(hm.Translation, eye) < 32 * 32) { bool blink = (time + po.Seed * 1.7f) % 3.4f < .12f; (fine ? looks : faces)[down || po.Lift > .3f ? 4 : po.Up ? 3 : po.Aim || po.Punch > 0 ? 5 : blink ? 1 : po.Talk && MathF.Sin(time * 7 + po.Seed) > 0 || run ? 2 : 0].Add(hm, fine ? T(Eyes[pick % Eyes.Length]) : new(1, 1, 1, 0)); }
        var boots = style % 3 == 0 ? new Vector4(.80f, .14f, .10f, 0) : style % 3 == 1 ? new(.10f, .09f, .10f, 0) : new(.50f, .30f, .14f, 0); if (style >= 100) boots = new(.05f, .05f, .07f, 0); float sh = .245f * build;
        foreach (int k in new[] { -1, 1 })
        { // thigh and shin, upper arm and forearm
            float a = sn * k * (run ? .60f : .50f) * amp, knee = MathF.Max(0, -MathF.Cos(ph) * k) * (run ? 1.15f : .85f) * amp + (run ? .22f : .06f); if (po.Sit) { a = 1.32f; knee = 1.05f; } else if (po.Jump) { a = k > 0 ? 1.05f : -.25f; knee = k > 0 ? 1.45f : .75f; } else if (down) { a = .25f * k + .3f; knee = .5f + .3f * k; }
            var hip = RX(a) * Matrix4x4.CreateRotationZ(k * (po.Sit ? .10f : .05f)) * Tr(.098f * k, .92f, 0) * root; if (fine) thigh.Add(hip, T(legs)); else limb.Add(Matrix4x4.CreateScale(.180f, .46f, .190f) * hip, T(legs)); var kn = RX(-knee) * Tr(0, -.44f, 0) * hip; if (fine) shin.Add(kn, T(legs)); else cuff.Add(Matrix4x4.CreateScale(.165f, .40f, .175f) * kn, T(legs)); (fine ? trainer : shoe).Add((fine ? Matrix4x4.Identity : Matrix4x4.CreateScale(1.55f, 1.35f, 1.40f)) * RX(po.Jump ? -.35f : MathF.Max(0, -sn * k) * -.25f * MathF.Min(amp, 1)) * Tr(0, -.415f, .015f) * kn, boots);
            float raise = -a * (run ? 1.25f : .85f), outw = k * .13f, bend = run ? 1.55f : .28f + MathF.Max(0, -a) * .6f; bool two = po.Gun >= 2;
            if (po.Aim && (k > 0 || two)) { raise = M.Pi / 2 + po.Pitch - (two ? .28f : 0) + po.Kick * .22f - lean; outw = k > 0 ? -.10f : .42f; bend = two ? .28f : .04f; } else if (po.Punch > 0) { raise = k > 0 ? 1.55f * MathF.Sin(MathF.Min(po.Punch, 1) * M.Pi) : .5f; bend = k > 0 ? .25f : 1.9f; } else if (po.Up) { raise = 2.7f + .22f * MathF.Sin(ph * 3 + k); outw = k * .35f; bend = .45f; }
            else if (po.Sit) { raise = 1.02f; outw = -k * .10f; bend = .42f; } else if (po.Jump) { raise = k > 0 ? 2.35f : -.55f; outw = k * .40f; bend = .5f; } else if (down) { raise = 1.9f + .5f * k; outw = k * .7f; bend = .35f; } else if (po.Talk) { raise = k > 0 ? .6f + .40f * MathF.Sin(ph * 1.3f) : .35f; outw = k * .2f; bend = 1.2f + .4f * MathF.Sin(ph * 1.7f + k); } else if (po.Wheel) { raise = 1.05f; bend = .5f; }
            var arm = RX(raise) * Matrix4x4.CreateRotationZ(outw) * Tr(sh * k, 1.375f, 0) * up; bool bare = outfit == Detailed.Tee && !coated; if (fine) { sleeves[bare ? 2 : 0].Add(arm, T(top)); if (bare) sleeves[1].Add(arm, T(skin)); } else limb.Add(Matrix4x4.CreateScale(.145f, .28f, .150f) * arm, T(top)); var el = RX(bend) * Tr(0, -.26f, 0) * arm; if (fine) { fores[bare ? 1 : outfit is 1 or Detailed.Uniform ? 2 : 0].Add(el, T(bare ? skin : top)); bool shut = po.Aim && (k > 0 || two) || po.Punch > 0 || po.Sit || po.Wheel || run; palms[shut ? 1 : 0].Add(Matrix4x4.CreateScale(k, 1, 1) * Tr(0, -.222f, 0) * el, T(skin)); }
            else { cuff.Add(Matrix4x4.CreateScale(.125f, .225f, .130f) * el, T(top)); hand.Add(Matrix4x4.CreateScale(1.75f * k, 1.6f, 1.65f) * Tr(0, -.215f, 0) * el, T(skin)); } if (k > 0 && po.Gun > 0) gunM[po.Gun - 1].Add(Matrix4x4.CreateScale(1.65f) * (po.Aim ? Matrix4x4.Identity : RX(.15f)) * Tr(0, -.27f, 0) * el, new(1, 1, 1, 0));
        }
    }

    /// The body rides on soft springs above wheels that stay put; knocks crumple it and spring the bonnet.
    void DrawCar(Vehicle v, bool on, bool brake, bool driven = false, Vector3? shirt = null)
    {
        var fe = new Vector2(eye.X, eye.Z); float d2 = Vector2.DistanceSquared(v.Pos, fe); if (d2 > 45 * 45 && !view.Sphere(new(v.Pos.X, v.Y + 1, v.Pos.Y), v.S.Len + 2)) return;
        var m = v.Matrix; float q = v.Squash; var body = Matrix4x4.CreateScale(1 + q * .35f, 1 - q, 1 + q * .15f) * Matrix4x4.CreateRotationZ(v.LeanR) * RX(v.LeanP) * m; int hurt = v.Wreck ? 7 : v.Hp > 85 ? 0 : (int)M.Clamp((100 - v.Hp) / 100 * 7, 1, 6); (d2 < CarFine ? cars : d2 < CarMid ? carsMid : carsFar)[(int)v.S.Kind].Add(body, new(v.Colour, (on ? 1 : 0) + (brake ? 2 : 0) + 4 * hurt)); if (d2 < CarMid) DrawKit(v, body); if (d2 > 150 * 150) return;
        bool bus = v.S.Kind == CarKind.Bus, rod = v.S.Kind == CarKind.HotRod; float hb = v.S.Base / 2, ww = bus ? .34f : v.S.Kind is CarKind.Pickup or CarKind.Buggy or CarKind.Muscle or CarKind.Rocket ? .36f : v.S.Kind is CarKind.Mini or CarKind.MilkFloat ? .22f : .29f;
        for (int i = 0; i < 4; i++) { bool f = i < 2, r = i % 2 == 1; float R = v.S.WheelR * (rod && !f ? 1.35f : 1), w = ww * (rod ? f ? .8f : 1.5f : 1), x = v.S.Wid / 2 - w * .42f + .02f; bool close = d2 < CarFine; (close ? wheels[Detailed.WheelOf(v.S.Kind)] : wheel).Add(RX(-v.Spin * v.S.WheelR / R) * Matrix4x4.CreateScale(close && !r ? -w : w, R, R) * Matrix4x4.CreateRotationY(f ? -v.Steer : 0) * Tr(r ? x : -x, R, f ? -hb : hb) * m, new(1, 1, 1, 0)); if (close && v.Kit is { } kt && kt[1] > 0) kitM[5].Add(Matrix4x4.CreateScale(w, R, R) * Matrix4x4.CreateRotationY(f ? -v.Steer : 0) * Tr(r ? x : -x, R, f ? -hb : hb) * m, new(Bands[kt[1]], 0)); }
        if (d2 > 70 * 70) return; if (v.Hp < 48 && !v.S.Open && v.S.Kind is not (CarKind.Bus or CarKind.Van or CarKind.IceCream))
        { float L = v.S.Len / 2, y = v.S.Kind == CarKind.Pickup ? 1.29f : 1.045f, a = v.Wreck ? .9f : .32f + .10f * MathF.Sin(time * 17 + v.Pos.X) * M.Smooth(1, 14, v.Speed); bay.Add(Matrix4x4.CreateScale(v.S.Wid * .66f, .10f, L * .42f) * Tr(0, y - .07f, -L * .66f) * body, new(1, 1, 1, 0)); flap.Add(Matrix4x4.CreateScale(v.S.Wid * .74f, .035f, L * .52f) * RX(a) * Tr(0, y, -L * .40f) * body, new(v.Colour, 0)); }
        if (driven && !v.Wreck && v.S.Kind != CarKind.Bus && d2 < (v.S.Open ? 70 * 70 : CarFine) && !(sim.FirstPerson && v == sim.Car && Free == null))
        {
            bool me = v == sim.Car || shirt != null; int id = ((int)(v.Colour.X * 911 + v.Colour.Y * 5077 + v.Colour.Z * 20011) + (int)v.S.Kind * 977) & 0xffff; var r = new Random(id); Vector3 skin = me ? new(.88f, .69f, .57f) : People.Skins[r.Next(People.Skins.Length)], tp = shirt ?? (me ? TeamColours[0] : People.Clothes[r.Next(People.Clothes.Length)]), hr = me ? new(.22f, .11f, .05f) : People.Hairs[r.Next(People.Hairs.Length)]; bool law = v.S.Kind == CarKind.Police && !me; if (law) { tp = new(.12f, .14f, .22f); hr = new(.06f, .07f, .12f); }
            Figure(default, 0, 0, 0, 0, v.S.Open ? .94f : .80f, skin, tp, new(.16f, .18f, .24f), hr, false, law ? 100 : me ? 0 : r.Next(6), new() { Seed = me ? 0 : 1 + id * .001f, Roof = !v.S.Open, Sit = true, Seat = Tr(0, 0, 0) * Matrix4x4.CreateTranslation(Detailed.DriverAt(v.S.Kind) + new Vector3(0, .08f, 0)) * body });
        }
    }
}

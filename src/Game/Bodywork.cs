using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// The daft end of car ownership: spoilers, wheels, decals, horns and underglow. It changes nothing but the look and the noise.
public sealed partial class Sim
{
    public static readonly (string name, string[] kinds)[] Styling = [("Spoiler", ["None", "Lip", "Wing", "Ironing board"]), ("Wheels", ["As it came", "Hubcaps", "Alloys", "Chrome", "Off-road"]), ("Decals", ["None", "Stripes", "Number", "Stripes and number", "Checks"]), ("Horn", ["Standard", "Deep", "Clown", "La Cucaracha", "Ice cream"]), ("Underglow", ["None", "Blue", "Pink", "Green", "Purple", "Gold"])];
    public const int StylePrice = 30; public int StyleOf(CarKind k, int part) => (int)Modules.Saved.GetValueOrDefault($"Style.{k}.{part}"); public int[] StyleFor(CarKind k) => [.. Enumerable.Range(0, Styling.Length).Select(i => StyleOf(k, i))];
    public Ring Restyle(CarKind k, int part)
    {
        if (!Owned.Contains(k) || Broken.Contains(k)) { Say("You need to own it, in one piece"); return Ring.Locked; } if (k == CarKind.Bus && part < 3 || Models.Spec(k).Bike && part < 3) { Say("Nowhere to put one on that"); return Ring.Locked; } int next = (StyleOf(k, part) + 1) % Styling[part].kinds.Length; if (next > 0 && Cash < StylePrice) { Say($"You need £{StylePrice - Cash} more"); return Ring.Short; }
        if (next > 0) Cash -= StylePrice; Modules.Saved[$"Style.{k}.{part}"] = next; if (Mine is { } v && v.S.Kind == k) v.Look = StyleFor(k); Audio.HornKind = StyleOf(k, 3); if (part == 3) { Audio.Toot(.7f); } else Audio.Coin(); Tally("Styled", 1); return Ring.Ok;
    }
}
public static partial class Detailed
{
    /// 1 to 3, standing on the boot of a car one metre wide either side.
    public static MeshBuilder Spoiler(int k)
    {
        var m = new MeshBuilder(); if (k == 1) { Tube(m, [X(-.80f, .03f, 0), X(-.4f, .07f, .05f), X(.4f, .07f, .05f), X(.80f, .03f, 0)], [.05f], 16, 8, ~0u, Mat.Paint, .5f); return m; } float h = k == 2 ? .24f : .52f, w = k == 2 ? .84f : 1.02f, d = k == 2 ? .13f : .24f;
        foreach (int s in new[] { -1, 1 }) { m.Box(X(s * .48f, h / 2, .02f), Vector2.UnitX, .022f, h / 2 + .05f, .08f, Dark, Mat.Solid, true); m.Box(X(s * w, h + .02f, .03f), Vector2.UnitX, .016f, k == 2 ? .08f : .16f, d + .03f, Dark, Mat.Solid, true); } m.Box(X(0, h + .02f, .03f), Vector2.UnitX, w, .022f, d, ~0u, Mat.Paint, true); if (k == 3) m.Box(X(0, h - .15f, .08f), Vector2.UnitX, w * .9f, .016f, d * .55f, ~0u, Mat.Paint, true); return m;
    }
    /// Where a spoiler sits: right at the back edge.
    public static Vector3 BootAt(CarSpec s) { float L = s.Len / 2; if (!Shapes.TryGetValue(s.Kind, out var sh)) return X(0, s.Kind == CarKind.HotRod ? 1.0f : s.Kind == CarKind.Buggy ? 1.12f : s.Tall - .1f, L * .86f); bool tall = s.Kind is CarKind.Van or CarKind.IceCream or CarKind.Estate or CarKind.Hatch or CarKind.Nova or CarKind.Mini; float z = s.Kind == CarKind.Pickup ? .02f : tall ? .62f : .86f; return X(0, Soft(sh.Roof, z, .035f) + .01f, z * L); }
    static MeshBuilder Flat(CarSpec s, int kind)
    {
        var m = new MeshBuilder(); float L = s.Len / 2, W = s.Wid / 2; bool round = kind is 2 or 3, lines = kind is 1 or 3; if (!Shapes.TryGetValue(s.Kind, out var sh)) { lines = false; round = true; }
        if (lines || kind == 4 && sh != null) { const float dz = .05f; int row = 0; for (float z = -.90f; z < .90f; z += dz, row++) { float a = Soft(sh!.Roof, z, .035f) + .012f, b = Soft(sh.Roof, z + dz, .035f) + .012f; if (MathF.Abs(b - a) > dz * L * .42f) continue; if (kind == 4 && (z is < -.12f or > .55f)) continue; if (kind == 4) { for (int i = 0; i < 8; i++) if ((i + row) % 2 == 0) { float x = -.44f * W * 1.2f + i * .132f * W * 1f, w = .132f * W; m.Quad(X(x, a, z * L), X(x, b, (z + dz) * L), X(x + w, b, (z + dz) * L), X(x + w, a, z * L), Dark, Mat.Solid); } } else foreach (int k in new[] { -1, 1 }) { float x0 = k * .10f * W - .07f * W, x1 = x0 + .14f * W; m.Quad(X(x0 + k * .05f, a, z * L), X(x0 + k * .05f, b, (z + dz) * L), X(x1 + k * .05f, b, (z + dz) * L), X(x1 + k * .05f, a, z * L), Bone, Mat.Solid); } } }
        if (round) foreach (int k in new[] { -1, 1 }) { float y = s.Kind is CarKind.Van or CarKind.IceCream or CarKind.Pickup ? .95f : .66f, z = s.Kind == CarKind.HotRod ? .45f : .12f, x = k * (s.Kind == CarKind.HotRod ? .70f : W * 1.012f); m.Cylinder(X(x, y, z), X(x + k * .014f, y, z), .235f, .235f, 28, Bone, Mat.Solid); string n = ((int)s.Kind * 7 + 11).ToString(); Type?.World(m, n, X(x + k * .020f, y, z), X(0, 0, -k), .30f, Dark); }
        return m;
    }
    public static MeshBuilder Glowstrip() { var m = new MeshBuilder(); foreach (int s in new[] { -1, 1 }) m.Box(X(s * .86f, .17f, 0), Vector2.UnitX, .03f, .018f, .72f, ~0u, Mat.Glow, true); return m; }
}
public sealed partial class App
{
    static readonly Vector3[] Neon = [default, new(.10f, .45f, 1), new(1, .15f, .65f), new(.15f, 1, .35f), new(.60f, .15f, 1), new(1, .65f, .10f)]; bool styling; int styleAt;
    void DrawStyle(Vehicle v, Matrix4x4 body)
    {
        if (v.Look is not { } k) return; var s = v.S; if (k[4] > 0 && !v.Wreck) { var c = Neon[k[4]]; Prop("underglow", Detailed.Glowstrip, Matrix4x4.CreateScale(s.Wid / 2, 1, s.Base / 2) * body, new(c * 1.6f, 0)); lamps.Add(new() { Pos = new(v.Pos.X, v.Y + .28f, v.Pos.Y), Range = 4.2f, Color = c * (1.2f + 3 * sim.Sky.Night), Dir = -Vector3.UnitY, Cone = -2 }); } if (s.Bike || s.Kind == CarKind.Bus) return;
        if (k[0] > 0) Prop("spoiler" + k[0], () => Detailed.Spoiler(k[0]), Matrix4x4.CreateScale(s.Wid / 2, 1, 1) * Matrix4x4.CreateTranslation(Detailed.Toon(s, Detailed.BootAt(s))) * body, new(v.Colour, 0)); if (k[2] > 0) Prop($"decal{s.Kind}{k[2]}", () => Detailed.Decal(s, k[2]), body, new(1, 1, 1, 0));
    }
    void StyleKeys(int move, bool go) { if (move != 0) { styleAt = (styleAt - move + Sim.Styling.Length) % Sim.Styling.Length; sim.Audio.Click(); } var kind = Sim.Deals[pick].Kind; if (go && sim.Restyle(kind, styleAt) == Sim.Ring.Ok) { preview!.Look = sim.StyleFor(kind); preview.Squash = -.08f; phoneT = 0; Keep(); } }
    void StyleHud(Deal d, float x, float y)
    {
        ui.Text("Bodywork", x + 2, y + 56, 19, Dim); for (int i = 0; i < Sim.Styling.Length; i++) { float ry = y + 90 + i * 46; if (i == styleAt) ui.Rect(x - 10, ry - 4, 430, 42, M.Hex(0x15101a, .13f), 5); ui.BrushText(Sim.Styling[i].name, x + 2, ry - 1, 27, Ink); ui.Text(Sim.Styling[i].kinds[sim.StyleOf(d.Kind, i)], x + 412, ry + 6, 19, i == styleAt ? Ink : Dim, 1); }
        ui.Brush(x - 8, y + 326, 430, 56, sim.Cash >= Sim.StylePrice ? Gold : M.Hex(0x8a7c70)); ui.BrushText($"Next one, £{Sim.StylePrice}", x + 206, y + 331, 34, M.Hex(0xfdf6e3), .5f); ui.Text("Looks only. It won't go any faster" + Prompt.Or(".  Tab for cars", ".  X for cars"), x + 206, y + 392, 16, Dim, .5f);
    }
}

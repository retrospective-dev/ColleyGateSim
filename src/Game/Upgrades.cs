using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Something fitted to a car at a phone box, in three stages.
public sealed record Part(string Name, string[] Stages, string Does);

public sealed partial class Sim
{
    public const int Stages = 3;
    public static readonly Part[] Parts = [
        new("Engine", ["Hot cam", "Big carbs", "Turbo"], "Pulls harder and goes faster"), new("Tyres", ["Soft rubber", "Rally set", "Slicks"], "Holds on in the bends, and on grass"),
        new("Armour", ["Bull bar", "Side rails", "Full cage"], "Takes more of a battering"), new("Boost", ["Bigger bottle", "Twin bottles", "Rocket fuel"], "Lasts longer and fills faster")];
    /// Stage of each part for each car, in the order of Parts.
    public readonly Dictionary<CarKind, int[]> Fitted = new(); readonly Dictionary<CarKind, CarSpec> tuned = new();
    public int StageOf(CarKind k, int part) => Fitted.TryGetValue(k, out var f) && part < f.Length ? Math.Clamp(f[part], 0, Stages) : 0;
    public int[] KitOf(CarKind k) => [.. Enumerable.Range(0, Parts.Length).Select(i => StageOf(k, i))];
    /// Dearer cars cost more to work on.
    public static int PartPrice(CarKind k, int stage) { var d = DealFor(k); float value = d.Kind == CarKind.Rocket ? 1800 : d.Price; return (int)MathF.Round((50 + value * .10f) * stage switch { 1 => 1, 2 => 2, _ => 3.5f } / 5) * 5; }
    public static CarSpec Tune(CarSpec s, int engine, int tyres, int armour, int boost) => s with { Power = s.Power * (1 + .15f * engine), MaxForce = s.MaxForce * (1 + .10f * engine), Top = s.Top * (1 + .05f * engine), Grip = s.Grip * (1 + .035f * tyres), Dirt = MathF.Min(1, s.Dirt + .10f * tyres), Tough = s.Tough * (1 + .40f * armour), Tank = 1 + .4f * boost };
    /// The player's own version of a car.
    public CarSpec Tuned(CarKind k) { if (tuned.TryGetValue(k, out var s)) return s; var f = KitOf(k); return tuned[k] = f.All(q => q == 0) ? Models.Spec(k) : Tune(Models.Spec(k), f[0], f[1], f[2], f[3]); }
    public void Refit(Vehicle v) { v.S = Tuned(v.S.Kind); v.Kit = KitOf(v.S.Kind); v.Look = StyleFor(v.S.Kind); }
    /// Everyone drives standard cars when playing together, so nobody turns up with an advantage the host would have to correct.
    void Standard() { if (Car is not { } v) return; if (Online != null) { if (v.Kit != null) { v.S = Models.Spec(v.S.Kind); v.Kit = null; } } else if (v == Mine && v.Kit == null) Refit(v); }
    public Ring Fit(CarKind k, int part)
    {
        int now = StageOf(k, part); if (!Owned.Contains(k) || Broken.Contains(k)) { Say(Owned.Contains(k) ? "Fix it first" : "You need to own it first"); return Ring.Locked; } if (now >= Stages) { Say("That's as good as it gets"); return Ring.Locked; }
        int cost = PartPrice(k, now + 1); if (Cash < cost) { Say($"You need £{cost - Cash} more"); Audio.Click(); return Ring.Short; }
        Cash -= cost; var f = KitOf(k); f[part]++; Fitted[k] = f; tuned.Remove(k); if (Mine is { } v && v.S.Kind == k) Refit(v); Audio.Coin(); Say($"{Parts[part].Stages[now]} fitted"); return Ring.Ok;
    }
}

public static partial class Detailed
{
    // Fitted parts, made for a car one metre wide either side of the middle and stretched to suit.
    public static MeshBuilder BullBar() { var m = new MeshBuilder(); foreach (float y in new[] { .42f, .62f, .82f }) Tube(m, [X(-.80f, y, .16f), X(-.72f, y, -.02f), X(0, y, -.07f), X(.72f, y, -.02f), X(.80f, y, .16f)], [.036f], 20, 8, ~0u, Mat.Plain); foreach (float x in new[] { -.42f, .42f }) Tube(m, X(x, .30f, 0), X(x, .90f, -.03f), .042f, ~0u, Mat.Plain, 8); foreach (float x in new[] { -.42f, .42f }) m.Box(X(x, .36f, .12f), Vector2.UnitX, .05f, .06f, .16f, Dark, Mat.Solid, true); return m; }
    /// Runs one unit forward and back.
    public static MeshBuilder SideRail() { var m = new MeshBuilder(); foreach (int s in new[] { -1, 1 }) { Tube(m, [X(s * .93f, .26f, -1), X(s * 1.04f, .27f, -.86f), X(s * 1.04f, .27f, .86f), X(s * .93f, .26f, 1)], [.045f], 24, 8, ~0u, Mat.Plain); foreach (float z in new[] { -.5f, 0, .5f }) Tube(m, X(s * .85f, .30f, z), X(s * 1.03f, .27f, z), .026f, Dark); } return m; }
    /// Hoops over a roof whose top is at nought.
    public static MeshBuilder Cage() { var m = new MeshBuilder(); foreach (float z in new[] { -.42f, .42f }) Tube(m, [X(-.80f, -.24f, z), X(-.72f, .03f, z), X(-.5f, .09f, z), X(.5f, .09f, z), X(.72f, .03f, z), X(.80f, -.24f, z)], [.032f], 24, 8, ~0u, Mat.Plain); foreach (float x in new[] { -.58f, .58f }) Tube(m, X(x, .08f, -.42f), X(x, .08f, .42f), .030f, ~0u, Mat.Plain, 8); return m; }
    public static MeshBuilder Scoop() { var m = new MeshBuilder(); m.Blob(X(0, 0, .04f), X(.24f, .15f, .34f), 3, ~0u, Mat.Paint); m.Cylinder(X(0, .055f, -.22f), X(0, .055f, -.33f), .115f, .125f, 20, Chrome, Mat.Solid, false); m.Cylinder(X(0, .055f, -.27f), X(0, .055f, -.28f), .11f, .11f, 20, Thread, Mat.Solid); Ring(m, X(0, .055f, -.33f), Vector3.UnitX, Vector3.UnitY, .125f, .016f, Chrome, Mat.Solid, 22, 6); return m; }
    /// One bottle with its valve and strap, lying along the car.
    public static MeshBuilder Bottle() { var m = new MeshBuilder(); m.Cylinder(X(0, 0, -.22f), X(0, 0, .16f), .085f, .085f, 16, M.Hex(0x1f7fe0), Mat.Solid); foreach (float z in new[] { -.22f, .16f }) m.Blob(X(0, 0, z), X(.085f, .085f, .06f), 2, M.Hex(0x1f7fe0), Mat.Solid); m.Cylinder(X(0, 0, .20f), X(0, 0, .28f), .030f, .024f, 10, Chrome, Mat.Solid); foreach (float z in new[] { -.13f, .07f }) Ring(m, X(0, 0, z), Vector3.UnitX, Vector3.UnitY, .088f, .012f, Chrome, Mat.Solid, 18, 5); m.Blob(X(0, .088f, -.03f), X(.045f, .006f, .05f), 1, Bone, Mat.Solid); return m; }
    /// A coloured band on the tyre wall, for a wheel of radius one.
    public static MeshBuilder Band() { var m = new MeshBuilder(); foreach (float x in new[] { -.497f, .497f }) Ring(m, X(x, 0, 0), Vector3.UnitY, Vector3.UnitZ, .88f, .028f, ~0u, Mat.Plain, 48, 6); return m; }
    /// Where the bonnet scoop sits, or null for cars with nowhere to put one.
    public static Vector3? BonnetAt(CarSpec s) { if (s.Kind is CarKind.Muscle or CarKind.Van or CarKind.IceCream || !Shapes.TryGetValue(s.Kind, out var sh)) return null; return X(0, Soft(sh.Deck, -.60f, .035f) + .02f, -.60f * s.Len / 2); }
}

public sealed partial class App
{
    InstancedMesh[] kitM = []; static readonly Vector3[] Metal = [default, new(.62f, .64f, .70f), new(.16f, .17f, .20f), new(1.0f, .72f, .12f)], Bands = [default, new(.95f, .95f, .92f), new(1.0f, .45f, .05f), new(.95f, .10f, .08f)];
    bool tuning; int partAt;
    void KitMeshes() => kitM = new[] { Detailed.BullBar(), Detailed.SideRail(), Detailed.Cage(), Detailed.Scoop(), Detailed.Bottle(), Detailed.Band() }.Select(b => new InstancedMesh(b)).ToArray();
    /// The parts that have been fitted, on top of the car itself.
    void DrawKit(Vehicle v, Matrix4x4 body)
    {
        if (v.Kit is not { } k || kitM.Length == 0 || v.S.Bike) return; var s = v.S; float L = -Detailed.Toon(s, new(0, .4f, -s.Len / 2)).Z, W = s.Wid / 2 * 1.06f, up_ = s.WheelR * (Detailed.WheelGrow(s) - 1) + .05f; bool bus = s.Kind == CarKind.Bus; var tin = new Vector4(Metal[k[2]], 0); if (v.Wreck) tin = new(.06f, .055f, .055f, 0);
        if (k[2] > 0) kitM[0].Add(Matrix4x4.CreateScale(W, bus ? 1.15f : 1, 1) * Tr(0, up_ + (s.Kind == CarKind.Pickup ? .10f : 0), -L - .20f) * body, tin); if (k[2] > 1) kitM[1].Add(Matrix4x4.CreateScale(W, 1, s.Base / 2 - s.WheelR - .08f) * body, tin); if (k[2] > 2 && !s.Open && s.Kind is not (CarKind.Bus or CarKind.IceCream or CarKind.Van)) kitM[2].Add(Matrix4x4.CreateScale(W, 1, s.Len * .22f) * Tr(0, Detailed.Toon(s, new(0, Detailed.RoofOf(s), 0)).Y, s.Len * .06f) * body, tin);
        if (k[0] > 0 && Detailed.BonnetAt(s) is { } at) kitM[3].Add(Matrix4x4.CreateScale(.72f + .16f * k[0]) * Matrix4x4.CreateTranslation(Detailed.Toon(s, at)) * body, new(v.Colour, 0));
        for (int i = 0; i < k[3]; i++) kitM[4].Add(Tr((i - (k[3] - 1) / 2f) * .22f, up_ + (bus ? .42f : .24f), L + .02f) * body, new(1, 1, 1, 0));
    }
    void PartsKeys(int move, bool go)
    {
        if (move != 0) { partAt = (partAt - move + Sim.Parts.Length) % Sim.Parts.Length; sim.Audio.Click(); } var kind = Sim.Deals[pick].Kind; if (go && sim.Fit(kind, partAt) == Sim.Ring.Ok) { sim.Refit(preview!); preview!.Squash = -.10f; phoneT = 0; Keep(); }
    }
    void PartsHud(Deal d, float x, float y)
    {
        ui.Text("Upgrades", x + 2, y + 56, 19, Dim); for (int i = 0; i < Sim.Parts.Length; i++)
        {
            var p = Sim.Parts[i]; int n = sim.StageOf(d.Kind, i); float ry = y + 86 + i * 58; if (i == partAt) ui.Rect(x - 10, ry - 4, 430, 54, M.Hex(0x15101a, .13f), 5); ui.BrushText(p.Name, x + 2, ry - 2, 28, Ink); ui.Text(n < Sim.Stages ? "Next: " + p.Stages[n] : p.Stages[n - 1] + ", the best there is", x + 4, ry + 29, 14, Dim);
            for (int q = 0; q < Sim.Stages; q++) { ui.Rect(x + 214 + q * 40, ry + 13, 34, 16, M.Hex(0x15101a), 4); ui.Rect(x + 216 + q * 40, ry + 15, 30, 12, q < n ? Gold : M.Hex(0xcfc4ae), 3); } ui.Text(n < Sim.Stages ? $"£{Sim.PartPrice(d.Kind, n + 1)}" : "Done", x + 412, ry + 11, 18, n < Sim.Stages && sim.Cash >= Sim.PartPrice(d.Kind, n + 1) ? Ink : Dim, 1);
        }
        int now = sim.StageOf(d.Kind, partAt); bool full = now >= Sim.Stages, can = !full && sim.Cash >= Sim.PartPrice(d.Kind, now + 1); ui.Brush(x - 8, y + 326, 430, 56, can ? Gold : M.Hex(0x8a7c70)); ui.BrushText(full ? "Nothing left to fit" : $"Fit it for £{Sim.PartPrice(d.Kind, now + 1)}", x + 206, y + 331, 34, M.Hex(0xfdf6e3), .5f); ui.Text(Sim.Parts[partAt].Does + Prompt.Or(".  Tab for bodywork", ".  X for bodywork"), x + 206, y + 392, 16, Dim, .5f);
    }
}

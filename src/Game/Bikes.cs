using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Two wheels: how they look, how they lift, and what happens when you hit something.
public static partial class Detailed
{
    /// Spokes and tyre for a bike, radius one, standing across x.
    public static MeshBuilder BikeWheel()
    {
        var m = new MeshBuilder(); uint tyre = M.Hex(0x1a1a1f); Ring(m, default, Vector3.UnitY, Vector3.UnitZ, .86f, .15f, tyre, Mat.Solid, 44, 9); Ring(m, default, Vector3.UnitY, Vector3.UnitZ, .72f, .05f, Chrome, Mat.Solid, 40, 6);
        for (int i = 0; i < 9; i++) { float a = i * M.Tau / 9; var d = X(0, MathF.Cos(a), MathF.Sin(a)); Tube(m, d * .10f, d * .72f, .032f, Chrome); } m.Cylinder(X(-.14f, 0, 0), X(.14f, 0, 0), .14f, .14f, 14, Dark, Mat.Solid); m.Cylinder(X(.05f, 0, 0), X(.08f, 0, 0), .34f, .34f, 22, Steel, Mat.Solid); return m;
    }
    static MeshBuilder Bike(CarSpec s, bool far)
    {
        var m = new MeshBuilder(); bool ped = s.Kind == CarKind.Moped; float wb = s.Base / 2, R = s.WheelR; uint seat = M.Hex(0x2a2226), red = M.Hex(0xe5401c); int seg = far ? 5 : 10; void T(Vector3 a, Vector3 b, float r, uint c, Mat mat = Mat.Solid) => Tube(m, a, b, r, c, mat, seg);
        if (ped)
        { // step-through, with a box on the back for the chips
            Tube(m, [X(0, .98f, -wb + .20f), X(0, .62f, -wb + .28f), X(0, .34f, -.16f), X(0, .33f, .10f)], [.16f, .15f, .13f, .12f], far ? 5 : 14, seg, Clear, Mat.Paint, 1.35f); m.Blob(X(0, .50f, .36f), X(.17f, .24f, .40f), far ? 1 : 3, Clear, Mat.Paint); m.Blob(X(0, .76f, .24f), X(.14f, .06f, .30f), far ? 1 : 3, seat, Mat.Solid); m.Box(X(0, .30f, -.06f), Vector2.UnitX, .16f, .025f, .22f, Dark, Mat.Solid, true);
            foreach (int k in new[] { -1, 1 }) T(X(k * .055f, R, -wb), X(k * .055f, .70f, -wb + .22f), .024f, Chrome); m.Blob(X(0, R * 1.62f, -wb), X(.085f, .10f, R * 1.02f), far ? 1 : 3, Clear, Mat.Paint); m.Blob(X(0, .92f, -wb + .10f), X(.09f, .09f, .06f), 2, Clear, Mat.HeadLamp); m.Blob(X(0, .60f, wb + .13f), X(.06f, .035f, .03f), 1, Clear, Mat.TailLamp);
            m.Box(X(0, 1.02f, wb + .02f), Vector2.UnitX, .24f, .22f, .22f, red, Mat.Solid, true); m.Box(X(0, 1.25f, wb + .02f), Vector2.UnitX, .25f, .02f, .23f, Bone, Mat.Solid, true); T(X(0, .72f, wb - .16f), X(0, .82f, wb), .03f, Steel); if (!far) { Type?.World(m, "HOT!", X(0, 1.02f, wb + .245f), Vector3.UnitX, .17f, Bone); foreach (int k in new[] { -1, 1 }) Type?.World(m, "CHIPS", X(k * .246f, 1.02f, wb + .02f), X(0, 0, -k), .14f, Bone); }
            m.Cylinder(X(.14f, .30f, .20f), X(.15f, .34f, wb + .20f), .035f, .05f, seg, Chrome, Mat.Solid); foreach (int k in new[] { -1, 1 }) { T(X(0, 1.02f, -wb + .20f), X(k * .29f, 1.08f, -wb + .30f), .016f, Chrome); T(X(k * .20f, 1.06f, -wb + .27f), X(k * .32f, 1.085f, -wb + .31f), .024f, Dark); T(X(k * .22f, 1.07f, -wb + .27f), X(k * .27f, 1.24f, -wb + .24f), .008f, Chrome); m.Blob(X(k * .28f, 1.27f, -wb + .24f), X(.06f, .045f, .014f), far ? 1 : 2, Dark, Mat.Solid); }
        }
        else
        {
            foreach (int k in new[] { -1, 1 }) { T(X(k * .085f, R, -wb), X(k * .085f, .92f, -wb + .27f), .030f, Chrome); T(X(k * .13f, R, wb), X(k * .11f, .44f, .12f), .030f, Dark); T(X(k * .14f, .46f, wb - .06f), X(k * .12f, .74f, wb - .16f), .024f, red); T(X(0, .96f, -wb + .27f), X(k * .33f, 1.02f, -wb + .40f), .017f, Chrome); T(X(k * .22f, 1.00f, -wb + .36f), X(k * .36f, 1.02f, -wb + .42f), .026f, Dark); T(X(k * .24f, 1.01f, -wb + .37f), X(k * .33f, 1.17f, -wb + .33f), .009f, Chrome); m.Blob(X(k * .34f, 1.19f, -wb + .33f), X(.065f, .045f, .014f), far ? 1 : 2, Dark, Mat.Solid); T(X(k * .15f, .36f, .10f), X(k * .27f, .35f, .11f), .018f, Steel); }
            Tube(m, [X(0, .92f, -wb + .30f), X(0, .80f, -.10f), X(0, .72f, .42f)], [.05f], 8, seg, Dark, Mat.Solid); m.Blob(X(0, .90f, -.10f), X(.17f, .15f, .33f), far ? 1 : 3, Clear, Mat.Paint); m.Cylinder(X(0, 1.04f, -.12f), X(0, 1.065f, -.12f), .045f, .04f, 12, Chrome, Mat.Solid); Tube(m, [X(0, .83f, .16f), X(0, .82f, .42f), X(0, .93f, .72f), X(0, .96f, .86f)], [.13f, .14f, .11f, .05f], far ? 5 : 12, seg, seat, Mat.Solid, .55f); m.Blob(X(0, .80f, .72f), X(.10f, .08f, .24f), far ? 1 : 3, Clear, Mat.Paint);
            m.Box(X(0, .42f, -.02f), Vector2.UnitX, .13f, .13f, .20f, Steel, Mat.Solid, true); foreach (float z in new[] { -.16f, .08f }) for (int i = 0; i < (far ? 1 : 5); i++) m.Box(X(0, .58f + i * .035f, z), Vector2.UnitX, .12f - i * .006f, .010f, .085f, i % 2 == 0 ? Steel : Dark, Mat.Solid, true); foreach (int k in new[] { -1, 1 }) Tube(m, [X(k * .10f, .62f, -.24f), X(k * .15f, .40f, -.32f), X(k * .17f, .28f, -.04f), X(k * .19f, .32f, wb + .22f)], [.032f, .032f, .036f, .055f], far ? 6 : 16, seg, Chrome, Mat.Solid);
            m.Blob(X(0, R * 1.95f, -wb + .02f), X(.08f, .035f, R * .85f), far ? 1 : 3, Clear, Mat.Paint); m.Cylinder(X(0, .90f, -wb + .06f), X(0, .90f, -wb + .20f), .115f, .09f, 16, Chrome, Mat.Solid); m.Blob(X(0, .90f, -wb + .06f), X(.10f, .10f, .045f), 2, Clear, Mat.HeadLamp); m.Blob(X(0, .82f, wb + .20f), X(.07f, .04f, .03f), 1, Clear, Mat.TailLamp); if (!far) Plate(m, s.Kind, X(0, .66f, wb + .27f), false);
        }
        return m;
    }
}

public sealed partial class Sim
{
    /// Seconds left face down after coming off a bike.
    public float Sprawl; float wheelT; public float WheelieShown;
    /// Boost lifts the front. Hold it too long and it goes right over.
    void Wheelie(Vehicle v, float dt, Controls c)
    {
        bool pull = c.Boost && c.Move.Y > 0 && v.Speed > 3 && !v.Air && Playing; float want = pull ? 1.9f : -2.6f - v.Rear; v.RearV += (want - v.RearV) * M.Damp(5, dt); if (c.Move.Y < 0) v.RearV -= 9 * dt; v.Rear += v.RearV * dt; if (v.Rear <= 0) { v.Rear = 0; v.RearV = MathF.Max(0, v.RearV); }
        if (v.Rear > .22f) { wheelT += dt; WheelieShown = wheelT; v.Boost = MathF.Min(1, v.Boost + dt * .35f); } else { if (wheelT > 1) { int pay = (int)(wheelT * wheelT * 3); Coins(v.Pos, Math.Min(pay, 60)); Best_("Longest wheelie", wheelT); Say($"{wheelT:0.0} s wheelie"); } wheelT = 0; WheelieShown = 0; }
        if (v.Rear > 1.25f) { v.Rear = 0; v.RearV = 0; wheelT = 0; Thrown(v, 7, "TOO FAR!"); }
    }
    /// Over the handlebars. The bike slides on without you.
    public void Thrown(Vehicle v, float hit, string word = "SPLAT!")
    {
        if (v != Car || !Playing) return; var go = v.Vel; var p = v.Pos + v.R * 1.0f; if (Map.Push(p, .35f) != Vector2.Zero) p = v.Pos - v.R * 1.0f; if (Map.Push(p, .35f) != Vector2.Zero) p = v.Pos + Map.Push(v.Pos, .5f); v.Drift = 0; v.Throttle = 0; v.Boosting = false; v.Rear = v.RearV = 0; Park(v); if (v.Speed > .1f && !loose.Contains(v)) loose.Add(v); Car = null; Pos = p; Y = Map.Ground(p) + .4f; Vel = go * .55f; Vy = 3.4f; Grounded = false; Yaw = LookYaw = v.Yaw; Sprawl = 1.6f; Show(FxKind.Pow, On(p, 1.8f), default, 1.5f, word); Audio.Thud(.7f); Shake = .25f; Harm(MathF.Min(hit * 2.2f, 45)); Tally("Over the bars", 1); Modules.Raise(new CarLeft(v));
    }
}

/// Chips, curry and pizza, wanted hot. Any vehicle will do, but a moped pays best.
public sealed class Deliveries : Feature
{
    public override string Name => "Takeaway deliveries"; public static readonly string[] Shops = ["Wonky Slice Pizza", "Hot Coals Grill", "Copper Ladle Balti"]; readonly List<(Vector2 at, string name)> doors = new(); int at = -1;
    static readonly string[] Food = ["a twelve inch with everything", "six chips and a pickled egg", "a balti for five", "one very lonely kebab", "a naan the size of a duvet", "chips, no bag, straight in the hands"], After = ["\"It's still steaming! Have a tip.\"", "\"You're not our usual lad. He was slower.\"", "\"Where's me drink?\"", "\"I'd have come down in me slippers for that.\""];
    public override void Start() { doors.Clear(); foreach (var n in Shops) if (Shop(n) is { } p) doors.Add((p, n)); }
    public IReadOnlyList<(Vector2 at, string name)> Doors => doors;
    public override IEnumerable<(Vector2, int, string)> Marks { get { foreach (var d in doors) yield return (d.at, 0xff7a3c, "Deliveries"); } }
    public override void Update(float dt) { at = -1; if (!Free) return; for (int i = 0; i < doors.Count; i++) if (Close(doors[i].at, Driving ? 9 : 2.6f) && (Car == null || Car.Speed < 4)) at = i; if (at >= 0) Offer($"Deliver for {doors[at].name}"); }
    public override bool Use() { if (at < 0 || !Free) return false; Go(at); return true; }
    public void Go(int i)
    {
        int n = 3 + Math.Min(3, (int)Sim.Count("Delivery runs") / 2); var stops = new List<Vector2>(); for (int k = 0; k < n * 4 && stops.Count < n; k++) if (Sim.Handy(140, 520) is { } p && stops.All(q => Vector2.Distance(p, q) > 90)) stops.Add(p); if (stops.Count < 2) { Say("Nobody's hungry"); return; } var from = doors[i].at; var order = new List<Vector2>(); while (stops.Count > 0) { var near = stops.MinBy(q => Vector2.Distance(q, from)); stops.Remove(near); order.Add(near); from = near; }
        bool moped = Car?.S.Bike == true; int pay = order.Count * (moped ? 38 : 26); var steps = order.Select((p, k) => new Step(Do.Carry, $"{Food[(k + i * 2) % Food.Length]} to {(Street(p) is { Length: > 0 } s ? s : "the next stop")}".Trim() is var t ? char.ToUpper(t[0]) + t[1..] : "", p, moped ? 10.5f : 9.5f)).ToArray();
        Sim.SideJob(doors[i].name, pay, After[(int)Random(0, After.Length - .01f)], steps, () => { Sim.Tally("Delivery runs", 1); Sim.Tally("Meals delivered", order.Count); });
    }
    public override void Draw() { if (!Free) return; foreach (var d in doors) if (Close(d.at, 90)) Hoop(On(d.at, .15f), 1.1f + .1f * MathF.Sin(Clock * 3), new(1, .55f, .1f)); }
    public override void Demo(string how) { Sim.MoveTo(doors[0].at); if (how == "bike") { var v = new Vehicle(Models.Spec(CarKind.Moped), Sim.Kerb, Sim.KerbYaw, new(.1f, .6f, .7f)); v.Snap(Sim.Map); Sim.Enter(v); } }
}

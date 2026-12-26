using System.Numerics;
using Bostin;
using OpenTK.Graphics.OpenGL4;
namespace ColleyGate.Game;

public sealed partial class App
{
    InstancedMesh flap = null!, bay = null!;
    void ComicMeshes()
    {
        FolkMeshes(); FineCarMeshes();
        var b = new MeshBuilder(); b.Box(new(0, 0, -.5f), Vector2.UnitX, .5f, .5f, .5f, ~0u, Mat.Paint, true); flap = new(b); b = new(); b.Box(default, Vector2.UnitX, .5f, .5f, .5f, M.Hex(0x1b1b20), Mat.Solid, true); foreach (var (x, z, r) in new[] { (-.2f, -.1f, .16f), (.22f, .12f, .14f) }) b.Blob(new(x, .5f, z), new(r, .5f, r), 1, M.Hex(0x767c86), Mat.Solid); bay = new(b);
    }
    IEnumerable<InstancedMesh> ComicMovers() => FineCars().Concat([flap, bay]);

    /// The body rides on soft springs above wheels that stay put; knocks crumple it and spring the bonnet.
    void DrawCar(Vehicle v, bool on, bool brake, bool driven = false, Vector3? shirt = null)
    {
        var fe = new Vector2(eye.X, eye.Z); float d2 = Vector2.DistanceSquared(v.Pos, fe); if (d2 > 45 * 45 && !view.Sphere(new(v.Pos.X, v.Y + 1, v.Pos.Y), v.S.Len + 2)) return;
        var m = v.Matrix; float q = v.Squash; var body = Matrix4x4.CreateScale(1 + q * .35f, 1 - q, 1 + q * .15f) * Matrix4x4.CreateRotationZ(v.LeanR) * RX(v.LeanP) * m; int hurt = v.Wreck ? 7 : v.Hp > 85 ? 0 : (int)M.Clamp((100 - v.Hp) / 100 * 7, 1, 6); (d2 < CarFine ? cars : d2 < CarMid ? carsMid : carsFar)[(int)v.S.Kind].Add(body, new(v.Colour, (on ? 1 : 0) + (brake ? 2 : 0) + 4 * hurt)); if (d2 < CarMid) { DrawKit(v, body); DrawStyle(v, body); } if (d2 > 150 * 150) return;
        bool bus = v.S.Kind == CarKind.Bus, rod = v.S.Kind == CarKind.HotRod; float hb = v.S.Base / 2, ww = bus ? .34f : v.S.Kind is CarKind.Pickup or CarKind.Buggy or CarKind.Muscle or CarKind.Rocket ? .36f : v.S.Kind is CarKind.Mini or CarKind.MilkFloat ? .22f : .29f;
        if (v.S.Bike) foreach (int f in new[] { -1, 1 }) Prop("bike wheel", Detailed.BikeWheel, RX(-v.Spin) * Matrix4x4.CreateScale(f < 0 ? .30f : .38f, v.S.WheelR, v.S.WheelR) * RY(f < 0 ? -v.Steer * .6f : 0) * Tr(0, v.S.WheelR, f * hb) * body, new(1, 1, 1, 0)); else for (int i = 0; i < 4; i++) { bool f = i < 2, r = i % 2 == 1; float R = v.S.WheelR * (rod && !f ? 1.35f : 1) * Detailed.WheelGrow(v.S), w = ww * (rod ? f ? .8f : 1.5f : 1) * (bus ? 1 : 1.12f), x = v.S.Wid / 2 - w * .42f + (bus ? .02f : .085f); bool close = d2 < CarFine; (close ? wheels[v.Look is { } lk && lk[1] > 0 ? lk[1] - 1 : Detailed.WheelOf(v.S.Kind)] : wheel).Add(RX(-v.Spin * v.S.WheelR / R) * Matrix4x4.CreateScale(close && !r ? -w : w, R, R) * Matrix4x4.CreateRotationY(f ? -v.Steer : 0) * Tr(r ? x : -x, R, f ? -hb : hb) * m, new(1, 1, 1, 0)); if (close && v.Kit is { } kt && kt[1] > 0) kitM[5].Add(Matrix4x4.CreateScale(w, R, R) * Matrix4x4.CreateRotationY(f ? -v.Steer : 0) * Tr(r ? x : -x, R, f ? -hb : hb) * m, new(Bands[kt[1]], 0)); }
        if (d2 > 70 * 70) return; if (v.Hp < 48 && !v.S.Open && v.S.Kind is not (CarKind.Bus or CarKind.Van or CarKind.IceCream))
        { float L = v.S.Len / 2, y = v.S.Kind == CarKind.Pickup ? 1.29f : 1.045f, a = v.Wreck ? .9f : .32f + .10f * MathF.Sin(time * 17 + v.Pos.X) * M.Smooth(1, 14, v.Speed); bay.Add(Matrix4x4.CreateScale(v.S.Wid * .66f, .10f, L * .42f) * Tr(0, Detailed.Toon(v.S, new(0, y, -L * .6f)).Y - .07f, -L * .62f) * body, new(1, 1, 1, 0)); flap.Add(Matrix4x4.CreateScale(v.S.Wid * .74f, .035f, L * .52f) * RX(a) * Tr(0, Detailed.Toon(v.S, new(0, y, -L * .5f)).Y, -L * .40f) * body, new(v.Colour, 0)); }
        if (driven && !v.Wreck && v.S.Kind != CarKind.Bus && d2 < (v.S.Open ? 70 * 70 : CarFine) && !(sim.FirstPerson && v == sim.Car && Free == null))
        {
            bool me = v == sim.Car || shirt != null; int id = ((int)(v.Colour.X * 911 + v.Colour.Y * 5077 + v.Colour.Z * 20011) + (int)v.S.Kind * 977) & 0xffff; var r = new Random(id); Vector3 skin = me ? new(.88f, .69f, .57f) : People.Skins[r.Next(People.Skins.Length)], tp = shirt ?? (me ? sim.Playing ? sim.TopNow : TeamColours[0] : People.Clothes[r.Next(People.Clothes.Length)]), hr = me ? new(.16f, .10f, .06f) : People.Hairs[r.Next(People.Hairs.Length)]; bool law = v.S.Kind == CarKind.Police && !me; if (law) { tp = new(.80f, .92f, .12f); hr = new(.06f, .07f, .12f); }
            Figure(default, 0, 0, 0, 0, v.S.Open ? .94f : .80f, skin, tp, new(.16f, .18f, .24f), hr, false, law ? 100 : me ? 0 : r.Next(6), new() { Seed = me ? 0 : 1 + id * .001f, Roof = !v.S.Open, Sit = true, Wheel = true, Rest = body, Hold = Detailed.Toon(v.S, Detailed.WheelAt(v.S.Kind)), Seat = Matrix4x4.CreateTranslation(Detailed.Toon(v.S, Detailed.DriverAt(v.S.Kind)) + new Vector3(0, .08f, 0)) * body });
            if (v == sim.Car && sim.Passenger is { } rd && v.S.Kind is not (CarKind.HotRod or CarKind.MilkFloat)) { var at = Detailed.Toon(v.S, Detailed.DriverAt(v.S.Kind)); if (v.S.Bike) at += new Vector3(0, .06f, .42f); else at.X = -at.X; Figure(default, 0, 0, 0, 0, (v.S.Open ? .94f : .80f) * MathF.Min(rd.Scale, 1.05f), rd.Skin, rd.Top, rd.Legs, rd.Hair, false, rd.Style, new() { Seed = rd.Seed, Roof = !v.S.Open, Sit = true, Rest = body, Seat = Matrix4x4.CreateTranslation(at + new Vector3(0, .08f, 0)) * body }); }
        }
    }
}

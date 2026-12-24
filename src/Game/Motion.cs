using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Everything that decides how a figure stands at one moment.
public struct Stance
{
    public float Phase, Walk, Run, Air, Lean, Turn, Time, Seed, LookYaw, LookPitch, Rise;
}

/// Works out a figure's bones from its walk cycle. Feet are placed first and stay where they land; the legs are then solved to reach them.
public static class Motion
{
    public const int Bones = 18; public enum B { Pelvis, Spine, Chest, Neck, Head, ArmL, ForeL, HandL, ArmR, ForeR, HandR, LegL, ShinL, FootL, LegR, ShinR, FootR, Hair }
    public const float HipX = .088f, HipY = .90f, KneeY = .485f, AnkleY = .085f, ShoulderX = .178f, ShoulderY = 1.392f, ElbowY = 1.115f, WristY = .865f, HeadY = 1.478f;
    public static readonly Vector3[] Rest = [new(0, .92f, 0), new(0, 1.04f, .004f), new(0, 1.18f, .004f), new(0, 1.425f, .012f), new(0, 1.485f, .010f), new(-ShoulderX, ShoulderY, 0), new(-ShoulderX, ElbowY, 0), new(-ShoulderX, WristY, 0), new(ShoulderX, ShoulderY, 0), new(ShoulderX, ElbowY, 0), new(ShoulderX, WristY, 0), new(-HipX, HipY, 0), new(-HipX, KneeY, 0), new(-HipX, AnkleY, 0), new(HipX, HipY, 0), new(HipX, KneeY, 0), new(HipX, AnkleY, 0), new(0, 1.60f, .05f)];
    /// Radians of walk cycle per metre travelled, so that a planted foot keeps pace with the ground.
    public static float Rate(float run) => M.Lerp(4.6f, 2.5f, run);
    public static float RunAt(float speed) => M.Smooth(2.2f, 4.4f, speed);
    static float Duty(float run) => M.Lerp(.62f, .36f, run);
    const float Ball = -.115f, Heel = .055f;          // along the foot from the ankle

    /// The foot at one point of the cycle: where the sole rests, how far it is off the ground, and its tilt (+ toes up).
    public static (float z, float lift, float pitch, bool down) Step(float t, float run)
    {
        float d = Duty(run), stride = M.Tau / Rate(run), T = stride * d, z0 = -T * .47f, z1 = T * .53f; t -= MathF.Floor(t);
        if (t < d) { float u = t / d; float up = M.Lerp(.36f, .10f, run) * (1 - M.Smooth(0, .20f, u)), off = -M.Lerp(.62f, .80f, run) * M.Smooth(.60f, 1.02f, u); return (z0 + T * u, 0, up + off, true); }
        float v = (t - d) / (1 - d), m = stride * (1 - d), v2 = v * v, v3 = v2 * v; float z = (2 * v3 - 3 * v2 + 1) * z1 + (v3 - 2 * v2 + v) * m + (-2 * v3 + 3 * v2) * z0 + (v3 - v2) * m;
        float lift = MathF.Pow(MathF.Sin((v + .10f * MathF.Sin(v * M.Pi)) * M.Pi), M.Lerp(1.2f, 1.6f, run)) * M.Lerp(.055f, .29f, run); float pitch = v < .5f ? M.Lerp(-M.Lerp(.60f, .78f, run), -M.Lerp(.10f, .55f, run), M.Smooth(0, .5f, v)) : M.Lerp(-M.Lerp(.10f, .55f, run), M.Lerp(.36f, .10f, run), M.Smooth(.5f, 1, v)); return (z, lift, pitch, false);
    }
    static Matrix4x4 Aim(Vector3 down, Vector3 side) { var y = -Vector3.Normalize(down); var x = Vector3.Normalize(side - y * Vector3.Dot(side, y)); var z = Vector3.Cross(x, y); return new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1); }
    static Matrix4x4 Rx(float a) => Matrix4x4.CreateRotationX(a); static Matrix4x4 Ry(float a) => Matrix4x4.CreateRotationY(a); static Matrix4x4 Rz(float a) => Matrix4x4.CreateRotationZ(a);

    /// Fills `bones` with skinning matrices in the figure's own space (facing -z). `floor` gives the ground height, relative to the figure, under a point beside it.
    public static void Pose(in Stance s, Span<Matrix4x4> bones, Func<float, float, float>? floor = null)
    {
        float cyc = s.Phase / M.Tau, w = M.Clamp(s.Walk, 0, 1), run = s.Run * w, air = s.Air, idle = 1 - w, t = s.Time + s.Seed * 17; Span<Vector3> ankle = stackalloc Vector3[2]; Span<float> tilt = stackalloc float[2]; Span<float> fwd = stackalloc float[2];
        float shift = MathF.Sin(t * .42f) * .5f + MathF.Sin(t * .27f + 1) * .5f, breath = MathF.Sin(t * 1.55f);
        for (int k = 0; k < 2; k++)
        {
            float sd = k == 0 ? -1 : 1; var (z, lift, pitch, _) = Step(cyc + k * .5f, run); float px = sd * M.Lerp(M.Lerp(.100f, .066f, w), .050f, run), sz = M.Lerp(k == 0 ? -.045f : .035f, 0, w); fwd[k] = z; pitch *= w; float piv = pitch < 0 ? Ball : Heel;
            // the sole turns about its toe or heel, which is the part on the ground
            float cy = MathF.Cos(pitch), sy = MathF.Sin(pitch); float az = z * w + sz + piv + (-piv * cy + AnkleY * sy), ay = piv * sy + AnkleY * cy; ay = MathF.Max(ay, AnkleY * .8f) + lift * w; if (floor != null) ay += floor(px, z * w + sz); var a = new Vector3(px, ay, az);
            var hang = new Vector3(sd * .09f, .20f + (k == 0 ? .16f : .02f) - .05f * s.Rise, k == 0 ? -.10f : .17f); ankle[k] = Vector3.Lerp(a, hang, air); tilt[k] = M.Lerp(pitch, -.55f, air);
        }
        float c1 = MathF.Cos(s.Phase), c2 = MathF.Cos(s.Phase * 2 + .5f), lead = (fwd[1] - fwd[0]) * w;          // + when the left foot is in front
        float sway = -MathF.Cos(s.Phase - 1.9f) * .020f * w * (1 - run * .6f) + shift * .030f * idle, py = M.Lerp(.905f, .872f, run) + (MathF.Cos(s.Phase * 2 - 3.9f) * .014f * (1 - run) - MathF.Cos(s.Phase * 2 - 2.26f) * .036f * run) * w - .010f * idle * MathF.Abs(shift); var pel = new Vector3(sway, py + .02f, M.Lerp(0, -.02f, run));
        float yaw = -lead * .16f, roll = -MathF.Cos(s.Phase - 1.9f) * .045f * w + shift * .045f * idle - s.Turn * .05f; var P = Rz(roll) * Ry(yaw * (1 - air)); 
        const float L1 = HipY - KneeY, L2 = KneeY - AnkleY, Full = (L1 + L2) * .9965f;
        for (int k = 0; k < 2; k++) { var h = Vector3.Transform(new(k == 0 ? -HipX : HipX, HipY - .92f, 0), P); float dx = ankle[k].X - h.X - pel.X, dz = ankle[k].Z - h.Z - pel.Z, reach = MathF.Sqrt(MathF.Max(.01f, Full * Full - dx * dx - dz * dz)); pel.Y = MathF.Min(pel.Y, ankle[k].Y + reach - h.Y); }
        void Put(Span<Matrix4x4> o, B b, in Matrix4x4 r, Vector3 at) { var m = Matrix4x4.CreateTranslation(-Rest[(int)b]) * r; m.Translation += at; o[(int)b] = m; }
        Vector3 From(Matrix4x4 r, B a, B b) => Vector3.Transform(Rest[(int)b] - Rest[(int)a], r);
        Put(bones, B.Pelvis, P, pel);
        for (int k = 0; k < 2; k++)
        {
            var hip = pel + Vector3.Transform(new(k == 0 ? -HipX : HipX, HipY - .92f, 0), P); var d = ankle[k] - hip; float l = M.Clamp(d.Length(), .30f, L1 + L2 - .0005f); d = Vector3.Normalize(d); float a = (L1 * L1 - L2 * L2 + l * l) / (2 * l), h = MathF.Sqrt(MathF.Max(0, L1 * L1 - a * a)); var front = new Vector3((k == 0 ? -.10f : .10f) * (1 - run), 0, -1); front = Vector3.Normalize(front - d * Vector3.Dot(front, d)); var knee = hip + d * a + front * h; var end = hip + d * l; var side = Vector3.Normalize(Vector3.Cross(front, d)) * -1; if (side.X < 0) side = -side;
            B b = k == 0 ? B.LegL : B.LegR; Put(bones, b, Aim(knee - hip, side), hip); Put(bones, b + 1, Aim(end - knee, side), knee); Put(bones, b + 2, Rx(tilt[k]) * Ry((k == 0 ? .14f : -.14f) * (1 - run)), end);
        }
        float hunch = -M.Lerp(.025f, .20f, run) * w - .02f * idle - s.Lean * .22f + .10f * air, bob = MathF.Sin(s.Phase * 2 + .6f) * .018f * w; var spine = Rx(hunch * .5f + bob) * Rz(-roll * .7f - s.Turn * .06f) * Ry(-yaw * .6f); var sp = pel + From(P, B.Pelvis, B.Spine); Put(bones, B.Spine, spine, sp);
        var chest = Rx(hunch + bob - breath * .006f) * Rz(-roll * .9f - s.Turn * .09f) * Ry(lead * M.Lerp(.17f, .24f, run)); var cp = sp + From(spine, B.Spine, B.Chest); Put(bones, B.Chest, chest, cp);
        var neck = Rx(hunch * .55f + s.LookPitch * .35f) * Ry(lead * .05f - s.LookYaw * .4f); var np = cp + From(chest, B.Chest, B.Neck); Put(bones, B.Neck, neck, np); float nod = MathF.Sin(t * .53f) * .025f * idle; var head = Rx(hunch * .12f + s.LookPitch + bob * .3f + nod) * Rz(shift * .03f * idle + s.Turn * .04f) * Ry(-s.LookYaw + MathF.Sin(t * .31f) * .05f * idle); var hp = np + From(neck, B.Neck, B.Head); Put(bones, B.Head, head, hp);
        Put(bones, B.Hair, Rx(-M.Lerp(.05f, .42f, run) * w + MathF.Cos(s.Phase * 2) * M.Lerp(.03f, .10f, run) * w - .3f * air * s.Rise + MathF.Sin(t * .9f) * .012f) * Rz(c1 * .05f * w + s.Turn * .12f) * head, hp + From(head, B.Head, B.Hair));
        for (int k = 0; k < 2; k++)
        {
            float sd = k == 0 ? -1 : 1, sw = (k == 0 ? lead : -lead) / M.Lerp(.85f, .90f, run);          // each arm goes with the opposite foot
            float raise = M.Lerp(-sw * .46f + .06f, -sw * .95f - .28f, run) * w + .035f * idle + breath * .006f, bend = M.Lerp(.24f + MathF.Max(0, -sw) * .42f, 1.72f + -sw * .28f, run) * w + .20f * idle, away = M.Lerp(.085f, .16f, run) + .015f * breath * idle; raise = M.Lerp(raise, .55f, air); bend = M.Lerp(bend, .85f, air); away = M.Lerp(away, .75f, air);
            var ar = Rx(raise) * Rz(sd * away) * Rx(hunch * .5f) * Ry(lead * .12f); B b = k == 0 ? B.ArmL : B.ArmR; var shp = cp + From(chest, B.Chest, b) + new Vector3(0, breath * .0025f + MathF.Abs(sw) * .004f, 0); Put(bones, b, ar, shp); var fr = Rx(bend) * Ry(sd * M.Lerp(.15f, .55f, run)) * ar; var ep = shp + From(ar, b, b + 1); Put(bones, b + 1, fr, ep); var hr = Rx(.12f) * Rz(-sd * .06f) * fr; Put(bones, b + 2, hr, ep + From(fr, b + 1, b + 2));
        }
    }
}

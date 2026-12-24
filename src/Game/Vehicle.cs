using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Single-track tyre model on real terrain, tuned for quick, planted arcade handling, with sprung body motion and circle-based collision.
public sealed class Vehicle
{
    /// Same number on every computer in a shared game; -1 for traffic.
    public int Id = -1; public CarSpec S; public Vector3 Colour; public Vector2 Pos, Vel; public float Yaw, W, Steer, Y, Vy, Pitch, Roll, PitchV, RollV, Spin, Rpm = 850, Throttle, Slip; public int Gear = 1; public bool Braking, Reverse; public float ImpactOut; Vector2 lastVel;
    /// Drift is 0, or the way the nose points (+1 right) while the car is held in a slide. Boost fills by drifting. Hp runs from 100 to 0.
    public float Drift, DriftTime, DriftPts, Boost = .35f, Hp = 100, Landed, SlideAngle; public bool Boosting, Air, Wreck; float counter;
    /// Stage of each part fitted, or null for a standard car.
    public int[]? Kit; /// Which of each bit of styling, or null.
    public int[]? Look;
    /// How the body moves on its wheels, for show: leaning, nodding and squashing on springs that are a little too soft.
    public float LeanR, LeanP, Squash; float leanRV, leanPV, squashV; /// How far a bike is up on its back wheel, in radians.
    public float Rear, RearV;
    float Hold(Surf s, float wet) { float g = Grip(s, wet); return s is Surf.Grass or Surf.Wood or Surf.Field ? M.Lerp(g, .97f, S.Dirt) : g; }
    public Vehicle(CarSpec s, Vector2 p, float yaw, Vector3 c) { S = s; Pos = p; Yaw = yaw; Colour = c; }
    public Vector2 F => M.Fwd(Yaw); public Vector2 R => M.Right(Yaw); public float Forward => Vector2.Dot(Vel, F); public float Speed => Vel.Length();
    static readonly float[] Gears = [0, 3.6f, 2.05f, 1.36f, 1.0f, .8f];
    public static float Grip(Surf s, float wet) => s switch { Surf.Road => M.Lerp(1.0f, .84f, wet), Surf.Pave or Surf.Drive or Surf.Yard or Surf.Path => M.Lerp(.97f, .8f, wet), Surf.Water => .4f, _ => M.Lerp(.74f, .55f, wet) };

    public void Drive(Map map, float dt, float throttle, float steer, bool hand, float wet, bool boost = false)
    {
        Boosting = boost && Boost > 0 && throttle > 0; if (Boosting) Boost = MathF.Max(0, Boost - dt * .28f / S.Tank);
        if (Air) { Vel *= 1 - .05f * dt; W += (steer * 1.1f - W) * M.Damp(1.2f, dt); Yaw = M.Wrap(Yaw + W * dt); Pos += Vel * dt; Spin += (Forward + throttle * 6) * dt / S.WheelR; Slip = 0; Throttle = MathF.Abs(throttle); Rpm += (3500 + 2500 * Throttle - Rpm) * M.Damp(6, dt); Collide(map); Body(map, dt); return; }
        if (Drift == 0 && hand && MathF.Abs(steer) > .25f && Forward > 7 && S.Kind != CarKind.Bus) { Drift = MathF.Sign(steer); DriftTime = DriftPts = counter = 0; }
        if (Drift != 0 && Sliding(map, dt, throttle, steer, hand, wet)) return;
        const float g = 9.81f; float vf = Forward, vr = Vector2.Dot(Vel, R), av = MathF.Abs(vf); var surf = map.SurfaceAt(Pos); float mu = Hold(surf, wet) * S.Grip;
        float side = mu * 1.95f, maxSteer = MathF.Min(.64f, MathF.Atan(S.Base * side * g / MathF.Max(av * av, 1)) + .10f), want = steer * maxSteer; // full lock always asks for just about all the grip there is
        float rate = (MathF.Abs(want) < MathF.Abs(Steer) || want * Steer < 0 ? 7.5f : 5.5f) * M.Lerp(1, .55f, M.Smooth(8, 32, av)); Steer += M.Clamp(want - Steer, -dt * rate, dt * rate);
        // pedals: reverse engages from rest, otherwise "back" is the brake
        float drive = 0, brake = 0; Reverse = vf < -.3f || throttle < 0 && vf < .5f;
        if (throttle > 0) { if (vf < -.5f) brake = throttle; else drive = throttle; } else if (throttle < 0) { if (vf > .5f) brake = -throttle; else drive = throttle * .55f; }
        Throttle = MathF.Abs(drive); Braking = brake > .05f; float cap = Reverse ? 9 : S.Top;
        float force = (drive * 1.9f * MathF.Min(S.MaxForce, S.Power / MathF.Max(av, 1)) + (Boosting ? S.Mass * 5.5f : 0)) * (av < cap + (Boosting ? 12 : 0) ? 1 : 0), N = S.Mass * g, half = S.Base / 2;
        force = M.Clamp(force, -mu * N * .95f, mu * N * (Boosting ? 1.4f : .95f)); bool soft = surf is Surf.Grass or Surf.Wood or Surf.Field or Surf.Water;
        float resist = .42f * S.Wid * vf * av + N * (soft ? surf == Surf.Water ? .25f : .06f * (1 - .7f * S.Dirt) : .013f) * M.Clamp(vf * 2, -1, 1) + brake * mu * N * 1.2f * M.Clamp(vf * 1.5f, -1, 1) + (hand ? mu * N * .42f * M.Clamp(vf * 1.5f, -1, 1) : 0) + (drive == 0 ? N * .05f * M.Clamp(vf, -1, 1) : 0);
        var grad = map.Gradient(Pos); var slope = -grad * g; float ax = (force - resist) / S.Mass + Vector2.Dot(slope, F), ay = Vector2.Dot(slope, R) * .4f;
        // lateral tyre forces
        float C = 16, cap2 = side * g, sa = MathF.Max(av, 1.2f), sf = MathF.Atan2(vr + W * half, sa) - Steer * MathF.Sign(vf == 0 ? 1 : vf), sr = MathF.Atan2(vr - W * half, sa);
        float Tyre(float slip, float lim) => -lim * MathF.Sin(1.12f * MathF.Atan(C * slip * 1.05f)) ; float ff = Tyre(sf, cap2 * .5f), fr = Tyre(sr, cap2 * .54f * (hand ? .34f : 1));
        float k = M.Smooth(2, 5.5f, av); float w2 = W + (ff - fr) * half / (S.Len * S.Len * .095f) * dt; w2 *= MathF.Exp(-(hand ? .6f : 2.2f) * dt); float vr2 = vr + (ff * MathF.Cos(Steer) + fr + ay) * dt; float vf2 = vf + (ax - k * ff * MathF.Sin(Steer) * MathF.Sign(vf)) * dt; // k blends to pure rolling at walking pace
        float kw = vf * MathF.Tan(Steer) / S.Base, kv = kw * half; W = M.Lerp(kw, w2, k); vr = M.Lerp(M.Lerp(vr2, kv, M.Damp(14, dt)), vr2, k);
        if (drive == 0 && MathF.Abs(vf2) < .35f && (MathF.Abs(vf) < .35f || vf * vf2 < 0)) { vf2 = 0; if (MathF.Abs(vr) < .3f) vr = 0; W = 0; }
        Slip = M.Smooth(.10f, .32f, MathF.Max(MathF.Abs(sf), MathF.Abs(sr))) * k; if (soft) Slip *= .15f; if (hand && av > 4) Slip = MathF.Max(Slip, .6f); if (brake > .9f && av > 7) Slip = MathF.Max(Slip, .35f);
        Vel = F * vf2 + R * vr; Yaw = M.Wrap(Yaw + W * dt); Pos += Vel * dt; Spin += vf2 * dt / S.WheelR;
        Gearbox(av, dt); Collide(map); Body(map, dt);
    }
    /// For sound and the dial.
    void Gearbox(float av, float dt)
    {
        float ratio = 4.1f / S.WheelR * 60 / M.Tau; if (Reverse) Gear = 1; float R1(int q) => av * Gears[q] * ratio; float up = S.Kind == CarKind.Bus ? 2300 : 3400 + 2300 * Throttle; if (!Reverse) { if (Gear < 5 && R1(Gear) > up) Gear++; else if (Gear > 1 && R1(Gear) < up * .42f) Gear--; }
        float target = MathF.Max(R1(Gear), 850 + Throttle * 1300 * (1 - M.Smooth(0, 5, av))); Rpm += (MathF.Min(target, 6600) - Rpm) * M.Damp(9, dt);
    }
    /// A held drift. The steering sets the angle of the slide, the angle sets how tightly it turns, and letting go straightens it up.
    bool Sliding(Map map, float dt, float throttle, float steer, bool hand, float wet)
    {
        const float g = 9.81f; float v = Speed, course = M.Yaw(Vel), beta = M.Wrap(Yaw - course) * Drift, into = steer * Drift; if (v < 4.5f || beta > 1.35f || beta < -.6f) { Drift = 0; return false; }
        float want = into > .1f ? M.Lerp(.30f, hand ? .86f : .72f, into) : hand ? .34f : into < -.1f ? M.Lerp(.05f, -.25f, -into) : .06f; if (throttle < 0) want *= .7f; float rate = want > beta ? 3.0f : into < -.1f ? 2.3f : 1.7f; beta += M.Clamp(want - beta, -rate * dt, rate * dt) * M.Clamp(MathF.Abs(want - beta) * 6 + .15f, 0, 1);
        DriftTime += dt; SlideAngle = beta; counter = into < -.5f ? counter + dt : 0;
        if (beta < .12f && !(hand && into > .25f) && DriftTime > .25f)
        { // out of it: a shove for a long one, or straight into the next bend if the wheel is held the other way
            if (counter > .42f && v > 10 && throttle > 0) { Drift = -Drift; counter = 0; beta = -beta; } else if (counter > 0 && v > 10 && throttle > 0 && beta > -.3f) { } else { if (DriftTime > .8f && throttle > 0) Vel += F * MathF.Min(DriftTime * 1.5f, 4.5f); Drift = 0; return false; }
        }
        var surf = map.SurfaceAt(Pos); float mu = Hold(surf, wet) * S.Grip, a = mu * g * M.Lerp(.25f, 2.15f, M.Smooth(-.05f, .72f, beta)) * M.Lerp(.85f, 1.12f, (into + 1) / 2), turn = MathF.Min(a / v, 2.3f);
        float pull = throttle > 0 ? throttle * 1.75f * MathF.Min(S.MaxForce, S.Power / MathF.Max(v, 1)) / S.Mass : throttle < 0 ? throttle * 7 : -1.6f; if (Boosting) pull += 6; float drag = .42f * S.Wid * v * v / S.Mass + g * mu * .42f * MathF.Sin(MathF.Abs(beta)) + (hand ? 2.2f : 0) + (surf is Surf.Grass or Surf.Wood or Surf.Field ? 1.5f * (1 - S.Dirt) : surf == Surf.Water ? 4 : 0); if (v > S.Top + (Boosting ? 10 : 0)) pull = MathF.Min(pull, 0);
        course += Drift * turn * dt; v = MathF.Max(0, v + (pull - drag + Vector2.Dot(-map.Gradient(Pos) * g, M.Fwd(course))) * dt); float yaw = M.Wrap(course + beta * Drift); W = M.Clamp(M.Wrap(yaw - Yaw) / dt, -4, 4); Yaw = yaw; Vel = M.Fwd(course) * v; Pos += Vel * dt;
        Boost = MathF.Min(1, Boost + dt * .12f * MathF.Sqrt(S.Tank) * M.Clamp(beta / .5f, 0, 1.4f) * M.Clamp(v / 14, .5f, 1.6f)); DriftPts += v * MathF.Max(beta, 0) * dt * 12; Steer += (M.Clamp(-beta * .8f * Drift + steer * .15f, -.6f, .6f) - Steer) * M.Damp(14, dt); Slip = M.Clamp(.62f + beta * .5f, 0, 1); Throttle = MathF.Max(throttle, 0); Braking = throttle < 0; Reverse = false; Spin += (hand ? v * .2f : v * 1.35f) * dt / S.WheelR;
        Gearbox(v * (1 + beta * .5f), dt); Collide(map); Body(map, dt); return true;
    }
    /// Coasting body with locked wheels: parked cars that were hit, or traffic after a shunt.
    public void Slide(Map map, float dt)
    { float v = Speed, d = 6.5f * dt; Vel = v <= d ? Vector2.Zero : Vel * (1 - d / v); W *= MathF.Exp(-3 * dt); if (v < .1f) W = 0; Pos += Vel * dt; Yaw = M.Wrap(Yaw + W * dt); Collide(map); Body(map, dt); }
    public void Body(Map map, float dt)
    {
        float hb = S.Base / 2, ht = S.Wid / 2 - .1f; float fl = map.Ground(Pos + F * hb - R * ht), fr = map.Ground(Pos + F * hb + R * ht), rl = map.Ground(Pos - F * hb - R * ht), rr = map.Ground(Pos - F * hb + R * ht);
        float ty = (fl + fr + rl + rr) / 4; if (Y == 0 || MathF.Abs(Y - ty) > 9) { Snap(map); return; } var acc = (Vel - lastVel) / MathF.Max(dt, 1e-4f); lastVel = Vel; float af = M.Clamp(Vector2.Dot(acc, F), -11, 11), ar = M.Clamp(Vector2.Dot(acc, R), -11, 11);
        leanRV += (((S.Bike ? -MathF.Atan(ar * .078f) : ar * (Drift != 0 ? .0125f : .0085f)) - LeanR) * 130 - leanRV * 9) * dt; LeanR += leanRV * dt; leanPV += ((af * .0078f - LeanP) * 130 - leanPV * 9) * dt; LeanP += leanPV * dt; squashV += (-Squash * 240 - squashV * 11) * dt; Squash = M.Clamp(Squash + squashV * dt, -.16f, .22f);
        float tp = MathF.Atan2((fl + fr - rl - rr) / 2, S.Base) + af * .0048f, tr = MathF.Atan2((fr + rr - fl - rl) / 2, 2 * ht) + ar * (Drift != 0 ? .0085f : .0052f); float gv = Vector2.Dot(map.Gradient(Pos), Vel); // the springs can push the body up but never pull it down, so a quick car leaves the ground over a crest
        Vy += MathF.Max((ty - Y) * 190 - (Vy - gv) * 19, -14) * dt; Y += Vy * dt; if (Y < ty - .09f) { Y = ty - .09f; Vy = MathF.Max(Vy, gv); }
        bool air = Y > ty + .17f; if (Air && !air) { Landed = MathF.Max(Landed, gv - Vy); squashV += M.Clamp((gv - Vy) * .55f, 0, 3.5f); } if (air && !Air) squashV -= 1.1f; Air = air; if (Air) { PitchV += ((M.Clamp(Vy * .03f, -.25f, .25f) - Pitch) * 6 - PitchV * 3) * dt; Pitch += PitchV * dt; RollV *= MathF.Exp(-2 * dt); Roll += RollV * dt; return; } PitchV += ((tp - Pitch) * 150 - PitchV * 16) * dt; Pitch += PitchV * dt; RollV += ((tr - Roll) * 150 - RollV * 15) * dt; Roll += RollV * dt;
    }
    public void Snap(Map map) { float hb = S.Base / 2, ht = S.Wid / 2 - .1f; float a = map.Ground(Pos + F * hb - R * ht), b = map.Ground(Pos + F * hb + R * ht), c = map.Ground(Pos - F * hb - R * ht), d = map.Ground(Pos - F * hb + R * ht); Y = (a + b + c + d) / 4; Pitch = MathF.Atan2((a + b - c - d) / 2, S.Base); Roll = MathF.Atan2((b + d - a - c) / 2, 2 * ht); Vy = PitchV = RollV = LeanR = LeanP = Squash = leanRV = leanPV = squashV = 0; lastVel = Vel; Air = false; }
    public int Circles => S.Kind == CarKind.Bus ? 6 : 3; public float Rad => S.Wid / 2 - .02f; public Vector2 Circle(int i) => Pos + F * ((S.Len / 2 - Rad) * (1 - 2f * i / (Circles - 1)));
    void Hit(Vector2 at, Vector2 n, float restitution)
    { // impulse against something immovable
        var r = at - Pos; var vp = Vel + new Vector2(-r.Y, r.X) * W; float vn = Vector2.Dot(vp, n); if (vn >= 0) return; float I = S.Len * S.Len * .115f, rn = M.Cross(r, n), j = -(1 + restitution) * vn / (1 + rn * rn / I); var t = new Vector2(-n.Y, n.X); float vt = Vector2.Dot(vp, t), jt = M.Clamp(-vt * .5f, -j * .16f, j * .16f); var J = n * j + t * jt; Vel += J; W += M.Cross(r, J) / I * .6f; if (Drift != 0 && vn < -3) Drift = 0; ImpactOut = MathF.Max(ImpactOut, -vn);
    }
    public void Collide(Map map) { map.Crash(this); for (int i = 0; i < Circles; i++) { var c = Circle(i); var p = map.Push(c, Rad, .05f); if (p == Vector2.Zero) continue; Pos += p; float l = p.Length(); Hit(c - p / l * Rad, p / l, .15f); } }
    public static float Collide(Vehicle a, Vehicle b)
    {
        if (Vector2.DistanceSquared(a.Pos, b.Pos) > MathF.Pow((a.S.Len + b.S.Len) / 2 + .5f, 2)) return 0; float best = 0; Vector2 n = default, at = default; float rr = a.Rad + b.Rad;
        for (int i = 0; i < a.Circles; i++) for (int k = 0; k < b.Circles; k++) { var ca = a.Circle(i); var d = b.Circle(k) - ca; float l = d.Length(); if (rr - l > best && l > .001f) { best = rr - l; n = d / l; at = ca + n * a.Rad; } }
        if (best <= 0) return 0; float ma = 1 / a.S.Mass, mb = 1 / b.S.Mass, ms = ma + mb; a.Pos -= n * best * ma / ms; b.Pos += n * best * mb / ms; var ra = at - a.Pos; var rb = at - b.Pos; Vector2 V(Vehicle v, Vector2 r) => v.Vel + new Vector2(-r.Y, r.X) * v.W;
        float vn = Vector2.Dot(V(b, rb) - V(a, ra), n); if (vn >= 0) return .01f; float ia = a.S.Mass * a.S.Len * a.S.Len * .115f, ib = b.S.Mass * b.S.Len * b.S.Len * .115f, xa = M.Cross(ra, n), xb = M.Cross(rb, n), j = -1.15f * vn / (ms + xa * xa / ia + xb * xb / ib); a.Vel -= n * j * ma; b.Vel += n * j * mb; a.W -= xa * j / ia; b.W += xb * j / ib; return -vn;
    }
    public Matrix4x4 Matrix => (Rear > 0 ? Matrix4x4.CreateTranslation(0, 0, -S.Base / 2) * Matrix4x4.CreateRotationX(Rear) * Matrix4x4.CreateTranslation(0, 0, S.Base / 2) : Matrix4x4.Identity) * Matrix4x4.CreateRotationZ(Roll) * Matrix4x4.CreateRotationX(Pitch) * Matrix4x4.CreateRotationY(-Yaw) * Matrix4x4.CreateTranslation(Pos.X, Y, Pos.Y);
}

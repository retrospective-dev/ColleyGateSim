using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

public enum Gun { Fists, Pistol, Shotgun, Smg }
public sealed record GunSpec(string Name, float Gap, int Pellets, float Spread, float Harm, float Range, int Pack, bool Auto);
public enum FxKind { Tracer, Spark, Boom, Pow, Smoke, Cash, Flash }
/// Something for the screen to show. The simulation runs perfectly well without anyone looking at these.
public readonly record struct Fx(FxKind Kind, Vector3 At, Vector3 To = default, float Size = 1, string Text = "");
public sealed class Pickup { public Vector2 At; public int Kind; public float Gone; public static readonly string[] Names = ["First aid", "Shotgun shells", "SMG rounds", "Cash"]; }

/// Guns, fists, damage and explosions.
public sealed partial class Sim
{
    public static readonly GunSpec[] Guns = [new("Fists", .42f, 0, 0, 0, 1.7f, 0, false), new("Pistol", .24f, 1, .008f, 11, 90, 0, false), new("Shotgun", .85f, 9, .055f, 7, 38, 12, false), new("SMG", .085f, 1, .026f, 7, 75, 60, true)];
    public Gun Held; public readonly int[] Ammo = [0, 0, 24, 120]; public float Hp = 100, Hurt, Cool, Recoil, Punch, OutT, BustedT; public bool Aiming; public int Cash; public readonly List<Fx> Fxs = new(); public readonly List<Pickup> Pickups = new(); public readonly List<(Vehicle v, float t)> Wrecks = new(); readonly List<(Vehicle v, float t)> fuses = new(); readonly Random rnd = new(9); Vector2[] schools = [];
    public void Show(FxKind k, Vector3 at, Vector3 to = default, float size = 1, string text = "") { if (Fxs.Count < 400) Fxs.Add(new(k, at, to, size, text)); }
    public bool Playing => Online == null; public bool Frozen => OutT > 0 || BustedT > 0;
    void PlaceTown()
    {
        schools = Map.J.buildings.Where(b => b.Signs.Any(g => g.name.Contains("School") || g.name.Contains("Nursery"))).Select(b => { var c = Vector2.Zero; foreach (var p in b.p) c += Map.V(p); return c / b.p.Length; }).ToArray();
        var r = new Random(21); for (int t = 0; t < 4000 && Pickups.Count < 34; t++) { var e = Map.Edges[r.Next(Map.Edges.Length)]; if (e.v <= 0 || e.Len < 20) continue; var c = new Path(e.Pts).Pos(e.Len * (float)r.NextDouble(), out var d); var p = c - M.RightOf(d) * (e.w / 2 + e.v * .5f); if (Map.Push(p, .5f) != Vector2.Zero || Map.SurfaceAt(p) == Surf.Road || NearSchool(p, 110) || Pickups.Any(q => Vector2.Distance(q.At, p) < 130)) continue; Pickups.Add(new() { At = p, Kind = Pickups.Count % 4 }); }
    }
    public bool NearSchool(Vector2 p, float r = 75) => schools.Any(s => Vector2.DistanceSquared(s, p) < r * r);
    Vector3 LookDir => new(M.Fwd(LookYaw).X * MathF.Cos(LookPitch), MathF.Sin(LookPitch), M.Fwd(LookYaw).Y * MathF.Cos(LookPitch));
    /// Where the camera is, near enough, so that shots go where the crosshair points.
    public Vector3 Eye; bool wasFiring;
    void Fight(float dt, Controls c)
    {
        Cool -= dt; Recoil *= MathF.Exp(-9 * dt); Punch = MathF.Max(0, Punch - dt * 3.2f); Hurt = MathF.Max(0, Hurt - dt); if (Hurt <= 0 && Hp > 0) Hp = MathF.Min(100, Hp + 7 * dt); if (!Playing || Inside || Frozen) { Aiming = false; wasFiring = c.Fire; if (Inside && c.Fire && Held != Gun.Fists && ToastT <= 0) Say("Not in here"); return; }
        if (c.Slot > 0) { Held = (Gun)(c.Slot - 1); Audio.Click(); } if (c.Cycle != 0) { Held = (Gun)(((int)Held + c.Cycle + Guns.Length) % Guns.Length); Audio.Click(); } if (Car != null && Held == Gun.Shotgun) Held = c.Cycle < 0 ? Gun.Pistol : Gun.Smg; var g = Guns[(int)Held]; Aiming = Car == null && Held != Gun.Fists && (c.Aim || Recoil > .05f || c.Fire);
        bool go = c.Fire && (g.Auto || !wasFiring) && Cool <= 0; wasFiring = c.Fire; if (!go) return;
        if (Held == Gun.Fists) { if (Car != null || dazed > 0 || DodgeT > 0) return; Guarding = false; Cool = g.Gap; Punch = 1; Swing(g.Range); return; }
        if (NearSchool(Focus)) { Say("Not near a school"); return; } if (Held != Gun.Pistol && Ammo[(int)Held] <= 0) { Say($"Out of {(Held == Gun.Smg ? "rounds" : "shells")}"); Audio.Click(); Cool = .3f; return; }
        if (Held != Gun.Pistol) Ammo[(int)Held]--; Cool = g.Gap; Recoil = 1; var dir = LookDir; var right = new Vector3(-dir.Z, 0, dir.X); right = Vector3.Normalize(right); var up = Vector3.Cross(right, dir); var muzzle = Car != null ? new Vector3(Pos.X, Y + 1.15f, Pos.Y) + dir * 1.3f : new Vector3(Pos.X, Y + 1.36f, Pos.Y) + right * .24f + dir * .75f; var from = Eye == default ? muzzle : Eye; float skip = MathF.Max(0, Vector3.Dot(muzzle - from, dir));
        for (int i = 0; i < g.Pellets; i++) { float a = (float)rnd.NextDouble() * M.Tau, q = MathF.Sqrt((float)rnd.NextDouble()) * g.Spread * (c.Aim ? .6f : 1); var d = Vector3.Normalize(dir + right * MathF.Cos(a) * q + up * MathF.Sin(a) * q); Shoot(from + d * skip, d, g.Range, g.Harm, muzzle, true); }
        Show(FxKind.Flash, muzzle, default, Held == Gun.Shotgun ? 1.6f : 1); Audio.Shot(Held == Gun.Shotgun ? 1 : Held == Gun.Smg ? .45f : .7f); LookPitch = M.Clamp(LookPitch + (Held == Gun.Shotgun ? .03f : .006f), -1.25f, 1.2f); Shake = MathF.Max(Shake, Held == Gun.Shotgun ? .12f : .03f);
        People.Scare(Pos, 45); foreach (var t in Traffic.Cars) if (Vector2.DistanceSquared(t.V.Pos, Pos) < 1600) t.Scared = 6; Offend(.035f * (g.Auto ? .35f : 1));
    }
    void Swing(float reach)
    {
        var f = M.Fwd(Yaw); Audio.Step(); if (Punched(f, reach)) return; foreach (var p in Everyone().ToArray()) { var d = p.Pos - Pos; if (p.Down > 0 || HeavyOf(p) != null || d.Length() > reach || Vector2.Dot(M.Norm(d), f) < .4f) continue; var k = M.Norm(d) * 5; People.Knock(p, new(k.X, 3.2f, k.Y), 2.6f); Show(FxKind.Pow, On(p.Pos, 1.7f), default, 1, Words[rnd.Next(Words.Length)]); Audio.Thud(.35f); Offend(Minded(p, .35f, .14f)); People.Scare(Pos, 16); return; }
        if (KickJunk(f, reach) || PunchBoard(f, reach)) return;
        foreach (var v in Cars(Pos, 6)) if (Vector2.Distance(v.Pos + v.F * M.Clamp(Vector2.Dot(Pos - v.Pos, v.F), -v.S.Len / 2, v.S.Len / 2), Pos) < 1.9f && Vector2.Dot(M.Norm(v.Pos - Pos), f) > 0) { Audio.Thud(.3f); Show(FxKind.Spark, On(Pos + f * .9f, 1), new(-f.X, .5f, -f.Y)); return; }
    }
    static readonly string[] Words = ["POW!", "WHACK!", "BIFF!", "OOF!", "THWACK!", "BOSH!"]; public Vector3 On(Vector2 p, float up) => new(p.X, Map.Ground(p) + up, p.Y);
    IEnumerable<People.Ped> Everyone() => People.All.Concat(Police.Officers.Select(o => o.P)).Concat(Heavies.Select(h => h.P)).Concat(Job?.Run is { } rn ? [rn.P] : []).Concat(Folk_.Select(f => f.P));
    /// Every car that could be hit, except the player's own.
    IEnumerable<Vehicle> Cars(Vector2 at, float r) { foreach (var t in Traffic.Cars) if (Vector2.DistanceSquared(t.V.Pos, at) < (r + 6) * (r + 6)) yield return t.V; foreach (var v in Hunters()) if (Vector2.DistanceSquared(v.Pos, at) < (r + 6) * (r + 6)) yield return v; foreach (var v in ParkedNear(at, r)) yield return v; }
    IEnumerable<Vehicle> Hunters() { foreach (var c in Police.Cars) yield return c.V; if (Race != null) foreach (var q in Race.Rivals) yield return q.V; if (Quarry is { } j) yield return j; foreach (var w in Wheelmen) yield return w.V; }
    static float HitCar(Vehicle v, Vector3 o, Vector3 d, float best)
    { float top = v.S.Tall; for (int i = 0; i < v.Circles; i++) { var c = v.Circle(i); var rel = new Vector2(c.X - o.X, c.Y - o.Z); var dd = new Vector2(d.X, d.Z); float l2 = dd.LengthSquared(); if (l2 < 1e-6f) continue; float t = Vector2.Dot(rel, dd) / l2, off = (rel - dd * t).LengthSquared(), R = v.Rad + .05f; if (off > R * R) continue; t -= MathF.Sqrt((R * R - off) / l2); if (t > 0 && t < best) { float y = o.Y + d.Y * t; if (y > v.Y - .1f && y < v.Y + top) best = t; } } return best; }
    static float HitPed(People.Ped p, float ground, Vector3 o, Vector3 d, float best)
    { if (p.Down > 0) return best; var rel = new Vector2(p.Pos.X - o.X, p.Pos.Y - o.Z); var dd = new Vector2(d.X, d.Z); float l2 = MathF.Max(dd.LengthSquared(), 1e-6f), t = Vector2.Dot(rel, dd) / l2; if (t <= 0 || t >= best || (rel - dd * t).Length() > .36f) return best; float y = o.Y + d.Y * t; return y > ground && y < ground + 1.85f ? t : best; }
    /// One bullet: stops at the first thing in its way. Returns what it reached.
    public object? Shoot(Vector3 o, Vector3 d, float range, float harm, Vector3 muzzle, bool mine)
    {
        float best = Map.Ray(o, d, range); object? what = best < range - .01f ? Map : null; foreach (var v in Cars(new(o.X, o.Z), range)) { float t = HitCar(v, o, d, best); if (t < best) { best = t; what = v; } }
        if (mine) foreach (var p in Everyone()) { float t = HitPed(p, Map.Ground(p.Pos), o, d, best); if (t < best) { best = t; what = p; } }
        var at = o + d * best; Show(FxKind.Tracer, muzzle, at); if (what is Vehicle q) { Show(FxKind.Spark, at, -d); Damage(q, harm); Audio.Ping(); foreach (var t in Traffic.Cars) if (t.V == q) t.Scared = 8; if (mine) Offend(Police.Cars.Any(z => z.V == q) ? .07f : .03f); }
        else if (what is People.Ped p) { var k = new Vector2(d.X, d.Z) * (3 + harm * .28f); if (HeavyOf(p) is { } hv) { Wallop(hv, harm * 1.15f, M.Norm(k), harm < 9 && muzzle != default && Held == Gun.Shotgun && best < 9); return what; } People.Knock(p, new(k.X, 3.4f, k.Y), 4); Modules.Raise(new PersonHit(p, false)); Show(FxKind.Pow, at + Vector3.UnitY * .4f, default, 1, Words[rnd.Next(Words.Length)]); Offend(Minded(p, .35f, .20f)); if (rnd.Next(2) == 0) Coins(p.Pos, 5 + rnd.Next(12)); }
        else if (what != null) Show(FxKind.Spark, at, -d, .6f); return what;
    }
    public void Coins(Vector2 at, int n) { Cash += n; Show(FxKind.Cash, On(at, 1.2f), default, 1, $"+£{n}"); Audio.Coin(); }
    public void Damage(Vehicle v, float n) { if (v.Wreck || v.Hp <= 0) return; float was = v.Hp; v.Hp -= n / (v.S.Mass / 1200) / v.S.Tough; Shed(v, was); if (v.Hp <= 0) { v.Hp = 0; fuses.Add((v, v == Car ? 3.2f : 1.4f)); if (v == Car) Say("Get out, it's going to blow!"); } }
    public void Harm(float n) { if (Frozen || !Playing || Filming) return; Hp -= n; Hurt = 5; Shake = MathF.Max(Shake, .1f); if (Hp > 0) return; Hp = 0; OutT = 3; Police.Clear(); Heat = 0; Wanted = false; if (Race != null) EndRace(); int bill = Math.Min(Cash, Cash / 10 + 20); Cash -= bill; Fine = bill; }
    public int Fine;
    /// A car goes up, and takes the neighbourhood with it.
    public void Explode(Vehicle v)
    {
        if (v.Wreck) return; Modules.Raise(new CarDestroyed(v)); v.Wreck = true; v.Hp = 0; v.Colour = new(.05f, .045f, .045f); var at = v.Pos; Show(FxKind.Boom, new(at.X, v.Y + .7f, at.Y), default, v.S.Kind == CarKind.Bus ? 1.8f : 1); Show(FxKind.Pow, new(at.X, v.Y + 2.6f, at.Y), default, 2, "BOOM!"); Audio.Boom(M.Clamp(1.2f - Vector2.Distance(at, Focus) / 160, .1f, 1)); Shake = MathF.Max(Shake, M.Clamp(.6f - Vector2.Distance(at, Focus) / 70, 0, .5f));
        Lost(v); bool aboard = v == Car; if (aboard) { Car = null; Pos = at + v.R * (v.S.Wid / 2 + .6f); Pos += Map.Push(Pos, .35f); Y = Map.Ground(Pos); Vy = 4; Grounded = false; Vel = v.R * 5; }
        foreach (var t in Traffic.Cars.ToArray()) if (t.V == v) Traffic.Take(t); Police.Cars.RemoveAll(c => c.V == v); if (Race != null) foreach (var q in Race.Rivals) if (q.V == v) q.Out = true; if (!Parked.Contains(v)) Park(v); v.Vel += new Vector2((float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f) * 3; v.W += (float)rnd.NextDouble() * 3 - 1.5f; if (!loose.Contains(v)) loose.Add(v); Wrecks.Add((v, 30));
        foreach (var o in Cars(at, 10).Append(Car!).ToArray()) { if (o == null || o == v) continue; var d = o.Pos - at; float l = d.Length(), k = 1 - l / 11; if (k <= 0) continue; foreach (var t in Traffic.Cars) if (t.V == o) t.Stun = MathF.Max(t.Stun, 2.5f); o.Vel += M.Norm(d) * k * 9 * MathF.Min(1, 1300 / o.S.Mass); o.W += (float)(rnd.NextDouble() - .5) * 4 * k; Damage(o, 55 * k); if (Parked.Contains(o) && !loose.Contains(o)) loose.Add(o); }
        foreach (var p in Everyone()) { var d = p.Pos - at; float k = 1 - d.Length() / 9; if (k <= 0) continue; var u = M.Norm(d) * (3 + 8 * k); People.Knock(p, new(u.X, 4 + 4 * k, u.Y), 4); } People.Scare(at, 60, 10); if (Car == null) { float k = 1 - Vector2.Distance(Pos, at) / 9; if (aboard) Harm(60); else if (k > 0) { Harm(75 * k); Vel += M.Norm(Pos - at) * 9 * k; Vy = 4 * k; Grounded = false; } } Offend(.25f);
    }
    void Upkeep(float dt)
    {
        for (int i = fuses.Count - 1; i >= 0; i--) { var (v, t) = fuses[i]; t -= dt; if (v.Wreck) fuses.RemoveAt(i); else if (t <= 0) { fuses.RemoveAt(i); Explode(v); } else fuses[i] = (v, t); }
        for (int i = Wrecks.Count - 1; i >= 0; i--) { var (v, t) = Wrecks[i]; t -= dt; if (t <= 0 && Vector2.Distance(v.Pos, Focus) > 25 || t < -60) { Unpark(v); loose.Remove(v); Wrecks.RemoveAt(i); } else Wrecks[i] = (v, t); }
        foreach (var q in Pickups) { if (q.Gone > 0) { q.Gone -= dt; continue; } if (!Playing || Inside || Vector2.DistanceSquared(q.At, Focus) > (Car != null ? 7 : 1.7f)) continue; q.Gone = 90; Audio.Coin(); switch (q.Kind) { case 0: Hp = 100; if (Car != null) { Car.Hp = 100; Say("Car patched up"); } else Say("Patched up"); break; case 1: Ammo[2] = Math.Min(99, Ammo[2] + Guns[2].Pack); Say($"+{Guns[2].Pack} shotgun shells"); break; case 2: Ammo[3] = Math.Min(480, Ammo[3] + Guns[3].Pack); Say($"+{Guns[3].Pack} SMG rounds"); break; default: Coins(q.At, 40); break; } }
        if (BustedT > 0) { BustedT -= dt; if (BustedT <= 0) { Police.Clear(); Hp = 100; } } if (OutT > 0) { OutT -= dt; if (OutT <= 0) { Leave(); if (Car != null) { var v = Car; v.Vel = default; Car = null; Park(v); } Pos = WakeAt; Vel = default; Y = Map.Ground(Pos); Hp = 100; } }
    }
    /// Runs down anyone in front of a moving car. Returns how many.
    int RunOver(Vehicle v, bool mine)
    {
        float sp = v.Speed; if (sp < 3.8f) return 0; int n = 0; foreach (var p in Everyone()) { if (p.Down > 0 || Vector2.DistanceSquared(p.Pos, v.Pos) > 49) continue; for (int i = 0; i < v.Circles; i++) if (Vector2.Distance(v.Circle(i), p.Pos) < v.Rad + .28f) { var side = M.Norm(p.Pos - v.Pos); var k = v.Vel * .75f + side * 2.5f; People.Knock(p, new(k.X, 3 + MathF.Min(sp * .22f, 5), k.Y), 3.4f); if (mine) { n++; Modules.Raise(new PersonHit(p, true)); Audio.Thud(.4f); Show(FxKind.Pow, On(p.Pos, 1.8f), default, 1.1f, Words[rnd.Next(Words.Length)]); Offend(Minded(p, .3f, .16f)); People.Scare(p.Pos, 25); } break; } } return n;
    }
}

using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Lad: fists. Bat: longer reach, hits harder. Hard: big, slow, cannot be blocked for free or knocked about. Thrower: keeps away and lobs bottles.
public enum Sort_ { Lad, Bat, Hard, Thrower }
public struct Bottle { public Vector3 At, Vel; public float T; }

/// Fighting on foot. Everyone winds up before they swing, so everything can be blocked, parried or dodged.
public sealed partial class Sim
{
    /// 0 gentle, 1 normal, 2 hard.
    public int Tough = 1; public bool Guarding; public float GuardT, DodgeT, DodgeCool; public int Combo; float comboT, dazed; public readonly List<Bottle> Bottles = new();
    float Hurts => Tough switch { 0 => .45f, 1 => .72f, _ => 1.15f }; int Pack => Tough switch { 0 => 1, 1 => 2, _ => 3 }; float Warn => Tough switch { 0 => .75f, 1 => .55f, _ => .42f };
    static (float life, float hit, float reach, float wind, float rest, float pace) Of(Sort_ k) => k switch { Sort_.Bat => (38, 15, 1.75f, 1.15f, 1.5f, 4.3f), Sort_.Hard => (100, 24, 1.55f, 1.6f, 1.9f, 3.5f), Sort_.Thrower => (20, 9, 13, 1.1f, 2.2f, 4.4f), _ => (38, 10, 1.25f, 1, 1.05f, 4.9f) };
    public static Sort_ Letter(char c) => c switch { 'B' => Sort_.Bat, 'H' => Sort_.Hard, 'T' => Sort_.Thrower, _ => Sort_.Lad };
    Heavy? HeavyOf(People.Ped p) => p.Grubb ? Heavies.Find(h => h.P == p) : null;

    /// Once a frame, before anybody moves.
    void Stance(float dt, ref Controls c)
    {
        dazed = MathF.Max(0, dazed - dt); DodgeT = MathF.Max(0, DodgeT - dt); DodgeCool = MathF.Max(0, DodgeCool - dt); if ((comboT -= dt) <= 0) Combo = 0; bool up = Playing && Car == null && !Inside && !Frozen && Held == Gun.Fists && c.Aim && dazed <= 0; GuardT = up ? GuardT + dt : 0; Guarding = up;
        if (up && c.Jump) { c.Jump = false; if (DodgeCool <= 0) { var w = c.Move == default ? -M.Fwd(LookYaw) : M.Norm(M.Fwd(LookYaw) * c.Move.Y + M.RightOf(M.Fwd(LookYaw)) * c.Move.X); DodgeT = .34f; DodgeCool = .75f; dodge = w; Audio.Step(); } }
        if (DodgeT > 0) { Pos += dodge * 8.5f * dt; Pos += Map.Push(Pos, .35f); c.Move = default; } else if (Guarding) { c.Move *= .45f; c.Run = false; if (Heavies.Any(h => h.Cross && !h.Out)) Yaw = LookYaw; } if (dazed > 0) c.Move *= .2f;
    }
    Vector2 dodge;

    /// Something swung at the player has arrived. False if it missed or was turned aside.
    bool Struck(Heavy? by, float n, Vector2 from, bool thrown)
    {
        n *= Hurts; if (DodgeT > 0) { Tally("Dodged", 1); return false; } bool facing = Vector2.Dot(M.Norm(from - Pos), M.Fwd(Guarding ? LookYaw : Yaw)) > -.1f;
        if (Guarding && facing)
        {
            if (GuardT < .24f) { Tally("Parried", 1); Show(FxKind.Pow, On(Pos, 2), default, 1.1f, "PARRY!"); Audio.Ping(); if (by != null) { by.Stun = by.Kind == Sort_.Hard ? 1.1f : 1.6f; by.Open = by.Stun; } return false; }
            Audio.Thud(.15f); Harm(n * (by?.Kind == Sort_.Hard ? .55f : .18f)); Show(FxKind.Spark, On(Pos, 1.3f), new(0, 1, 0)); if (by?.Kind == Sort_.Hard) { Vel += M.Norm(Pos - from) * 4; dazed = .35f; } return false;
        }
        Harm(n); Combo = 0; Audio.Thud(.4f); Show(FxKind.Pow, On(Pos, 1.8f), default, .8f, thrown ? "CLINK!" : Words[rnd.Next(Words.Length)]); Vel += M.Norm(Pos - from) * (by?.Kind == Sort_.Hard ? 7 : 2.5f); if (by?.Kind == Sort_.Hard) dazed = .6f; return true;
    }

    /// Hurts one of them. Floor is whether it puts them on their back.
    public void Wallop(Heavy h, float n, Vector2 dir, bool floor)
    {
        if (h.Out) return; if (h.Open > 0) n *= 1.6f; else if (h.Kind == Sort_.Hard && h.Wind <= 0 && !floor) n *= .6f; h.Life -= n; foreach (var o in Heavies) if (o == h || o.At == h.At && !o.Out) o.Cross = true; bool done = h.Life <= 0; Show(FxKind.Pow, On(h.P.Pos, 1.7f * h.P.Scale), default, floor || done ? 1.1f : .7f, Words[rnd.Next(Words.Length)]); Audio.Thud(floor ? .45f : .3f);
        if (done || floor && (h.Kind != Sort_.Hard || h.Open > 0)) { h.Struck = true; h.Wind = 0; People.Knock(h.P, new(dir.X * 4.5f, 3.2f, dir.Y * 4.5f), done ? 3.5f : 1.7f); } else if (h.Kind != Sort_.Hard && (h.Wind <= 0 || h.Wind > .26f)) { h.Stun = MathF.Max(h.Stun, .34f); h.Wind = 0; h.Vel = dir * 2.2f; } if (done) Dropped(h);
    }
    void Dropped(Heavy h)
    {
        if (h.Out) return; h.Out = true; h.Left = 7; if (!Frozen && Hp > 0) Hp = MathF.Min(100, Hp + 4); /* a second wind: keeps long fights from turning on one bad moment */ Tally("Knocked out", 1); if (h.Kind == Sort_.Hard) Tally("Big ones floored", 1); if (h.Job || h.At is not { } was) return; Loosen(was, .10f); if (Heavies.Any(o => o.At == was && !o.Out && !o.Job)) return; quiet[was] = 5; if (was.Crew) Say($"{was.Name} is unguarded. Their grip's slipping");
    }
    /// The player's own punch: two quick ones, then a big one.
    bool Punched(Vector2 f, float reach)
    {
        Heavy? best = null; float bd = reach + .15f; foreach (var h in Heavies) { var d = h.P.Pos - Pos; float l = d.Length(); if (h.P.Down > 0 || h.Out || l > bd || Vector2.Dot(M.Norm(d), f) < .35f) continue; bd = l; best = h; } if (best == null) return false; if (best.Stun <= 0 && best.Open <= 0 && best.Wind <= 0 && best.Kind != Sort_.Thrower && Rand() < Tough switch { 0 => .12f, 1 => .36f, _ => .5f }) { Combo = 0; Cool = .55f; best.Cool = MathF.Min(best.Cool, .15f); best.Cross = true; Audio.Thud(.12f); Show(FxKind.Pow, On(best.P.Pos, 1.8f), default, .6f, "BLOCKED"); return true; } Combo = comboT > 0 ? Combo % 3 + 1 : 1; comboT = .95f; bool big = Combo == 3; Wallop(best, big ? 20 : 10, M.Norm(best.P.Pos - Pos), big); if (big) { Tally("Combos", 1); Cool = .62f; Shake = MathF.Max(Shake, .08f); } return true;
    }

    // ---- their side of it
    void Lob(Heavy h, float d) { float t = M.Clamp(d / 12, .45f, 1.2f); var aim = Focus + (Car?.Vel ?? Vel) * t * .5f; var v = (aim - h.P.Pos) / t; Bottles.Add(new() { At = On(h.P.Pos, 1.7f), Vel = new(v.X, (1.2f - 1.7f) / t + 4.9f * t, v.Y) }); Audio.Step(); }
    void Fly(float dt)
    {
        for (int i = Bottles.Count - 1; i >= 0; i--)
        {
            var b = Bottles[i]; b.T += dt; b.Vel.Y -= 9.8f * dt; b.At += b.Vel * dt; Bottles[i] = b; var p = new Vector2(b.At.X, b.At.Z); float g = Map.Ground(p); if (Car is { } v) { if (Vector2.Distance(v.Pos, p) < v.S.Len * .5f && b.At.Y < v.Y + v.S.Tall) { Damage(v, 4); goto broke; } } else if (Vector2.Distance(p, Pos) < .55f && b.At.Y > Y && b.At.Y < Y + 1.9f) { Struck(null, 9, p - M.Norm(new(b.Vel.X, b.Vel.Z)) * 2, true); goto broke; } if (b.At.Y > g && b.T < 4 && Map.Push(p, .05f, b.At.Y - g) == Vector2.Zero) continue; broke: Show(FxKind.Spark, b.At, new(0, 1, 0)); Audio.Ping(); Bottles.RemoveAt(i);
        }
    }
    /// One of them thinking and acting. Turn is their place in the queue. Returns which way to go and how fast.
    (Vector2 dir, float pace) Scrap(Heavy h, int turn, float dt)
    {
        var p = h.P; var to = Focus - p.Pos; float d = to.Length(); var dir = M.Norm(to); var k = Of(h.Kind); if (h.Stun > 0) { h.Stun -= dt; h.Open = MathF.Max(0, h.Open - dt); return (dir, 0); } h.Open = 0; if (Inside || Frozen) return (dir, 0); if (!h.Job && d > 45) { h.Cross = false; return (dir, 0); }
        float reach = Car != null && h.Kind != Sort_.Thrower ? Car.S.Wid / 2 + 1.2f : k.reach;
        if (h.Wind > 0)
        { // committed: they turn slowly now, and it lands where they were aiming
            if ((h.Wind -= dt) > 0) return (dir, h.Kind == Sort_.Thrower ? 0 : d > reach * .75f ? 1.6f : 0); h.Swing = 1; h.Cool = k.rest * (.8f + Rand() * .5f) * (Tough == 2 ? .8f : 1); if (h.Kind == Sort_.Thrower) { Lob(h, d); return (dir, 0); } if (d > reach + .55f) { h.Stun = .35f; return (dir, 0); } if (Car is { } v) { Damage(v, k.hit * .5f); Audio.Thud(.3f); Show(FxKind.Pow, On(p.Pos, 1.9f), default, .8f, "CLANG!"); } else if (!Struck(h, k.hit, p.Pos, false) && DodgeT > 0) h.Stun = .55f; return (dir, 0);
        }
        bool mine = turn < Pack; if (h.Kind == Sort_.Thrower) { bool sees = d < 15 && !Map.Blocked(p.Pos, Focus); if (sees && d > 4 && h.Cool <= 0) { h.Wind = Warn * k.wind; return (dir, 0); } return d < 5 ? (-dir, h.Cool > 0 ? 2.6f : 1.2f) : d > 12 || !sees ? (dir, k.pace) : (M.RightOf(dir) * (p.Seed % 2 < 1 ? 1 : -1), 1.2f); }
        if (!mine) { float ring = 3.4f + turn % 3 * .6f; return d > ring + .5f ? (dir, k.pace) : d < ring - .6f ? (-dir, 2) : (M.RightOf(dir) * (turn % 2 == 0 ? 1 : -1), 1.5f); } // waiting for a gap
        if (d < reach && h.Cool <= 0 && Car is not { Speed: > 4 }) { h.Wind = Warn * k.wind; return (dir, 0); } // come at you from all sides, not in a queue
        var side = M.RightOf(dir) * ((turn % 3) switch { 0 => 0, 1 => .7f, _ => -.7f }) * M.Clamp((d - 1.5f) / 3, 0, 1); return d > reach - .15f ? (M.Norm(dir + side), d > 8 ? k.pace + .9f : k.pace) : (dir, 0);
    }

    // ---- numbers kept about you, for the achievements
    public readonly Dictionary<string, float> Tallies = new(); public void Tally(string what, float n) { if (Playing) Tallies[what] = Count(what) + n; } public float Count(string what) => Tallies.GetValueOrDefault(what); public void Best_(string what, float n) { if (Playing && n > Count(what)) Tallies[what] = n; }
}

/// A computer on foot, for the tests. Masher only punches. The other blocks between a fifth and half a second after it sees a swing coming, as a person might, and stays out of the middle.
public sealed class Fighter(Sim s, bool masher)
{
    int tick; Vector2 was; float jam, round; readonly Random r = new(5); readonly Dictionary<Heavy, float> slow = new(); readonly Dictionary<Heavy, float> seen = new(); public float Low = 100;
    public Controls Think(float dt, Vector2? go = null)
    {
        tick++; s.Held = Gun.Fists; Low = MathF.Min(Low, s.Hp); foreach (var h in s.Heavies) if (h.Wind > 0) { seen[h] = seen.GetValueOrDefault(h) + dt; if (!slow.ContainsKey(h)) slow[h] = .20f + .30f * (float)r.NextDouble(); } else { seen.Remove(h); slow.Remove(h); }
        var up = s.Heavies.Where(h => !h.Out && h.Cross).ToList(); if (!masher) { var danger = up.Where(h => h.Wind > 0 && h.Kind != Sort_.Thrower && seen.GetValueOrDefault(h) > slow.GetValueOrDefault(h, 1) && Vector2.Distance(h.P.Pos, s.Pos) < 2.6f).ToList(); if (danger.Count > 0) { var h = danger.MinBy(h => h.Wind)!; s.LookYaw = s.Yaw = M.Yaw(h.P.Pos - s.Pos); bool roll = h.Kind == Sort_.Hard && h.Wind < .22f; return new() { Aim = true, Jump = roll, Move = roll ? new(1, 0) : default }; } }
        var t = up.Where(h => h.P.Down <= 0).OrderBy(h => Vector2.Distance(h.P.Pos, s.Pos) + (h.Open > 0 ? -2 : 0)).FirstOrDefault(); var aim = t?.P.Pos ?? go ?? s.Aim() ?? s.Pos; float d = Vector2.Distance(aim, s.Pos); s.LookYaw = s.Yaw = M.Yaw(aim - s.Pos); if (round > 0) round -= dt; else if (d > 1.4f && Vector2.Distance(was, s.Pos) < .012f) { if ((jam += dt) > .4f) { jam = 0; round = 1; } } else jam = 0; was = s.Pos; return new() { Move = round > 0 ? new(1, .2f) : new(0, d > 1.25f ? 1 : 0), Run = d > 2, Fire = t != null && d < 1.75f && tick % 4 == 0 };
    }
}

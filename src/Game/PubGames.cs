using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// A game played on a table, a board or a screen while the world waits.
public abstract class Parlour
{
    public string Note = ""; public int Result; /// 1 won, -1 lost, 0 still going.
    public Action<string>? Sound; protected readonly Random R = new(); protected float Rnd(float a, float b) => a + (b - a) * (float)R.NextDouble();
    public abstract string Title { get; } public abstract string Help { get; } public abstract void Step(float dt, Vector2 move, bool press, bool hold, Vector2 look); public abstract void Draw(Ui ui, float cx, float cy, float s);
    protected static void Disc(Ui ui, float x, float y, float r, uint c) => ui.Rect(x - r, y - r, r * 2, r * 2, c, r);
}

/// 301, three darts a go, exactly nothing to finish.
public sealed class Darts : Parlour
{
    static readonly int[] Order = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5];
    public int Me = 301, Them = 301; public bool Mine = true; readonly float skill; int left = 3, start = 301; float t, wait, hold; Vector2 aim = new(0, -.6f); readonly List<(Vector2 at, bool mine)> stuck = new();
    public Darts(float skill) { this.skill = skill; Note = "You're up first"; } public override string Title => "Darts, 301"; public override string Help => "Aim, then throw. Your hand steadies if you wait, but not for long";
    /// What a dart at this point is worth. The board has a radius of one, with y down.
    public static int Score(Vector2 p) { float r = p.Length(); if (r > 1) return 0; if (r < .05f) return 50; if (r < .11f) return 25; int n = Order[(int)MathF.Floor((MathF.Atan2(p.X, -p.Y) / M.Tau + 1.025f) * 20) % 20]; return r is > .56f and < .65f ? n * 3 : r > .92f ? n * 2 : n; }
    public static Vector2 Spot(int n, float r) { float a = Array.IndexOf(Order, n) * M.Tau / 20; return new(MathF.Sin(a) * r, -MathF.Cos(a) * r); }
    static Vector2 Best(int need) { if (need >= 62) return Spot(20, .605f); if (need > 40) return Spot(Math.Min(20, need - 40 > 20 ? 20 : need - 40), .78f); if (need > 20) return need % 2 == 0 ? Spot(need / 2, .96f) : Spot(need - 20 > 0 ? need - 20 : 1, .78f); return Spot(need, .78f); }
    Vector2 Wobble => new(MathF.Sin(t * 2.1f) + .6f * MathF.Sin(t * 5.3f + 1), MathF.Cos(t * 1.7f) + .6f * MathF.Sin(t * 4.1f)); float Shake => .035f + .10f * MathF.Exp(-hold * 1.5f) + .05f * MathF.Max(0, hold - 3.5f);
    public Vector2 Point => aim + Wobble * Shake;
    public override void Step(float dt, Vector2 move, bool press, bool _, Vector2 look)
    {
        if (Result != 0) return; t += dt; hold += dt; if (wait > 0) { if ((wait -= dt) <= 0 && left == 0) { left = 3; stuck.Clear(); Mine = !Mine; start = Mine ? Me : Them; Note = Mine ? "Your throw" : "Their throw"; hold = 0; wait = Mine ? 0 : .8f; } return; }
        if (!Mine) { var at = Best(Them) + new Vector2(Gauss(), Gauss()) * M.Lerp(.24f, .07f, skill); Land(at); return; } aim += new Vector2(move.X, -move.Y) * dt * .75f + new Vector2(look.X, -look.Y) * .45f; if (aim.Length() > 1.1f) aim = M.Norm(aim) * 1.1f; if (press) Land(Point);
    }
    float Gauss() => (Rnd(-1, 1) + Rnd(-1, 1) + Rnd(-1, 1)) * .6f;
    public void Land(Vector2 at)
    {
        stuck.Add((at, Mine)); left--; hold = 0; Sound?.Invoke("thud"); int s = Score(at); ref int need = ref Mine ? ref Me : ref Them; if (need - s < 0) { need = start; left = 0; Note = "Bust! Too many"; } else { need -= s; Note = s == 0 ? "In the wall" : s == 50 ? "Bullseye!" : $"{s}"; } wait = left == 0 ? 1.5f : Mine ? .25f : .9f; if (need == 0) { Result = Mine ? 1 : -1; Note = Mine ? "Game shot!" : "They've done it"; }
    }
    static readonly Vector2[] rim = [.. Enumerable.Range(0, 81).Select(i => { float a = (i / 80f - .025f) * M.Tau; return new Vector2(MathF.Sin(a), -MathF.Cos(a)); })];
    public override void Draw(Ui ui, float cx, float cy, float s)
    {
        var c = new Vector2(cx, cy); float r = s * .40f; Disc(ui, cx, cy, r * 1.22f, M.Hex(0x17151b)); void Ring(int seg, float a, float b, uint col) { for (int k = 0; k < 4; k++) { Vector2 p = rim[seg * 4 + k] * r, q = rim[seg * 4 + k + 1] * r; ui.Tri(c + p * a, c + p * b, c + q * b, col); ui.Tri(c + p * a, c + q * b, c + q * a, col); } }
        for (int i = 0; i < 20; i++) { uint a = M.Hex(i % 2 == 0 ? 0x201d24 : 0xf0e2bd), b = M.Hex(i % 2 == 0 ? 0xc8202c : 0x2a8a44); Ring(i, .11f, .56f, a); Ring(i, .56f, .65f, b); Ring(i, .65f, .92f, a); Ring(i, .92f, 1, b); var n = Spot(Order[i], 1.10f) * r + c; ui.Text($"{Order[i]}", n.X, n.Y - 13, 22, M.Hex(0xfaf4e4), .5f); } Disc(ui, cx, cy, r * .11f, M.Hex(0x2a8a44)); Disc(ui, cx, cy, r * .05f, M.Hex(0xc8202c));
        foreach (var (at, mine) in stuck) { var p = c + at * r; ui.Line(p, p + new Vector2(9, 26), 5, M.Hex(0x101014)); ui.Line(p, p + new Vector2(8, 23), 2.5f, M.Hex(0xc9ced6)); ui.Tri(p + new Vector2(8, 22), p + new Vector2(20, 34), p + new Vector2(4, 38), M.Hex(mine ? 0x35a7e0 : 0xf0b63a)); } if (Mine && Result == 0 && wait <= 0) { var p = c + Point * r; Disc(ui, p.X, p.Y, 9, M.Hex(0x101014)); Disc(ui, p.X, p.Y, 6, M.Hex(0x35d0ff)); }
        ui.BrushText("You", cx - s * .62f, cy - 70, 30, M.Hex(Mine ? 0xffd34a : 0xfaf4e4), .5f); ui.BrushText($"{Me}", cx - s * .62f, cy - 36, 58, M.Hex(0xfaf4e4), .5f); ui.BrushText("Them", cx + s * .62f, cy - 70, 30, M.Hex(Mine ? 0xfaf4e4 : 0xffd34a), .5f); ui.BrushText($"{Them}", cx + s * .62f, cy - 36, 58, M.Hex(0xfaf4e4), .5f);
    }
}

/// Reds, yellows and a black on a seven-foot table. You are always reds.
public sealed class Pool : Parlour
{
    public sealed class Ball { public Vector2 P, V; public int Kind; public bool In; } public const float Rad = .032f; static readonly Vector2[] Pockets = [new(0, 0), new(1, -.01f), new(2, 0), new(0, 1), new(1, 1.01f), new(2, 1)];
    public readonly List<Ball> Balls = new(); public bool Mine = true; readonly float skill; float angle, power, think; bool moving, again, foul, charging; int shots; public Pool(float skill)
    {
        this.skill = skill; Balls.Add(new() { P = new(.5f, .5f) }); int[] k = [1, 2, 1, 1, 3, 2, 2, 1, 2, 1, 2, 1, 1, 2, 2]; int n = 0; for (int row = 0; row < 5; row++) for (int i = 0; i <= row; i++) Balls.Add(new() { P = new(1.4f + row * Rad * 1.76f + Rnd(-.0008f, .0008f), .5f + (i - row / 2f) * Rad * 2.03f), Kind = k[n++] }); Note = "You're reds. Break";
    }
    public override string Title => "Pool"; public override string Help => "Turn to aim, hold to draw the cue back, let go to shoot"; Ball Cue => Balls[0]; public int Left(bool mine) => Balls.Count(b => !b.In && b.Kind == (mine ? 1 : 2)); public bool Moving => moving;
    public void Shoot(float a, float pw) { Cue.V = new Vector2(MathF.Cos(a), MathF.Sin(a)) * M.Lerp(.25f, 3.6f, pw); moving = true; again = foul = false; first = 0; shots++; Sound?.Invoke("click"); }
    public override void Step(float dt, Vector2 move, bool press, bool hold, Vector2 look)
    {
        if (Result != 0) return; if (moving) { for (int i = 0; i < 8; i++) Tick(dt / 8); if (Balls.All(b => b.In || b.V == Vector2.Zero)) Settle(); return; }
        if (!Mine) { if ((think -= dt) <= 0) { var (a, p) = Plan(); Shoot(a + Rnd(-1, 1) * M.Lerp(.045f, .006f, skill), p); } return; }
        angle += (move.X * (.55f - .4f * MathF.Min(1, power)) * dt) + look.X * .25f; if (hold) { charging = true; power = MathF.Min(1, power + dt * .75f); } else if (charging) { charging = false; Shoot(angle, power); power = 0; }
    }
    int first; void Tick(float dt)
    {
        foreach (var b in Balls) if (!b.In) { b.P += b.V * dt; float v = b.V.Length(); b.V = v < .012f ? Vector2.Zero : b.V * MathF.Max(0, 1 - (.42f + .11f / v) * dt); foreach (var h in Pockets) if (Vector2.Distance(b.P, h) < .062f) { Pot(b); break; } if (b.In) continue; for (int k = 0; k < 2; k++) { float lim = k == 0 ? 2 : 1; if (b.P[k] < Rad && b.V[k] < 0) { b.P[k] = Rad; b.V[k] *= -.78f; } if (b.P[k] > lim - Rad && b.V[k] > 0) { b.P[k] = lim - Rad; b.V[k] *= -.78f; } } }
        for (int i = 0; i < Balls.Count; i++) for (int j = i + 1; j < Balls.Count; j++) { Ball a = Balls[i], b = Balls[j]; if (a.In || b.In) continue; var d = b.P - a.P; float l = d.Length(); if (l >= Rad * 2 || l < 1e-6f) continue; d /= l; float push = (Rad * 2 - l) / 2; a.P -= d * push; b.P += d * push; float rel = Vector2.Dot(a.V - b.V, d); if (rel <= 0) continue; if (i == 0 && first == 0) first = b.Kind; if (rel > .3f) Sound?.Invoke("click"); a.V -= d * rel * .97f; b.V += d * rel * .97f; }
    }
    readonly List<int> potted = new(); void Pot(Ball b) { b.In = true; b.V = default; potted.Add(b.Kind); Sound?.Invoke("thud"); }
    void Settle()
    {
        moving = false; int own = Mine ? 1 : 2, theirs = 3 - own; bool black = potted.Contains(3), cue = potted.Contains(0), clear = Left(Mine) == 0, wasClear = clear && !potted.Contains(own); foul = cue || first == 0 || first == theirs || first == 3 && !wasClear; again = potted.Contains(own) && !foul; if (black) { bool good = clear && !cue && !foul; Result = good == Mine ? 1 : -1; Note = good ? "Black's down!" : "Potted the black too soon"; return; }
        if (cue) { Cue.In = false; Cue.P = new(.5f, .5f); for (int i = 0; i < 20 && Balls.Skip(1).Any(b => !b.In && Vector2.Distance(b.P, Cue.P) < Rad * 2.1f); i++) Cue.P = new(.5f, Rnd(.15f, .85f)); } potted.Clear(); if (!again) Mine = !Mine; Note = (foul ? "Foul. " : "") + (Mine ? again ? "Go again" : "Your shot" : again ? "They go again" : "Their shot"); think = 1.1f; if (Mine) { var (a, _) = Plan(); angle = a + Rnd(-.3f, .3f); }
    }
    /// The easiest pot on: a clear line to the ball, a clear line to the pocket and not too thin.
    public (float a, float p) Plan()
    {
        int own = Mine ? 1 : 2; var on = Balls.Where(b => !b.In && b.Kind == own).ToList(); if (on.Count == 0) on = Balls.Where(b => !b.In && b.Kind == 3).ToList(); float best = -1; (float, float) shot = (0, .6f); bool Open(Vector2 a, Vector2 b, Ball? skip) => Balls.All(o => o.In || o == skip || o == Cue || Off(o.P, a, b) > Rad * 1.95f); static float Off(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; float t = M.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(1e-6f, ab.LengthSquared()), 0, 1); return Vector2.Distance(p, a + ab * t); }
        foreach (var b in on) foreach (var h in Pockets) { var hole = h + (new Vector2(1, .5f) - h) * new Vector2(.02f, .04f); var d = M.Norm(hole - b.P); var g = b.P - d * Rad * 2; var go = g - Cue.P; float cut = Vector2.Dot(M.Norm(go), d); if (cut < .2f || !Open(Cue.P, g, b) || !Open(b.P, hole, b)) continue; float far = go.Length() + Vector2.Distance(b.P, hole), q = cut / (.5f + far); if (q > best) { best = q; shot = (MathF.Atan2(go.Y, go.X), M.Clamp(.18f + far * .16f / cut, .2f, .85f)); } }
        if (best < 0 && on.Count > 0) { var b = on.OrderBy(q => Open(Cue.P, q.P, q) ? 0 : 1).ThenBy(q => Vector2.Distance(q.P, Cue.P)).First(); var d = b.P - Cue.P; shot = (MathF.Atan2(d.Y, d.X), shots < 1 ? 1 : .5f); } if (shots == 0) shot = (Rnd(-.01f, .01f), 1); return shot;
    }
    public override void Draw(Ui ui, float cx, float cy, float s)
    {
        float k = s * .66f, x0 = cx - k, y0 = cy - k / 2; Vector2 At(Vector2 p) => new(x0 + p.X * k, y0 + p.Y * k); float e = k * .07f; ui.Rect(x0 - e - 5, y0 - e - 5, k * 2 + e * 2 + 10, k + e * 2 + 10, M.Hex(0x17120f), 20); ui.Rect(x0 - e, y0 - e, k * 2 + e * 2, k + e * 2, M.Hex(0x7a4a26), 16); ui.Rect(x0 - 5, y0 - 5, k * 2 + 10, k + 10, M.Hex(0x0f5c38), 4); ui.Rect(x0, y0, k * 2, k, M.Hex(0x1f8a52), 2); ui.Line(At(new(.5f, 0)), At(new(.5f, 1)), 2, M.Hex(0x4fb07c)); foreach (var h in Pockets) { var p = At(h); Disc(ui, p.X, p.Y, k * .058f, M.Hex(0x0d0b0e)); }
        if (!moving && Result == 0 && Mine) { var d = new Vector2(MathF.Cos(angle), MathF.Sin(angle)); float run = 3; Ball? hit = null; foreach (var b in Balls.Skip(1)) { if (b.In) continue; var to = b.P - Cue.P; float al = Vector2.Dot(to, d), off = MathF.Abs(M.Cross(d, to)); if (al > 0 && off < Rad * 2) { float q = al - MathF.Sqrt(4 * Rad * Rad - off * off); if (q < run) { run = q; hit = b; } } } for (int i = 0; i < 2; i++) { if (d[i] > 0) run = MathF.Min(run, ((i == 0 ? 2 : 1) - Rad - Cue.P[i]) / d[i]); if (d[i] < 0) run = MathF.Min(run, (Rad - Cue.P[i]) / d[i]); }
            var end = Cue.P + d * run; ui.Line(At(Cue.P), At(end), 2.5f, M.Hex(0xfdf6e3, .7f)); var ep = At(end); Disc(ui, ep.X, ep.Y, k * Rad, M.Hex(0xfdf6e3, .35f)); if (hit != null && run < 3) { var o = M.Norm(hit.P - end); ui.Line(At(hit.P), At(hit.P + o * .22f), 2.5f, M.Hex(0xffd34a, .9f)); } var b0 = At(Cue.P - d * (.05f + power * .16f)); var b1 = At(Cue.P - d * (.95f + power * .16f)); ui.Line(b0, b1, 9, M.Hex(0x17120f)); ui.Line(b0, b1, 5, M.Hex(0xe0b070)); ui.Rect(cx - 120, cy + k * .5f + e + 18, 240, 14, M.Hex(0x17120f), 5); ui.Rect(cx - 118, cy + k * .5f + e + 20, 236 * power, 10, M.Hex(power > .8f ? 0xe5401c : 0xffd34a), 4); }
        foreach (var b in Balls) if (!b.In) { var p = At(b.P); Disc(ui, p.X + 2, p.Y + 3, k * Rad + 1, M.Hex(0x0b3a24, .6f)); Disc(ui, p.X, p.Y, k * Rad + 1.5f, M.Hex(0x17120f)); Disc(ui, p.X, p.Y, k * Rad, M.Hex(b.Kind switch { 0 => 0xfdf6e3, 1 => 0xd8262c, 2 => 0xf2c21c, _ => 0x1b191f })); Disc(ui, p.X - k * .010f, p.Y - k * .011f, k * .007f, M.Hex(0xffffff, .85f)); }
        ui.BrushText($"You: {Left(true)} red{(Left(true) == 1 ? "" : "s")} left", x0, y0 - e - 44, 26, M.Hex(Mine ? 0xffd34a : 0xfaf4e4)); ui.BrushText($"Them: {Left(false)} yellow{(Left(false) == 1 ? "" : "s")} left", x0 + k * 2, y0 - e - 44, 26, M.Hex(Mine ? 0xfaf4e4 : 0xffd34a), 1);
    }
}

/// Three machines with a bit of life left in them. Each plays in a field 100 wide and 120 high.
public sealed class Cabinet : Parlour
{
    public readonly int Which; public int Points, Lives = 3; float x = 50, t, cool, safe; Vector2 ball = new(50, 80), bv = new(28, -46); float dir = 1, drop, wave; readonly List<(Vector2 p, int k)> foes = new(); readonly List<(Vector2 p, float v)> shots = new();
    public static readonly string[] Names = ["Gnome Invaders", "Brickie", "Cut Runner"]; public static readonly int[] Target = [1500, 700, 800];
    public Cabinet(int which) { Which = which; Note = $"Beat {Target[which]} for a prize"; Fill(); } public override string Title => Names[Which]; public override string Help => Which switch { 0 => "Move and fire. Don't let the gnomes land", 1 => "Keep the ball up and knock the wall down", _ => "Steer the narrowboat. Pick up coal, dodge everything else" };
    void Fill() { foes.Clear(); shots.Clear(); if (Which == 0) for (int i = 0; i < 28; i++) foes.Add((new(14 + i % 7 * 11, 14 + i / 7 * 9), i / 7)); if (Which == 1) for (int i = 0; i < 50; i++) foes.Add((new(5 + i % 10 * 10, 14 + i / 10 * 5), i / 10)); }
    void Die() { if (safe > 0) return; Lives--; safe = 1.6f; Sound?.Invoke("thud"); if (Lives <= 0) { Result = Points >= Target[Which] ? 1 : -1; Note = $"Game over. {Points} points"; } ball = new(x, 100); bv = new(R.Next(2) == 0 ? 26 : -26, -46 - wave * 5); }
    public override void Step(float dt, Vector2 move, bool press, bool hold, Vector2 look)
    {
        if (Result != 0) return; t += dt; cool -= dt; safe -= dt; x = M.Clamp(x + move.X * dt * 70 + look.X * 35, 6, 94);
        if (Which == 0)
        {
            if (hold && cool <= 0 && shots.Count(s => s.v < 0) < 3) { cool = .28f; shots.Add((new(x, 108), -95)); Sound?.Invoke("click"); } float sp = (6 + wave * 3 + (28 - foes.Count) * .9f) * dir; bool edge = false; for (int i = 0; i < foes.Count; i++) { var f = foes[i]; f.p.X += sp * dt; if (f.p.X < 5 && dir < 0 || f.p.X > 95 && dir > 0) edge = true; foes[i] = f; } if (edge) { dir = -dir; for (int i = 0; i < foes.Count; i++) foes[i] = (foes[i].p + new Vector2(0, 4), foes[i].k); } if (foes.Count > 0 && Rnd(0, 1) < dt * (.7f + wave * .25f)) shots.Add((foes[R.Next(foes.Count)].p, 38 + wave * 5));
            for (int i = shots.Count - 1; i >= 0; i--) { var s = shots[i]; s.p.Y += s.v * dt; shots[i] = s; if (s.p.Y is < 0 or > 120) { shots.RemoveAt(i); continue; } if (s.v < 0) { int h = foes.FindIndex(f => MathF.Abs(f.p.X - s.p.X) < 4.2f && MathF.Abs(f.p.Y - s.p.Y) < 4); if (h >= 0) { Points += 10 * (4 - foes[h].k); foes.RemoveAt(h); shots.RemoveAt(i); Sound?.Invoke("beep"); } } else if (MathF.Abs(s.p.X - x) < 5 && s.p.Y is > 107 and < 114) { shots.RemoveAt(i); Die(); if (Result != 0) return; } } if (foes.Count == 0) { wave++; Fill(); } else if (foes.Max(f => f.p.Y) > 102) { Lives = 1; safe = 0; Die(); }
        }
        else if (Which == 1)
        {
            ball += bv * dt; if (ball.X < 2 && bv.X < 0 || ball.X > 98 && bv.X > 0) bv.X = -bv.X; if (ball.Y < 2 && bv.Y < 0) bv.Y = -bv.Y; if (bv.Y > 0 && ball.Y is > 107 and < 111 && MathF.Abs(ball.X - x) < 10) { float v = bv.Length() * 1.012f; bv = M.Norm(new Vector2((ball.X - x) * .13f, -1)) * v; Sound?.Invoke("click"); } if (ball.Y > 122) { safe = 0; Die(); return; }
            int h = foes.FindIndex(f => MathF.Abs(f.p.X - ball.X) < 6.2f && MathF.Abs(f.p.Y - ball.Y) < 3.8f); if (h >= 0) { var d = ball - foes[h].p; if (MathF.Abs(d.X) / 5 > MathF.Abs(d.Y) / 2.5f) bv.X = MathF.Abs(bv.X) * MathF.Sign(d.X); else bv.Y = MathF.Abs(bv.Y) * (d.Y < 0 ? -1 : 1); Points += 10 + (4 - foes[h].k) * 3; foes.RemoveAt(h); Sound?.Invoke("beep"); if (foes.Count == 0) { wave++; Fill(); ball = new(x, 100); bv = new(26, -46 - wave * 6); } }
        }
        else
        {
            float v = 34 + t * .75f; drop -= dt * v; Points = Math.Max(Points, coal * 25 + (int)(t * 8)); if (drop <= 0) { drop = 17; foes.Add((new(Rnd(16, 84), -6), R.Next(10) < 4 ? 3 : R.Next(3))); } for (int i = foes.Count - 1; i >= 0; i--) { var f = foes[i]; f.p.Y += v * dt; if (f.k == 1) f.p.X += MathF.Sin(t * 2 + f.p.Y * .05f) * 12 * dt; foes[i] = f; if (f.p.Y > 126) { foes.RemoveAt(i); continue; } if (MathF.Abs(f.p.X - x) < 7 && MathF.Abs(f.p.Y - 100) < 11) { foes.RemoveAt(i); if (f.k == 3) { coal++; Sound?.Invoke("beep"); } else { Die(); if (Result != 0) return; } } } if (x < 11 || x > 89) Die();
        }
        if (Points >= Target[Which] && Points - 40 < Target[Which]) Note = "That's a prize!";
    }
    int coal; public override void Draw(Ui ui, float cx, float cy, float s)
    {
        float k = s * .0084f, x0 = cx - 50 * k, y0 = cy - 60 * k; void B(float px, float py, float w, float h, int c, float r = 0) => ui.Rect(x0 + (px - w / 2) * k, y0 + (py - h / 2) * k, w * k, h * k, M.Hex(c), r); ui.Rect(x0 - 26, y0 - 26, 100 * k + 52, 120 * k + 52, M.Hex(0x17151b), 22); ui.Rect(x0 - 16, y0 - 16, 100 * k + 32, 120 * k + 32, M.Hex(0x3a3644), 16); ui.Rect(x0, y0, 100 * k, 120 * k, M.Hex(Which == 2 ? 0x1f6a7a : 0x0d0f24)); bool blink = safe > 0 && (int)(t * 12) % 2 == 0;
        if (Which == 0) { for (int i = 0; i < 40; i++) B(i * 37 % 100, i * 53 % 118 + 1, .6f, .6f, 0x5a6090); foreach (var (p, g) in foes) { float w = MathF.Sin(t * 6 + p.X) * .5f; int hat = g switch { 0 => 0xff5a4a, 1 => 0xffc82e, 2 => 0x4ad06a, _ => 0x4ab0ff }; Vector2 a = new(x0 + p.X * k, y0 + (p.Y - 4.2f) * k); ui.Tri(a, a + new Vector2(-2.8f, 4.4f) * k, a + new Vector2(2.8f, 4.4f) * k, M.Hex(hat)); B(p.X, p.Y + 1, 4, 2, 0xf0c8a0); B(p.X, p.Y + 2.8f, 4.4f, 2.2f, 0xfaf4e4, 3); B(p.X - 1.6f + w, p.Y + 4.2f, 1.4f, 1, 0x6a4a2a); B(p.X + 1.6f + w, p.Y + 4.2f, 1.4f, 1, 0x6a4a2a); } foreach (var (p, v) in shots) B(p.X, p.Y, .9f, 3.4f, v < 0 ? 0x7affd0 : 0xff8a4a); if (!blink) { B(x, 112, 10, 4, 0x35d0ff, 4); B(x, 109, 2, 4, 0x35d0ff); } }
        else if (Which == 1) { foreach (var (p, g) in foes) { B(p.X, p.Y, 9.4f, 4.4f, 0x4a1a10); B(p.X, p.Y - .3f, 9.0f, 3.6f, g switch { 0 => 0xe0603a, 1 => 0xd0502e, 2 => 0xc04426, 3 => 0xb03a20, _ => 0x9a301a }); } B(x, 110, 20, 2.8f, 0xf0b63a, 4); if (!blink) ui.Rect(x0 + (ball.X - 1.5f) * k, y0 + (ball.Y - 1.5f) * k, 3 * k, 3 * k, M.Hex(0xfdf6e3), 1.5f * k); }
        else { for (int i = 0; i < 9; i++) { float y = (i * 14 + t * (34 + t * .75f)) % 126 - 3; B(3.5f, Math.Clamp(y, 5, 115), 7, 10, i % 2 == 0 ? 0x4f9a3a : 0x458a34); B(96.5f, Math.Clamp(y, 5, 115), 7, 10, i % 2 == 0 ? 0x4f9a3a : 0x458a34); B(30 + i * 29 % 50, Math.Clamp(y, 2, 118), 8, .8f, 0x3a8a9a); } foreach (var (p, g) in foes) { if (p.Y is < 3 or > 116) continue; if (g == 3) { B(p.X, p.Y, 6, 5, 0x15141a, 5); B(p.X - 1, p.Y - 1, 1.6f, 1.2f, 0x6a6a7a); } else if (g == 0) { B(p.X, p.Y, 9, 3.4f, 0x7a4e2c, 5); B(p.X, p.Y - .6f, 8, .7f, 0xa87a4a); } else if (g == 1) { B(p.X, p.Y, 5, 3.4f, 0xfaf4e4, 8); B(p.X + 2.4f, p.Y - 2.4f, 1.8f, 3.4f, 0xfaf4e4, 3); B(p.X + 3.6f, p.Y - 3.4f, 1.8f, 1, 0xf08a2a); } else { B(p.X, p.Y, 7, 6, 0x9aa0a8); B(p.X, p.Y, 5.4f, 4.4f, 0x1f6a7a); } } if (!blink) { B(x, 100, 6.4f, 21, 0x17151b, 8); B(x, 100, 5.2f, 19.6f, 0xc8302a, 6); B(x, 103, 3.6f, 11, 0x1f7a4a, 2); B(x, 92.5f, 1.6f, 1.6f, 0x17151b, 3); } }
        for (int i = 0; i < 60; i++) ui.Rect(x0, y0 + i * 2 * k, 100 * k, k * .35f, M.Hex(0x000000, .16f)); ui.BrushText($"{Points}", x0 + 3 * k, y0 + 2 * k, 26, M.Hex(0xfdf6e3)); ui.BrushText(new string('♥', 0) + $"Lives {Lives}", x0 + 97 * k, y0 + 2 * k, 26, M.Hex(0xfdf6e3), 1);
    }
}

public sealed class PubGames : Feature
{
    public override string Name => "Pub games"; public Parlour? Game; (string what, Vector2 at, int level)? near; bool held = true; float over; bool posed; string best = ""; int stake;
    public override void Update(float dt)
    {
        near = null; if (Game is { } g)
        {
            var c = Now; Sim.Doing = Name; Sim.Seated = true; if (!posed && !Sim.Inside || Sim.Hp <= 0) { Leave(); return; } bool hold = c.Fire || c.Hand, press = hold && !held || c.Jump; held = hold; if (g.Result == 0) { g.Step(dt, c.Move, press, hold, c.Look); if (g.Result != 0) Settle(g); } else if ((over += dt) > 1 && press) { Leave(); return; } if (c.Use) Leave(); return;
        }
        if (!Sim.Inside || Sim.In is not { } i || !Free) return; foreach (var q in i.Play) if (MathF.Abs(i.Floors[q.level] - Sim.Y) < 1 && Close(q.at, q.what == "pool" ? 2.1f : 1.7f)) near = q; if (near is { } n) Offer(n.what switch { "darts" => "Play darts for £10", "pool" => "Play pool for £10", _ => $"Play {Cabinet.Names[Machine(n.at)]}, £1" });
    }
    static int Machine(Vector2 at) => (int)(MathF.Abs(at.X * 7.3f + at.Y * 3.1f)) % 3;
    public override bool Use()
    {
        if (Game != null) return true; if (near is not { } n) return false; stake = n.what == "arcade" ? 1 : 10; if (!Spend(stake)) { Say($"You need £{stake}"); return true; } int beaten = (int)Load("Won"); float skill = M.Clamp(.25f + beaten * .06f, .25f, .92f); Begin(n.what switch { "darts" => new Darts(skill), "pool" => new Pool(skill), _ => new Cabinet(Machine(n.at)) }); return true;
    }
    public void Begin(Parlour g) { Game = g; held = true; over = 0; Sim.Doing = Name; Sim.Seated = true; Sim.Vel = default; g.Sound = s => { if (s == "thud") Sim.Audio.Thud(.25f); else if (s == "beep") Sim.Audio.Beep(880); else Sim.Audio.Click(); }; best = g is Cabinet c ? $"Best {Load("Best" + c.Which):0}" : ""; }
    void Settle(Parlour g)
    {
        if (g is Cabinet c) { bool rec = c.Points > Load("Best" + c.Which); if (rec) Save("Best" + c.Which, c.Points); if (g.Result > 0) { bool firstTime = Load("Prize" + c.Which) == 0; Save("Prize" + c.Which, 1); Prize(firstTime ? 60 : 10, "Prize winner"); Sim.Tally("Arcade prizes", 1); } else if (rec) Say("New best score"); return; }
        if (g.Result > 0) { Save("Won", Load("Won") + 1); Prize(stake * 2, "Drinks are on them"); Sim.Tally("Pub games won", 1); Sim.Audio.Ping(); } else Say("Unlucky. They're buying nothing");
    }
    void Leave() { Game = null; Sim.Doing = null; Sim.Seated = false; }
    public override void Hud(Ui ui)
    {
        if (Game is not { } g) return; float W = ScreenWidth, H = 900; ui.Rect(0, 0, W, H, M.Hex(0x100e16, .84f)); ui.BrushText(g.Title, W / 2, 34, 54, M.Hex(0xffd34a), .5f); g.Draw(ui, W / 2, 455, g is Cabinet ? 590 : 690); ui.BrushText(g.Note, W / 2, 92, 28, M.Hex(0xfaf4e4), .5f); ui.Text(g.Result != 0 ? "Press fire or jump to carry on" : $"{g.Help}. Use to leave{(best != "" ? $". {best}" : "")}", W / 2, 852, 20, M.Hex(0xfaf4e4, .85f), .5f);
    }
    protected override void Cleanup() { if (Game != null) Leave(); base.Cleanup(); }
    public override void Demo(string how) { posed = true; Begin(how switch { "darts" => new Darts(.5f), "pool" => new Pool(.5f), _ => new Cabinet(int.Parse(how)) }); for (int i = 0; i < (how == "pool" ? 700 : how == "darts" ? 420 : 340); i++) { if (Game is Pool { Moving: false, Mine: true } p) { if (i > 560) break; var (a, q) = p.Plan(); p.Shoot(a, q); } Game!.Step(1 / 60f, new(MathF.Sin(i * .04f), 0), i % 70 == 69, how != "pool" && i % 20 < 10, default); } }
}
public sealed partial class Sim { /// Sat at something that takes every button.
    public bool Seated; }
public sealed partial class Interior { /// Things in here to have a go on.
    public readonly List<(string what, Vector2 at, int level)> Play = new(); }

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Short films for the big moments: camera moves, cuts, people who gesture, and captions.
public sealed class Scenes : Feature
{
    public override string Name => "Cutscenes"; public sealed record Shot(float For, Func<float, (Vector3 eye, Vector3 at, float fov)> Cam, string Who = "", string Line = "", Action? Do = null, float Pitch = 120);
    readonly Queue<(string name, Shot[] shots)> waiting = new(); Shot[]? now; readonly List<Extra_> cast = new(); int i; float t, whole; Vector2 spot, look; float delay; public bool Rolling => now != null; public int Played; public int OnStage => cast.Count;
    Extra_ Actor(Vector2 at, Vector2 face, Vector3 skin, Vector3 top, Vector3 legs, Vector3 hair, int style, float seed, bool talk = false, bool up = false) { foreach (var v in Sim.ParkedNear(at, 6)) for (int k = 0; k < v.Circles; k++) { var o = at - v.Circle(k); float l = o.Length(); if (l < v.Rad + .4f) at = v.Circle(k) + (l > .01f ? o / l : v.R) * (v.Rad + .4f); } var p = Sim.People.Extra(at, M.Norm(face)); (p.Skin, p.Top, p.Legs, p.Hair, p.Style, p.Seed, p.Scale, p.Talk) = (skin, top, legs, hair, style, seed, 1, talk); var e = new Extra_(p) { Up = up }; cast.Add(e); Sim.Folk_.Add(e); return e; }
    Extra_ Cast(string who, Vector2 at, Vector2 face, bool talk = false, bool up = false) { var l = Sim.Locals.First(q => q.Name == who).Body; var e = Actor(at, face, l.Skin, l.Top, l.Legs, l.Hair, l.Style, l.Seed, talk, up); e.P.Scale = l.Scale; return e; }
    Vector3 V(Vector2 p, float up) => On(p, up);
    /// A circle round a spot with room for a camera, starting where the view is clearest.
    Func<float, (Vector3, Vector3, float)> Orbit(Vector2 mid, float r, float up, float at, float turn, float fov = .8f, float from = -9) { if (from < -8) { float best = -1; for (int k = 0; k < 16; k++) { float a = k * M.Tau / 16; float ok = 0; for (int j = 0; j < 4; j++) { var q = mid + M.Fwd(a + turn * j / 3) * r; if (!Sim.Map.Blocked(mid, q) && Sim.Map.Push(q, .4f) == Vector2.Zero) ok++; } if (ok > best) { best = ok; from = a; } } } return u => { var q = mid + M.Fwd(from + turn * u) * r; return (new(q.X, MathF.Max(Ground(q) + .5f, Ground(mid) + up), q.Y), V(mid, at), fov); }; }
    /// Head and shoulders of somebody, drifting in.
    Func<float, (Vector3, Vector3, float)> Face(Vector2 p, Vector2 facing, float away = 2.0f, float side = .5f, float tall = 1) { var f = M.Norm(facing); var s = M.RightOf(f); return u => { var q = p + f * (away - .25f * u) + s * side; return (new(q.X, Ground(p) + 1.55f * tall, q.Y), V(p, 1.42f * tall), .62f); }; }
    Func<float, (Vector3, Vector3, float)> Glide(Vector3 a, Vector3 b, Vector3 at, Vector3 to, float fov = .9f) => u => { u = u * u * (3 - 2 * u); return (Vector3.Lerp(a, b, u), Vector3.Lerp(at, to, u), fov); };
    public override void Start()
    {
        On<JobDone>(e => { if (Sim.Story > Sim.Jobs.Length) return; if (e.Name == "The Gnome King") Later("king"); if (e.Name == "Planning Permission") Later("slick"); if (e.Name == "The Last 243") Later("bus"); }); On<TurfChanged>(e => { if (e.Place.Name == Sim.Lair && Sim.Nev == 2) Later("nev"); else if (e.Owner == "you" && e.Place.Sort == Sort.House && Load("House") == 0) { Save("House", 1); Later("house"); } }); On<Promoted>(e => { if (e.Rank == Sim.Ranks.Length - 1) Later("chief"); });
    }
    public string? Due; void Later(string n) { Due = n; delay = 2.2f; }
    public void Play(string name) { Cleanup_(); spot = Player; var l = Write(name); if (l.Length == 0) return; now = l; i = 0; t = 0; Sim.Doing = Name; Sim.Seated = Sim.Filming = true; Sim.Vel = default; if (Car != null) Car.Vel = default; Go(); }
    void Go() { var s = now![i]; t = 0; s.Do?.Invoke(); if (s.Line != "" && s.Line[0] != '#') Sim.Speak(s.Line, s.Pitch, .8f, .3f, s.Who.Length * 7); }
    /// Room beside the player for people to stand, all of it off the road if it can be.
    Vector2 Aside(float d) { if (Car == null) { look = M.Fwd(Sim.Yaw); for (int k = 0; k < 12; k++) { var f = M.Fwd(Sim.Yaw + k * M.Tau / 12); if (Clear(Player + f * d, .6f) && !Sim.Map.Blocked(Player, Player + f * d) && Clear(Player + f * (d + 1.5f), .4f)) { look = f; break; } } return Player + look * d; } var p = Sim.Pavement(Player); if (p == null || !Close(p.At, 40)) { look = -Car.R; return Player + look * (d + 1); } look = M.Norm(p.At - Player); return p.At; }
    Shot[] Write(string n)
    {
        var skin = People.Skins; switch (n)
        {
            case "arrive":
                { // forty minutes late, on the 243
                    var hs = new Vector2(62, 78); var h = Sim.Start; var hf = M.Fwd(Sim.Yaw); var f = M.Fwd(Sim.KerbYaw); var road = Sim.Kerb - Sim.KerbIn * 3.2f; prop = Sim.AddCar(CarKind.Bus, road - f * 1.5f, Sim.KerbYaw, new(.80f, .10f, .08f)); Sim.Yaw = Sim.LookYaw = M.Yaw(M.Norm(road - h));
                    return [new(5, Glide(V(new(-160, 260), 95), V(new(-40, 150), 55), V(new(120, 40), 0), V(hs, 4)), "", "Colley Gate. Nothing ever happens here."), new(4.4f, Orbit(road, 13, 3.2f, 2, .4f), "", "The 243. Forty minutes late, same as it always was."), new(4, Face(h, M.Fwd(Sim.Yaw)), "You", "Ten years. It still smells of chips.", Bye, 128),
                        new(4, Orbit(Sim.Kerb, 6.5f, 1.4f, .9f, .5f), "", "Nan's car. Nobody was ever allowed to touch it."), new(4.2f, Face(h, hf, 2.2f, -.5f), "You", "\"Come home,\" she said. \"I've left you a letter.\"", null, 128), new(4, Glide(V(h - f * 26, 16), V(h - f * 18, 24), V(h, 2), V(h, 6)), "", "#Colley Gate|Nan's Letter")];
                }
            case "chapter":
                { // two ways to make a living, and a small old lady with a large problem
                    var b = Sim.Locals.First(q => q.Name == "Beryl"); var f = b.Dir; Cast("Beryl", b.At, f, true); var shop = Sim.Places.Where(p => p.Sort == Sort.Shop && !p.Mine).MinBy(p => Vector2.Distance(p.At, b.At))!; var nick = Sim.Nick;
                    return [new(4, Face(b.At, f), "Beryl", "Saw that. Your nan would've used her handbag.", null, 210), new(4.6f, Face(b.At, f, 2.1f, -.5f), "Beryl", "Them Grubbs won't stop till they've got the lot.", null, 205), new(4.6f, Orbit(shop.At + shop.Out * 1.5f, 9, 3, 2, .4f), "Beryl", "You could buy the place up yourself, a shop at a time.", null, 205), new(4.6f, Orbit(nick.At + nick.Out * 1.5f, 11, 3.5f, 2, -.4f), "Beryl", "Or put a uniform on, and nick every one of 'em.", null, 205), new(3.6f, Orbit(b.At, 5, 1.7f, 1.2f, .5f), "Beryl", "But never mind that. Somebody's after my gnomes!", () => cast[0].Up = true, 215), new(4.2f, Glide(V(b.At + f * 8, 5), V(b.At + f * 14, 11), V(b.At, 1.5f), V(b.At, 3)), "", "#Chapter One|The Gnome Job", () => cast[0].Up = false)];
                }
            case "king":
                { var a = Aside(3); var d = M.Norm(spot - a); var r = M.RightOf(d); var k = Actor(a, d, skin[0], new(.86f, .62f, .08f), new(.42f, .05f, .16f), new(.62f, .62f, .64f), 3, 3.1f); Cast("Beryl", a + r * 1.4f, d); Cast("Dinah", a - r * 1.4f, d); return [new(4, Orbit(a, 6.5f, 2.2f, 1, .6f), "", "The Gnome King. In person."), new(4.2f, Face(a, d), "Gnome King", "They were better off with me. I gave them hats!", () => k.P.Talk = true, 95), new(3.4f, Face(a + r * 1.4f, d, 2, -.4f), "Beryl", "They came with hats, you daft apeth.", () => { k.P.Talk = false; cast[1].P.Talk = true; }, 205), new(4, Orbit(a, 5, 1.5f, 1.1f, -.7f), "Dinah", "Every gnome in Cradley, home by teatime.", () => { cast[1].P.Talk = false; cast[1].Up = cast[2].Up = true; }, 190), new(4.2f, Orbit(a, 9, 4, 1.4f, .4f), "", "#Chapter Two|Not in My Back Yard")]; }
            case "slick":
                { var a = Aside(3); var d = M.Norm(spot - a); var r = M.RightOf(d); var k = Actor(a, d, skin[1], Sim.Suit, Sim.Suit, new(.10f, .07f, .06f), 6, 4.2f); Cast("Winston", a + r * 1.7f - d * .5f, d); Cast("Nush", a - r * 1.7f - d * .5f, d); Cast("Colin", a + r * 3 - d, d); for (int j = 0; j < 5; j++) { var p = a - d * 2.6f + r * (j - 2) * 1.1f; if (Clear(p, .3f)) Actor(p, d, skin[j], People.Clothes[j * 2], People.Trousers[j], People.Hairs[j], j, 7 + j, false, true); } return [new(4, Orbit(a, 7, 2.6f, 1, .5f), "", "Rupert Slick, caught with the whole high street fund."), new(4, Face(a, d), "Slick", "You could have had underfloor heating!", () => k.P.Talk = true, 112), new(3.6f, Face(a + r * 1.7f - d * .5f, d, 2, -.4f), "Winston", "We've got carpets, son.", () => { k.P.Talk = false; cast[1].P.Talk = true; }, 98), new(4.6f, Orbit(a, 6, 1.6f, 1.2f, -.8f), "", "And the 243 ran on time. Nearly.", () => { cast[1].P.Talk = false; foreach (var c in cast.Skip(1)) c.Up = true; }), new(4.2f, Orbit(a, 9, 4, 1.4f, .4f), "", "#The End|The town's still yours to take")]; }
            case "bus": { var a = Aside(3); var d = M.Norm(spot - a); var r = M.RightOf(d); Cast("Winston", a, d, true); for (int j = 0; j < 6; j++) { var p = a - d * (1.5f + j / 3 * 1.1f) + r * (j % 3 - 1) * 1.2f; if (Clear(p, .3f)) Actor(p, d, skin[j % 5], People.Clothes[j + 3], People.Trousers[j], People.Hairs[j], j, 11 + j); } return [new(4, Orbit(a, 7, 2.4f, 1, .5f), "", "Every seat taken, for the first time since 1987."), new(4, Face(a, d), "Winston", "Hold tight, please. We've got a meeting to ruin.", null, 98)]; }
            case "nev": { var a = Aside(3); var d = M.Norm(spot - a); var r = M.RightOf(d); var k = Actor(a, d, skin[0], new(.46f, .20f, .62f), Sim.Purple * .5f, new(.70f, .70f, .74f), 3, 5.3f); k.P.Scale = 1.3f; for (int j = -1; j < 2; j += 2) Actor(a + r * j * 1.6f - d * .8f, d, skin[1 + j], Sim.Purple, Sim.Purple * .5f, new(.1f, .07f, .06f), 2, 6 + j); return [new(4, Orbit(a, 6.5f, 1.3f, 1.3f, .5f), "", "Big Nev Grubb. Thirty years on this hill."), new(4.2f, Face(a, d, 2.6f, .5f, 1.27f), "Big Nev", "Go on, then. Have it. The roof leaks.", () => k.P.Talk = true, 82), new(3.6f, Face(a, d, 2.1f, -.4f, 1.27f), "Big Nev", "And I want my coat back one day.", null, 80), new(4.4f, Orbit(spot, 4.5f, 1.7f, 1.2f, .8f), "", "Nobody ever saw the coat again.", () => { k.P.Talk = false; foreach (var c in cast) c.P.Dir = -d; })]; }
            case "house": { var h = Sim.Places.Where(q => q.Mine && q.Sort == Sort.House).MinBy(q => Vector2.Distance(q.At, spot)); if (h == null) return []; return [new(3.8f, Orbit(h.At + h.Out * 1.5f, 11, 5, 2.2f, .5f), "", $"{h.Name}. Yours. All of it, damp included."), new(3.6f, Orbit(spot, 3.4f, 1.5f, 1.3f, .7f), "You", "It wants a rug.", null, 128)]; }
            case "chief": { var a = Aside(2.6f); var d = M.Norm(spot - a); var k = Actor(a, d, skin[4], new(.80f, .92f, .12f), new(.07f, .08f, .13f), new(.06f, .07f, .12f), 100, 8.8f, true); return [new(4, Orbit(a, 6, 2, 1.2f, .5f), "", "Chief Inspector. There's a hat and everything."), new(4, Face(a, d), "Sergeant", "Permission to put the kettle on, chief?", null, 105)]; }
        }
        return [];
    }
    Vehicle? prop; void Bye() { if (prop != null) Sim.RemoveCar(prop); prop = null; }
    void Cleanup_() { Bye(); foreach (var e in cast) Sim.Folk_.Remove(e); cast.Clear(); }
    void End() { now = null; Cleanup_(); Sim.Seated = Sim.Filming = false; Sim.Doing = null; Played++; }
    public override void Update(float dt)
    {
        if (now == null) { if (Due != null && (delay -= dt) <= 0 && Free && !Sim.Inside && Sim.Heavies.All(h => !h.Cross || h.Out)) { var d = Due; Due = null; Play(d); } return; }
        Sim.Seated = true; t += dt; whole += dt; foreach (var e in cast) e.P.Phase += dt * 2; if (Now.Use || Now.Jump || t > now[i].For) { if (whole < .4f) return; if (++i >= now.Length) End(); else Go(); }
    }
    public override bool Use() => Rolling;
    public override void Draw() { if (now is not { } s) return; var (e, a, f) = s[i].Cam(M.Clamp(t / s[i].For, 0, 1)); Film(e, a, f); }
    public override void Hud(Ui ui) { if (now is not { } s) return; float W = ScreenWidth, k = 84; ui.Rect(0, 0, W, k, M.Hex(0x0b090d)); ui.Rect(0, 900 - k, W, k + 2, M.Hex(0x0b090d)); var q = s[i]; if (q.Line.StartsWith('#'))
        { // a chapter card
            var c = q.Line[1..].Split('|'); float u = M.Smooth(0, .35f, t), y = 400, lw = ui.BrushWidth(c[1], 92); ui.Rect(0, y - 74, W * u, 176, M.Hex(0x15101a, .88f)); ui.Rect(0, y - 74, W * u, 6, M.Hex(0xffd21f)); ui.Rect(W - W * u, y + 96, W * u, 6, M.Hex(0xffd21f)); if (t > .3f) { ui.BrushText(c[0], W / 2, y - 58, 34, M.Hex(0xffd21f), .5f); ui.BrushText(c[1], W / 2, y - 16, MathF.Min(92, 92 * (W - 200) / MathF.Max(1, lw)), M.Hex(0xfdf6e3), .5f); }
        }
        else if (q.Line != "") { string line = q.Who != "" ? $"{q.Who}:  {q.Line}" : q.Line; ui.BrushText(line, W / 2, 900 - k + 24, MathF.Min(32, 32 * (W - 340) / MathF.Max(1, ui.BrushWidth(line, 32))), M.Hex(q.Who != "" ? 0xffd34a : 0xfaf4e4), .5f); } ui.Text(Prompt.Or("E  Skip", "X  Skip"), W - 30, 34, 16, M.Hex(0xfaf4e4, .6f), 1); }
    protected override void Cleanup() { if (Rolling) End(); base.Cleanup(); }
    public override void Demo(string how) { var p = how.Split('-'); if (p[0] == "house") { var h = Sim.Places.First(q => q.Sort == Sort.House); h.Mine = true; Sim.MoveTo(h.At + h.Out * 2); } Play(p[0]); for (int k = 0; k < (p.Length > 1 ? int.Parse(p[1]) : 0); k++) { i++; Go(); } t = now![i].For * .4f; }
}
public readonly record struct Promoted(int Rank);
public sealed partial class Sim { /// A cutscene is running: nothing can hurt you and the usual dials are put away.
    public bool Filming; }

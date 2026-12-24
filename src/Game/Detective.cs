using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Something has been pinched. Search the scene, question four people, and nick the one the clues point to.
public sealed class Detective : Feature
{
    public override string Name => "Detective cases";
    sealed record Trait(string Key, string[] Values, string[] Clues, string[] Says);
    static readonly Trait[] Traits = [
        new("Shoes", ["huge feet", "tiny feet"], ["A footprint the size of a tea tray", "A footprint you could cover with a biscuit"], ["\"Size fourteens, me. They call me Flipper.\"", "\"I buy me shoes in the kids' section. Saves on the VAT.\""]),
        new("Smell", ["chips", "wet dog", "aftershave"], ["The whole place reeks of vinegar", "There's dog hair on everything", "Somebody's drowned this room in aftershave"], ["\"I'd just come from the chippy. I'm always at the chippy.\"", "\"I was walking the whippets. All nine of them.\"", "\"I'd got a date. I'd put a bit of scent on. All right, a pint.\""]),
        new("Hand", ["left-handed", "right-handed"], ["The lock was forced by a left-hander", "The lock was forced by a right-hander"], ["\"Cack-handed, me. Can't use a normal tin opener.\"", "\"I'm right-handed, same as everybody normal.\""]),
        new("Ride", ["the bus", "a bike", "an old van"], ["A bus ticket, stamped that night", "A bicycle clip, still warm", "A puddle of van oil outside"], ["\"I came home on the number nine.\"", "\"I go everywhere on me pushbike.\"", "\"Took the van. She leaks a bit.\""])];
    static readonly (string name, string what, string end)[] Cases = [("The Missing Whippet Trophy", "Somebody's had the Whippet Racing Cup", "It was being used as a fruit bowl."), ("The Pork Scratching Heist", "Four hundred bags of scratchings, gone", "There were eleven bags left. And a stomach pump."), ("The Stolen Bus Stop", "They've had the whole bus stop, sign and all", "It was in their front room. There was a queue."), ("The Phantom Turnip", "The prize turnip has vanished before the show", "It had already been mashed."), ("Who Nicked the Karaoke?", "The karaoke machine's been taken mid-song", "Nobody pressed charges. They said thank you.")];
    static readonly string[] Names = ["Barry Tranter", "Sheila Hodgetts", "Little Kenny", "Nan Willetts", "Duncan Raybould", "Pat Dimmock", "Colin the Fish", "Tracey Boxley"], Deny = ["\"Not me, officer. I was having me tea.\"", "\"I never. Ask our mom.\"", "\"You've got the wrong end of the stick, chick.\"", "\"I've never even been in there.\""];
    public sealed class Suspect { public string Name = ""; public Extra_ Who = null!; public int[] Is = new int[4]; public int Asked; public bool Known(int t) => (Asked & 1 << t) != 0; }
    public sealed class File { public (string name, string what, string end) Case; public Vector2 Scene; public readonly List<(Vector2 at, int trait, bool found)> Clues = new(); public readonly List<Suspect> Suspects = new(); public int Guilty; public int Found => Clues.Count(c => c.found); }
    public File? Open; string line = ""; float lineT, sure; int nearClue = -1; Suspect? near; bool board; int asking;
    public override IEnumerable<(Vector2, int, string)> Marks { get { if (Sim.Duty && Open == null) yield return (Board, 0x5a8cff, "Case board"); if (Open is { } f) { yield return (f.Scene, 0x5a8cff, f.Case.name); foreach (var x in f.Suspects) yield return (x.Who.P.Pos, 0xb0c8ff, x.Name); } } }
    public int Solved => (int)Load("Solved"); bool Ready => Sim.Playing && Sim.Duty && Sim.Job == null && Sim.Race == null && !Sim.Frozen && Sim.Talking == null && Sim.Doing == null; Vector2 Board => Sim.Nick.At + Sim.Nick.Out * 1.2f + M.RightOf(Sim.Nick.Out) * 3.2f;
    public override void Update(float dt)
    {
        board = false; nearClue = -1; near = null; if (lineT > 0) lineT -= dt; if (sure > 0) sure -= dt; if (Open is not { } f) { if (Ready && Car == null && Close(Board, 2.2f)) { board = true; Offer("Take a detective case"); } return; } if (!Sim.Duty) { Shut(); Say("Case dropped"); return; } foreach (var s in f.Suspects) { var p = s.Who.P; if (People.Tumble(p, Sim.Map, dt)) continue; p.Dir = M.Norm(Vector2.Lerp(p.Dir, M.Norm(Player - p.Pos), Close(p.Pos, 8) ? M.Damp(4, dt) : 0)); p.Talk = lineT > 3 && line.StartsWith(s.Name); }
        if (Car != null) return; for (int i = 0; i < f.Clues.Count; i++) if (!f.Clues[i].found && Close(f.Clues[i].at, 1.8f)) { nearClue = i; Offer("Look closer"); return; } if (f.Found == 0) return;
        near = f.Suspects.Where(s => Close(s.Who.P.Pos, 2.4f) && s.Who.P.Down <= 0).MinBy(s => Vector2.Distance(s.Who.P.Pos, Player)); if (near != null) Offer(Next(near) >= 0 ? $"Question {near.Name}" : sure > 0 ? $"Yes, nick {near.Name}!" : $"Arrest {near.Name}");
    }
    /// Only what a clue has pointed at is worth asking about.
    int Next(Suspect s) { foreach (var c in Open!.Clues) if (c.found && !s.Known(c.trait)) return c.trait; return -1; }
    public override bool Use()
    {
        if (board) { Begin(); return true; } if (Open is not { } f) return false; if (nearClue >= 0) { Find(nearClue); return true; } if (near is not { } s) return false; int t = Next(s); if (t >= 0) { s.Asked |= 1 << t; Speak(s, Traits[t].Says[s.Is[t]]); return true; } if (f.Found < f.Clues.Count) { Speak(s, Deny[asking++ % Deny.Length]); Say($"{f.Clues.Count - f.Found} clues still to find"); return true; } if (sure <= 0) { sure = 4; Speak(s, Deny[asking++ % Deny.Length]); return true; } Arrest(s); return true;
    }
    void Speak(Suspect s, string text) { line = $"{s.Name}: {text}"; lineT = 6; Sim.Speak(text, 110 + Array.IndexOf(Names, s.Name) * 17, .9f, .3f, s.Name.Length); }
    public void Find(int i) { var c = Open!.Clues[i]; Open.Clues[i] = (c.at, c.trait, true); line = Traits[c.trait].Clues[Open.Suspects[Open.Guilty].Is[c.trait]] + "."; lineT = 6; Sim.Audio.Ping(); if (Open.Found == Open.Clues.Count) Say("That's every clue. Question them all, then arrest one"); }
    public void Begin()
    {
        for (int tries = 0; tries < 12; tries++)
        {
            if (Sim.Handy(120, 420) is not { } road) continue; var f = new File { Case = Cases[(Solved + tries) % Cases.Length] }; if (Sim.Pavement(road) is not { } v) continue; f.Scene = v.At; for (int k = 0; k < 60 && f.Clues.Count < 3; k++) { var p = f.Scene + M.Fwd(Random(0, M.Tau)) * Random(2, 13); if (Clear(p) && Sim.World.ShellAt(p) == null && Sim.Map.SurfaceAt(p) is not (Surf.Water or Surf.Road) && !Sim.Map.Blocked(f.Scene, p) && f.Clues.All(c => Vector2.Distance(c.at, p) > 4)) f.Clues.Add((p, 0, false)); } if (f.Clues.Count < 3) continue;
            var use = Enumerable.Range(0, 4).OrderBy(_ => Random(0, 1)).Take(3).ToArray(); for (int i = 0; i < 3; i++) f.Clues[i] = (f.Clues[i].at, use[i], false); var who = Names.OrderBy(_ => Random(0, 1)).Take(4).ToArray(); f.Guilty = (int)Random(0, 3.99f); int[] truth = [.. Traits.Select(t => (int)Random(0, t.Values.Length - .01f))];
            for (int i = 0; i < 4; i++) { Vector2? at = null; for (int k = 0; k < 20 && at == null; k++) { var q = Sim.Road_(f.Scene + M.Fwd(i * M.Pi / 2 + Random(-.6f, .6f)) * Random(22, 60)).at; if (Sim.Pavement(q) is { } g && f.Suspects.All(s => Vector2.Distance(s.Who.P.Pos, g.At) > 9) && Vector2.Distance(g.At, f.Scene) < 95) at = g.At; } if (at is not { } a) break; var p = Sim.People.Extra(a, M.Norm(f.Scene - a)); var s = new Suspect { Name = who[i], Who = new(p) }; for (int t = 0; t < 4; t++) s.Is[t] = truth[t]; if (i != f.Guilty) { int wrong = use[(i + (i > f.Guilty ? 0 : 1)) % 3]; s.Is[wrong] = (truth[wrong] + 1) % Traits[wrong].Values.Length; if (Random(0, 1) < .5f) { int w2 = use[(int)Random(0, 2.99f)]; s.Is[w2] = (truth[w2] + 1) % Traits[w2].Values.Length; } } f.Suspects.Add(s); }
            if (f.Suspects.Count < 4) continue; foreach (var s in f.Suspects) Sim.Folk_.Add(s.Who); Open = f; Sim.Doing = Name; line = $"{f.Case.what}. Get to {(Street(f.Scene) is { Length: > 0 } st ? st : "the scene")} and have a look round."; lineT = 9; return;
        }
        Say("Nothing on the board today");
    }
    public void Arrest(Suspect s) { var f = Open!; bool right = f.Suspects.IndexOf(s) == f.Guilty; var c = f.Case; if (right) { Save("Solved", Solved + 1); Sim.Tally("Cases solved", 1); Prize(Sim.Wage(260), "Case closed"); Sim.Earned(5); line = c.end; Sim.Raises(new Headline($"police have cracked the case of {c.name}. {c.end}")); } else { Say($"Wrong one! It was {f.Suspects[f.Guilty].Name}"); line = $"{f.Suspects[f.Guilty].Name} is halfway to Dudley by now."; Sim.Offend(.5f); } lineT = 7; People.Knock(s.Who.P, new(0, 1.5f, 0), 3); Shut(); }
    void Shut() { if (Open is { } f) foreach (var s in f.Suspects) { Sim.Folk_.Remove(s.Who); } Open = null; if (Sim.Doing == Name) Sim.Doing = null; }
    protected override void Cleanup() { Shut(); base.Cleanup(); }
    static MeshBuilder Marker() { var m = new MeshBuilder(); m.Tri(new(-.14f, 0, .08f), new(.14f, 0, .08f), new(0, .30f, 0), M.Hex(0xffd21f), Mat.Solid); m.Tri(new(.14f, 0, -.08f), new(-.14f, 0, -.08f), new(0, .30f, 0), M.Hex(0xffd21f), Mat.Solid); m.Box(new(0, .01f, 0), Vector2.UnitX, .16f, .01f, .10f, M.Hex(0x1f1f24), Mat.Solid, true); return m; }
    static MeshBuilder Stake() { var m = new MeshBuilder(); m.Cylinder(default, new(0, 1.05f, 0), .03f, .03f, 8, M.Hex(0xf2f2ee), Mat.Solid); return m; }
    static MeshBuilder Tape() { var m = new MeshBuilder(); for (int i = 0; i < 10; i++) m.Box(new(-.45f + i * .1f, .92f, 0), Vector2.UnitX, .05f, .045f, .006f, i % 2 == 0 ? M.Hex(0x2a55c8) : M.Hex(0xf4f4f0), Mat.Solid, true); return m; }
    public override void Draw()
    {
        if (Open is not { } f) { if (Ready && Close(Board, 60)) { Hoop(On(Board, .12f), 1, new(.2f, .5f, 1)); Label(On(Board, 2.4f), "Case board", 24); } return; } if (!Close(f.Scene, 160)) { return; }
        for (int i = 0; i < 6; i++) { var a = f.Scene + M.Fwd(i * M.Tau / 6) * 15; var b = f.Scene + M.Fwd((i + 1) * M.Tau / 6) * 15; bool open = Clear(a) && Sim.World.ShellAt(a) == null; if (open) Shape("stake", Stake, a); if (open && Clear(b) && Sim.World.ShellAt(b) == null && !Sim.Map.Blocked(a, b)) { Vector3 p = On(a), q = On(b); var d = q - p; Shape("tape", Tape, Matrix4x4.CreateScale(d.Length(), 1, 1) * Matrix4x4.CreateRotationZ(MathF.Asin(d.Y / d.Length())) * Matrix4x4.CreateRotationY(-MathF.Atan2(d.Z, d.X)) * Matrix4x4.CreateTranslation((p + q) / 2)); } }
        for (int i = 0; i < f.Clues.Count; i++) { Shape("evidence", Marker, f.Clues[i].at, i, 0, null, f.Clues[i].found ? 1 : 1.35f); if (!f.Clues[i].found) Hoop(On(f.Clues[i].at, .06f), .45f + .05f * MathF.Sin(Clock * 4), new(1, .85f, .2f)); } if (f.Found > 0) foreach (var s in f.Suspects) Label(On(s.Who.P.Pos, 2.15f), s.Name, 22);
    }
    public override void Hud(Ui ui)
    {
        if (lineT > 0) Text(line, ScreenWidth / 2, 690, MathF.Min(28, 28 * (ScreenWidth - 520) / MathF.Max(1, ui.BrushWidth(line, 28)))); if (Open is not { } f) return; float x = ScreenWidth - 330, y = 120; int rows = f.Found + (f.Found > 0 ? 4 : 0); ui.Rect(x - 14, y - 10, 330, 66 + f.Found * 26 + (f.Found > 0 ? 4 * 27 + 14 : 0), M.Hex(0xfaf4e4, .94f), 6); uint ink = M.Hex(0x1d1a22), dim = M.Hex(0x6d6470); ui.BrushText(f.Case.name, x, y - 4, MathF.Min(24, 24 * 300 / MathF.Max(1, ui.BrushWidth(f.Case.name, 24))), ink); float dist = Vector2.Distance(f.Scene, Player); ui.Text(dist > 40 ? $"The scene is {dist:0} m away" : $"{f.Found} of {f.Clues.Count} clues found", x, y + 26, 16, dim); y += 54; var g = f.Suspects[f.Guilty];
        foreach (var c in f.Clues) if (c.found) { ui.Text($"They have or smell of: {Traits[c.trait].Values[g.Is[c.trait]]}".Replace("They have or smell of", Traits[c.trait].Key), x, y, 17, ink); y += 26; } if (f.Found == 0) return; y += 8; foreach (var s in f.Suspects) { ui.Text(s.Name, x, y, 17, ink); int k = 0; foreach (var c in f.Clues) if (c.found) { string mark = !s.Known(c.trait) ? "?" : s.Is[c.trait] == g.Is[c.trait] ? "Yes" : "No"; ui.Text(mark, x + 190 + k++ * 42, y, 17, mark == "No" ? M.Hex(0xb03020) : mark == "Yes" ? M.Hex(0x1f7a36) : dim, .5f); } y += 27; }
    }
    public override void Demo(string how) { Sim.Duty = true; Begin(); if (Open is not { } f) return; if (how == "ask") { Find(0); Find(1); f.Suspects[0].Asked = 3 << f.Clues[0].trait; var p = f.Suspects[0].Who.P; Sim.MoveTo(p.Pos + p.Dir * 2); Sim.LookYaw = M.Yaw(-p.Dir); Speak(f.Suspects[0], Traits[f.Clues[0].trait].Says[f.Suspects[0].Is[f.Clues[0].trait]]); f.Suspects[0].Asked |= 1 << f.Clues[0].trait; } else { Sim.MoveTo(f.Scene); Sim.LookYaw = M.Yaw(M.Norm(f.Clues[0].at - f.Scene)); } }
}
public sealed partial class Sim { public void Earned(int points) => Earn(points); }

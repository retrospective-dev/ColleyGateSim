using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// The start of the story, played and not just watched: off the bus, into Nan's house, her letter, her car, and the first run-in with the Grubbs.
public sealed class Arrival : Feature
{
    public enum Part { None, House, Letter, Motor, Spin, Done = 9 }
    public override string Name => "The opening"; public Part Stage { get; private set; } public DoorRef Nans; public Vector2 Spot; public bool Reading; Interior? home; bool near, told; float wait, hint, read; int step = -1; string tip = "";
    public bool On => Stage is > Part.None and < Part.Done;
    static readonly string[] Letter = ["Hello love,", "If you're reading this, I've gone to live in Tenerife", "with Keith from the bingo. Don't tell your mother.", "", "The house is rented, so don't get comfy. But the car's", "yours. She's quick, and she likes a slide.", "", "Mind out for the Grubbs. They've had half the high street", "and they'll have the rest if nobody stops them.", "Beryl will see you right.", "", "Eat something.      Nan x"];

    /// The nearest ordinary house to where the bus stops that can be walked to.
    void Find()
    {
        if (home != null) return; foreach (var d in Sim.World.AllDoors.Where(d => d.Shell.B.k == "house" && d.Door.Edge == d.Shell.B.d && Vector2.Distance(d.At, Sim.Start) is > 22 and < 260 && MathF.Abs(d.Door.Floor - Ground(d.At + d.Out * .8f)) < .35f && !Sim.Places.Any(p => p.Door.Shell == d.Shell)).OrderBy(d => Vector2.Distance(d.At, Sim.Start)))
        {
            var p = d.At + d.Out * 1.2f; if (!Clear(p, .4f) || Sim.Pavement(p) is not { } v || Vector2.Distance(v.At, p) > 24 || Sim.Map.Blocked(p, v.At)) continue; var q = Interior.For(Sim.World, d); if (q.Stuck > 0) continue;
            var room = q.Rooms.Where(r => r.Level == 0).OrderBy(r => r.Use is "living" or "openplan" or "dining" or "kitchen" ? 0 : 1).ThenByDescending(r => Vector2.Distance(r.Mid, d.At)).First(); (Nans, home, Spot) = (d, q, q.Corner(room)); return;
        }
    }
    void To(Part p) { Stage = p; Save("Stage", (int)p); Sim.Opening = On; Sim.Dirty = true; step = -1; wait = 0; told = false; if (Sim.Doing == Name) Sim.Doing = null; }
    public override void Start() { Stage = (Part)(int)Load("Stage"); Sim.Opening = On; }
    public void Begin(bool film = true) { Find(); if (home == null) { To(Part.Done); return; } Sim.MoveTo(Sim.Start); To(Part.House); if (film) Sim.Add_On<Scenes>().Play("arrive"); }
    /// Straight to the first job, for anyone who has seen it.
    public void Skip() { Reading = false; Sim.Seated = false; if (Sim.Job is { Side: true }) Sim.QuitJob(); Sim.Failed = null; To(Part.Done); Say("Beryl has a job for you. Follow the pink dot"); }
    Vector2 Goal => Stage switch { Part.House => Nans.At + Nans.Out * .9f, Part.Letter => Spot, _ => Sim.Mine?.Pos ?? Sim.Kerb };
    string Now_ => Stage switch { Part.House => "Find Nan's house", Part.Letter => "Look for Nan's letter", _ => "Take Nan's car" };
    string Help => Stage switch { Part.House => Prompt.Or("WASD to walk, Shift to run, mouse to look", "Left stick to walk, hold it in to run, right stick to look"), Part.Letter => Sim.Inside ? Prompt.Or("V looks through your own eyes", "Press the right stick to look through your own eyes") : Prompt.Or("E opens the door", "X opens the door"), _ => Prompt.Or("E gets you in", "X gets you in") };
    public override IEnumerable<(Vector2, int, string)> Marks { get { if (Stage is Part.House or Part.Letter) yield return (Nans.At, 0xff4fa0, "Nan's house"); else if (Stage == Part.Motor) yield return (Goal, 0xff4fa0, "Nan's car"); } }
    public override void Update(float dt)
    {
        if (hint > 0) hint -= dt; near = false; if (!On) return; Find(); if (home == null || Sim.Online != null) { To(Part.Done); return; } if (Reading) { Sim.Seated = true; if ((read += dt) > .4f && (Now.Use || Now.Jump)) PutDown(); return; } if (Sim.Filming || !Sim.Playing) return; if (Stage != Part.Spin) Sim.Doing ??= Name;
        switch (Stage)
        {
            case Part.House: if (Close(Nans.At + Nans.Out, 3) || Sim.Inside && Sim.In?.Shell == Nans.Shell) { To(Part.Letter); Sim.Audio.Ping(); } break;
            case Part.Letter: if (Sim.Inside && Sim.In?.Shell == Nans.Shell && Close(Spot, 1.25f)) { near = true; Offer("Read Nan's letter"); } break;
            case Part.Motor: if (Sim.Mine == null || Sim.Mine.Wreck) To(Part.Done); else if (Car != null) { To(Part.Spin); } break;
            case Part.Spin:
                if (Sim.Job is { Side: true } j) { if (j.Step != step) { step = j.Step; Tip(step switch { 0 => Prompt.Or("At speed, steer and tap Space to drift", "At speed, steer and tap A to drift"), 1 => Prompt.Or("Drifting fills your boost. Hold Shift to use it", "Drifting fills your boost. Hold B to use it"), _ => Prompt.Or("Get out. Click to hit, hold right-click to block, and Space while blocking dodges", "Get out. RT hits, LT blocks, and A while blocking dodges") }); } }
                else if (Sim.Failed == null && Sim.Talking == null && !Sim.Frozen && !Sim.Wanted && Sim.Doing == null) { if (told && (wait += dt) < 3) break; told = true; wait = 0; Sim.NansMotor(() => { To(Part.Done); Sim.Add_On<Scenes>().Due = "chapter"; }); }
                break;
        }
    }
    void Tip(string s) { tip = s; hint = 9; }
    public override bool Use()
    {
        if (Reading) return true; if (!near) return false; Reading = true; read = 0; Sim.Seated = true; Sim.Vel = default; Sim.Speak("Hello love. Don't tell your mother.", 215, .8f, .2f, 9); return true;
    }
    void PutDown() { Reading = false; Sim.Seated = false; To(Part.Motor); Say("You've got the keys to Nan's car"); Sim.Audio.Coin(); }
    static MeshBuilder Envelope() { var m = new MeshBuilder(); m.Soft(default, Vector2.UnitX, .21f, .14f, .012f, .012f, M.Hex(0xfaf1da), Mat.Solid); foreach (int k in new[] { -1, 1 }) { m.Tri(new(-.19f * k, .125f, .014f * k), new(0, -.01f, .014f * k), new(.19f * k, .125f, .014f * k), M.Hex(0xe8d8b0), Mat.Solid); m.Blob(new(0, .005f, .016f * k), new(.034f, .034f, .008f), 2, M.Hex(0xc8202c), Mat.Solid); } return m; }
    public override void Draw()
    {
        if (!On || home == null || Sim.Filming) return; if (Stage == Part.House && Close(Goal, 160)) { Hoop(On(Goal, .12f), .9f + .08f * MathF.Sin(Clock * 4), new(1, .3f, .62f)); Label(On(Goal, 2.5f), "Nan's", 26); }
        if (Stage == Part.Letter && Sim.Inside && !Reading) { float y = home.Floors[0]; Shape("envelope", Envelope, Matrix4x4.CreateRotationY(Clock * 1.4f) * Matrix4x4.CreateTranslation(Spot.X, y + 1.05f + .05f * MathF.Sin(Clock * 2.4f), Spot.Y)); Hoop(new(Spot.X, y + .04f, Spot.Y), .5f, new(1, .3f, .62f)); }
        if (Stage == Part.Motor && Sim.Mine is { } v) Label(On(v.Pos, 2.2f), "Nan's car", 26);
    }
    public override void Hud(Ui ui)
    {
        float W = ScreenWidth; uint ink = M.Hex(0x1d1a22), dim = M.Hex(0x6d6470);
        if (Reading)
        {
            float w = 760, h = 560, x = W / 2 - w / 2, y = 450 - h / 2; ui.Rect(0, 0, W, 900, M.Hex(0x15101a, .55f)); ui.Rect(x + 7, y + 9, w, h, M.Hex(0x15101a, .6f), 4); ui.Rect(x, y, w, h, M.Hex(0xfbf3df), 4); for (int i = 0; i < 13; i++) ui.Rect(x + 40, y + 84 + i * 33, w - 80, 1.5f, M.Hex(0x9fb8cc, .5f)); ui.Rect(x + 74, y, 2, h, M.Hex(0xd88a8a, .6f));
            for (int i = 0; i < Letter.Length; i++) ui.Text(Letter[i], x + 92, y + 58 + i * 33, 23, M.Hex(0x23406a)); ui.BrushText(Prompt.Or("E  Take the car keys", "X  Take the car keys"), W / 2, y + h - 52, 28, M.Hex(0xc8202c), .5f); return;
        }
        if (!On || Sim.Filming || Sim.Talking != null || home == null) return; if (hint > 0) { float tw = MathF.Min(ui.BrushWidth(tip, 26) + 60, W - 60); ui.Rect(W / 2 - tw / 2, 678, tw, 46, M.Hex(0xfaf4e4, .94f), 8); ui.BrushText(tip, W / 2, 686, MathF.Min(26, 26 * (tw - 40) / MathF.Max(1, ui.BrushWidth(tip, 26))), ink, .5f); }
        if (Stage == Part.Spin) return; float bw = 560, bx = W / 2 - bw / 2; ui.Rect(bx + 4, 30, bw, 78, M.Hex(0x15101a, .7f), 8); ui.Rect(bx, 26, bw, 78, M.Hex(0xfaf4e4, .96f), 8); float d = Vector2.Distance(Goal, Player); ui.BrushText(Stage == Part.Letter && Sim.Inside || d < 6 ? Now_ : $"{Now_}   {d:0} m", W / 2, 32, 32, ink, .5f); ui.Text(Help, W / 2, 74, 17, dim, .5f);
    }
    protected override void Cleanup() { if (Reading) { Reading = false; Sim.Seated = false; } if (Sim.Doing == Name) Sim.Doing = null; base.Cleanup(); }
    public override void Demo(string how)
    {
        Begin(false); if (how == "house") { Sim.MoveTo(Nans.At + Nans.Out * 9); Sim.LookYaw = Sim.Yaw = M.Yaw(-Nans.Out); return; } if (how is not ("letter" or "read")) return; To(Part.Letter); Sim.OpenDoor(Nans); Sim.Inside = true; var r = home!.Rooms.Where(q => q.Level == 0).MinBy(q => Vector2.Distance(q.Mid, Spot))!; Sim.Pos = Spot + M.Norm(r.Mid - Spot) * 1.1f; Sim.Y = home.Floors[0]; Sim.LookYaw = Sim.Yaw = M.Yaw(M.Norm(Spot - Sim.Pos)); if (how == "read") { near = true; Use(); }
    }
}
public sealed partial class Sim
{
    /// The story has only just begun, so nobody else has work for you yet.
    public bool Opening;
    public void NansMotor(Action won) => Side("Nan's Motor", 40, "They'll be back. With more of them.", [new(Do.Go, "Take Nan's car for a spin up Furlong Lane", Furlong), new(Do.Go, "Bring it back to the high street", Start, 0), new(Do.Brawl, "See off the lads by Nan's house", Start, 0, 2, Who: "LL")], won);
}

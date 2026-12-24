using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

public sealed record Station(string Name, string Host, float Pitch, Func<Song>[] Songs, string[] Titles, string[] Links);

/// The car radio: four stations with their own tunes, presenters and adverts, and news about whatever the player has been up to.
public sealed class Wireless : Feature
{
    public override string Name => "Car radio"; public override int Order => 960; public override bool Online => true;
    public static readonly Station[] Stations = [
        new("Bostin FM", "Big Trev's cousin Kev", 118, [
            () => new(152, "C C F G C Am F G", "0:2:G4 2:2:A4 4:4:C5 10:2:C5 12:4:A4|0:2:G4 4:2:E4 6:6:G4|0:2:A4 2:2:C5 4:4:F5 10:2:E5 12:4:C5|0:4:D5 4:4:B4 8:6:G4"),
            () => new(168, "Em Em Am B Em G Am B", "0:2:E5 4:2:E5 6:4:G5 12:2:F#5 14:2:E5|0:6:B4 8:6:B4|0:2:C5 4:2:C5 6:4:E5 12:4:D5|0:4:D#5 4:4:F#5 8:6:B4")], ["Chips on the Dashboard", "Two Tone Bus Lane"],
            ["That was a proper stomper. This is Bostin FM, louder than your neighbours.", "If you're stuck at Windmill Hill, so am I. I'm looking right at you.", "Shout out to Beryl, who has rung in nine times about her gnomes.", "Bostin FM. We only own three records and we love them."]),
        new("Night Bus Radio", "Velma Voltage", 172, [
            () => new(108, "Am F C G Am F Dm E", "0:8:E5 8:4:C5 12:4:D5|0:12:C5|0:8:G5 8:4:E5 12:4:F5|0:12:D5", 1),
            () => new(118, "Dm Dm A#m C Dm F Gm A", "0:6:D5 8:6:F5|0:10:A5|0:6:G5 8:6:F5|0:10:E5", 1)], ["Neon Precinct", "Last Bus to Halesowen"],
            ["You're on the night bus. It is not really night. I just don't open the curtains.", "That one goes out to everybody driving nowhere in particular.", "Night Bus Radio. Sit back. Not there, that seat's wet."]),
        new("Slipper FM", "Gerald", 96, [
            () => new(78, "F Dm A#m C F Am Gm C", "0:6:A4 8:6:C5|0:12:F5|0:6:D5 8:6:C5|0:10:G4", 2),
            () => new(84, "C Am F G Em Am Dm G", "0:8:E5 10:4:D5|0:12:C5|2:6:A4 8:6:C5|0:10:B4", 2)], ["A Nice Sit Down", "Biscuits at Dusk"],
            ["Lovely. I nearly nodded off. This is Slipper FM.", "Coming up after three, two hours of a kettle.", "If you are driving, please do not relax too much."]),
        new("Foundry Rock", "Mad Dennis", 104, [
            () => new(146, "E E G A E E C D", "0:4:E5 4:4:G5 8:6:A5|0:8:E5 8:4:D5 12:4:B4|0:4:G5 4:4:A5 8:6:B5|0:12:A5", 3),
            () => new(132, "A A D A E D A E", "0:2:A4 2:2:C5 4:4:D5 8:2:D#5 10:4:E5|0:10:A5|0:4:G5 4:4:E5 8:6:D5|0:10:C5", 3)], ["Forged in Overend", "Hammer Time Card"],
            ["ROCK! That's what that was. Rock.", "Foundry Rock! My ears stopped working in 1987!", "The next one goes out to anyone with a van and a grudge!"])];
    static readonly string[] Adverts = [
        "Slick Homes. Why live in a house when you could live in some of one?", "The Merry Puddler. Pints, pies and a carpet you'll remember.", "Hot Coals Grill. If it's not on fire, we'll put it back.", "Trev's Vans. All of them start. Some of them stop.", "Copper Ladle Balti. Bring your own naan. Bring your own nan.",
        "Has your gnome been nicked? You may be entitled to a smaller gnome.", "Wonky Slice Pizza. Round is a state of mind.", "Come to the Pit. Ten rounds, no refunds, free plasters.", "Sharp Side Grooming. Short back and sides. Sides only, on Tuesdays.", "Lost your cat? Our cat? Whose cat is this? Ring Dinah."];
    static readonly string[] Quiet = ["Nothing has happened today. We rang round and checked.", "A man on Colley Lane has finished his fence. It took four years.", "The council says the pothole is now a feature.", "A pigeon got into the chip shop. It has been served.", "Local woman says she preferred it before. Before what, she would not say."];
    int on = -1; float left, caption, volume = .55f; string text = ""; readonly Queue<string> news = new(); Song?[][]? tunes; int track; bool talk; float show; public int Tuned => on; public string Text_ => text; public int Waiting => news.Count; public float Volume { set => volume = value; }
    void Hear(string s) { if (news.Count > 2) news.Dequeue(); news.Enqueue(s); } string Here => Street(Player) is { Length: > 0 } s ? s : "the edge of town";
    string A(Vehicle? v) => v == null ? "somebody on foot" : "somebody in " + ("aeiou".Contains(char.ToLower(v.S.Name[0])) ? "an " : "a ") + v.S.Name.ToLowerInvariant();
    public override void Start()
    {
        on = (int)Load("station", 0); On<WantedChanged>(w => { if (w.Level == 1) Hear($"Police are chasing {A(Car)} near {Here}. Stay indoors, or stand well back and film it."); else if (w.Level == 3) Hear($"Every police car in the area is now at {Here}. If you were planning a burglary elsewhere, now is good."); else if (w.Level == 0) Hear($"Officers have lost {A(Car)} near {Here}. They are blaming the hill."); });
        On<Nicked>(n => Hear($"Somebody has been nicked on {Here} and fined £{n.Fine}. Their mother is not angry, just disappointed.")); On<RaceDone>(r => Hear(r.Place == 1 ? $"Residents have complained about a street race. The winner of the {r.Name} was described as very quick." : $"Tyre marks have been found all along the {r.Name}. Whoever came {Sim.Ordinal(r.Place)} should practise."));
        On<CarDestroyed>(c => Hear($"A {c.Car.S.Name.ToLowerInvariant()} has blown up on {Here}. The fire brigade brought marshmallows.")); On<JobDone>(j => Hear($"Neighbours say a stranger has sorted out that business they're calling {j.Name}. Nobody got a name.")); On<GnomeFound>(g => Hear($"Another golden gnome has turned up. That makes {g.Total}. Collectors are beside themselves."));
        On<Headline>(h => Hear(h.Text));
    }
    public string Bulletin() { string s = news.Count > 0 ? news.Dequeue() : Quiet[Random_(Quiet.Length)]; return "News. " + s; } int Random_(int n) => System.Random.Shared.Next(n);
    void Speech(string s, float pitch) { text = s; caption = Voice.Length(s) + .6f; Sim.Speak(s, pitch, .8f, .25f, on + 5, true); }
    /// Next station, with a gap at the end for switched off.
    public void Turn() { on = on + 1 >= Stations.Length ? -1 : on + 1; Save("station", on); show = 3; left = 0; talk = false; Sim.Audio.Hush = true; caption = 0; text = ""; Sim.Audio.Click(); }
    public override void Update(float dt)
    {
        show -= dt; caption -= dt; var a = Sim.Audio; if (Now.Radio && Driving) Turn(); a.Radio = Driving && on >= 0 && Car is { Wreck: false } ? volume : 0; if (!Driving) { if (caption > 0) { caption = 0; a.Hush = true; left = MathF.Min(left, 8); } return; } if (on < 0) { a.Airing = null; return; }
        if (tunes == null) tunes = Stations.Select(s => new Song?[s.Songs.Length]).ToArray(); var st = Stations[on]; if ((left -= dt) > 0) return;
        if (!talk && a.Airing != null && a.Airing == tunes[on][track]) { talk = true; string s = Random_(3) switch { 0 => Adverts[Random_(Adverts.Length)], 1 => st.Links[Random_(st.Links.Length)], _ => Bulletin() }; if (news.Count > 0) s = Bulletin(); Speech(s, st.Pitch); left = Voice.Length(s) + 1; return; }
        talk = false; track = (track + 1) % st.Songs.Length; a.Airing = tunes[on][track] ??= st.Songs[track](); left = 48; if (show <= 0) show = 3;
    }
    public override void Hud(Ui ui)
    { if (Sim.Doing != null || Sim.Race != null || Sim.Wanted) return;
        if (!Driving) return; if (show > 0) { Text(on < 0 ? "Radio off" : Stations[on].Name, ScreenWidth / 2, 96, 38, M.Hex(0xffd21f)); if (on >= 0) Text(Stations[on].Titles[track % Stations[on].Titles.Length], ScreenWidth / 2, 138, 22); }
        if (caption > 0 && Sim.Captions && on >= 0) { string s = Stations[on].Host + ": " + text; float size = MathF.Min(20, 20 * (ScreenWidth - 620) / MathF.Max(1, ui.BrushWidth(s, 20))); Text(s, ScreenWidth / 2, 828, MathF.Max(size, 13)); }
    }
    public override void Stop() { Sim.Audio.Radio = 0; Sim.Audio.Airing = null; }
}
/// Something worth a mention on the local news.
public readonly record struct Headline(string Text);

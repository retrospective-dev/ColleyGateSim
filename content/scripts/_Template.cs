// Copy this file, drop the underscore from the name and save it: the game picks it up straight away.
// Every time you save, the script is swapped while you play. Mistakes are shown on screen with the line number.
// F4 lists everything that is running and lets you switch it on and off.

public class MyScript : Script
{
    public override string Name => "My script";

    // Lower numbers run earlier. The game's own systems use 100 to 1000.
    public override int Order => 5000;

    int crashes;

    // Once, when it loads.
    public override void Start()
    {
        Say("My script is running");

        // Listen for things that happen. Also: Drifted, CarEntered, CarLeft, CarDestroyed, PersonHit,
        // WantedChanged, Nicked, RaceDone, JobDone, GnomeFound.
        On<Crashed>(c => crashes++);
    }

    // Every frame. dt is the time since the last one, in seconds.
    public override void Update(float dt)
    {
        if (Pressed("G")) Pay(10);
        if (Pressed("J")) AddCar(CarKind.Buggy, Player + new Vector2(5, 0));
    }

    // Every frame, to put things in the world. Also: Ball, Hoop, Post, Model, Label.
    public override void Draw()
    {
        if (Shop("Vintage Gamer") is { } door) Hoop(On(door, 2.6f), .5f, new(1, .8f, .1f), upright: true);
    }

    // Every frame, on top of the picture.
    public override void Hud(Ui ui) => Text($"Crashes: {crashes}", ScreenWidth / 2, 20, 28);

    // The E key. Return true if you dealt with it, so nothing else does.
    public override bool Use() => false;

    // Keep values when you save the file and the script is swapped.
    public override void Keep(Dictionary<string, object> memory) => memory["crashes"] = crashes;
    public override void Recall(Dictionary<string, object> memory) => crashes = (int)memory["crashes"];

    // When it is switched off or swapped. Cars and people you added are cleared away for you.
    public override void Stop() { }
}

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// One of the game's own add-ons. It has everything a script has, and is compiled in.
public abstract partial class Feature : Script
{
    /// The buttons being pressed this frame.
    protected Controls Now => Sim.Pressing;
    /// Nothing else is going on, so something new can start.
    protected bool Free => Sim.Playing && Sim.Job == null && Sim.Race == null && !Sim.Wanted && !Sim.Frozen && !Sim.Duty && !Sim.Cabbing && Sim.Talking == null && Sim.Doing == null;
    protected bool Close(Vector2 at, float r) => Vector2.DistanceSquared(at, Player) < r * r;
    protected void Prize(int pounds, string what) { if (pounds > 0) { Pay(pounds); Sim.Dirty = true; } Say(pounds > 0 ? $"{what}. £{pounds:n0}" : what); }
    /// A line at the bottom that says what the use button would do.
    protected void Offer(string what) => Host_.App?.Ask(what);
    /// Puts itself on show for a screenshot.
    public virtual void Demo(string how) { }
    GameHost Host_ => (GameHost)Host;
}

public sealed partial class Sim
{
    public void Raises<T>(T what) where T : notnull => Modules.Raise(what); public Controls Pressing => now; /// The name of whichever add-on has the player's attention, if one does.
    public string? Doing; public readonly List<Feature> Features = new();
    /// Loaded once, after the built-in systems. Each one stands alone: take a line out and the rest still work.
    void AddOns() { foreach (var f in new Feature[] { new Chatter(), new Wireless(), new Deliveries(), new Trials(), new Derby(), new Pursuit(), new Choppers(), new Detective(), new Routines(), new Events(), new PubGames(), new Looks(), new Scenes(), new Arrival(), new Mates(), new Finds(), new Tales(), new Homes_(), new Heists(), new Chopshop(), new Together() }) { Features.Add(f); Modules.Add(f); } }
    public T Add_On<T>() where T : Feature => Features.OfType<T>().First();
    /// Somebody says something out loud. Lines are mumbled to the rhythm of the words.
    public void Speak(string text, float pitch, float vol, float force = .3f, int seed = 1, bool radio = false) { if (vol < .01f) return; var a = Audio; Task.Run(() => a.Speak(Voice.Say(text, pitch, force, 1, seed), vol, radio)); }
}
public sealed partial class App { string ask = ""; internal void Ask(string s) => ask = s; }

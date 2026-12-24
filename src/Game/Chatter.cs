using System.Numerics;
using System.Runtime.CompilerServices;
using Bostin;
namespace ColleyGate.Game;

/// What people shout: when they are hit, scared, squaring up, or just passing the time of day.
public sealed class Chatter : Feature
{
    public override string Name => "Voices"; public override int Order => 950; public override bool Online => true;
    static readonly string[] Ow = ["Ow!", "Oof!", "Me back!", "Yow daft lump!", "Me good coat!", "Gerroff!", "Right on the hip!", "That's assault, that!", "Ooh, me knees!", "I've just had that ironed!"], Scared = ["Leg it!", "Aaargh!", "Flippin' 'eck!", "Help!", "He's off his head!", "Not me!", "Run, our kid!", "I want me mom!"],
        Hello = ["Ow bist?", "Alright, mate?", "Morning!", "Tara a bit!", "Nice day for it.", "Yow lost?", "Bostin' day, ay it?", "Mind the bins.", "Is that a new coat?", "Have you seen the price of chips?"], Tough = ["Come 'ere!", "Yow'm having it!", "Think you're hard?", "Big mistake, pal!", "Hold still!"], Beaten = ["I give up!", "Me mom's gonna kill me!", "Not the face!", "Alright, alright!"], Law = ["Stop right there!", "Police! Stand still!", "Oi! You!"], Me = ["Ow!", "Oof!", "Gah!", "Argh!"], Dodged = ["Oi! Watch it!", "Learn to drive!", "I'm walking here!", "Yow maniac!"], Grudge = ["Oh no. Not you again.", "That's him! That's the one!", "I remember you.", "Keep away from me!"];
    sealed class Mind { public bool Down, Scared; public float Next; public string? Line; public float T; }
    readonly ConditionalWeakTable<People.Ped, Mind> minds = new(); readonly List<(People.Ped p, Mind m)> saying = new(); float hp = 100, any; public int Said; public string Last = "";
    static float Pitch(People.Ped p) => p.Grubb ? 88 + p.Seed % 1 * 25 : 105 + (p.Seed * 37 % 1 + p.Style % 3 * .4f) * 85;
    public void Shout(People.Ped p, string line, float force) { var m = minds.GetOrCreateValue(p); m.Line = line; m.T = 2.2f; m.Next = 5; any = .22f; Said++; Last = line; saying.RemoveAll(q => q.p == p); if (saying.Count > 3) saying.RemoveAt(0); saying.Add((p, m)); float d = Vector2.Distance(p.Pos, Player); Sim.Speak(line, Pitch(p), M.Clamp(1.15f - d / 26, 0, 1) * (.35f + force * .5f), force, (int)(p.Seed * 100)); }
    static string Any(string[] l) => l[System.Random.Shared.Next(l.Length)];
    public override void Update(float dt)
    {
        any -= dt; for (int i = saying.Count - 1; i >= 0; i--) if ((saying[i].m.T -= dt) <= 0) saying.RemoveAt(i); var me = Player;
        foreach (var p in (Sim.Inside ? Sim.Indoors : Sim.People.All).Concat(Sim.Police.Officers.Select(o => o.P)).Concat(Sim.Heavies.Select(h => h.P)))
        {
            float d = Vector2.DistanceSquared(p.Pos, me); if (d > 26 * 26) continue; var m = minds.GetOrCreateValue(p); m.Next -= dt; bool down = p.Down > 0, scared = p.Fear > 0; string? line = null; float force = .8f;
            if (down && !m.Down) { line = Any(p.Grubb ? Beaten : Ow); m.Next = 0; } else if (any <= 0 && m.Next <= 0 && !down)
            {
                if (scared && !m.Scared) line = Any(Driving && d < 60 ? Dodged : Sim.Grudge(p) ? Grudge : Scared); else if (p.Grubb) line = Random(0, 1) < dt * .45f ? Any(Tough) : null; else if (p.Officer) line = Sim.Wanted && Random(0, 1) < dt * .5f ? Any(Law) : null; else if (!scared && d < 12 && !Driving && Random(0, 1) < dt * .35f) { line = Any(Hello); force = .2f; }
            }
            m.Down = down; m.Scared = scared; if (line != null) Shout(p, line, force);
        }
        if (Sim.Hp < hp - 4 && Sim.Hp > 0) Sim.Speak(Any(Me), 128, .5f, .8f, 3); hp = Sim.Hp;
    }
    public override void Draw() { if (Sim.Captions) foreach (var (p, m) in saying) Label(new(p.Pos.X, (Sim.Inside ? Sim.Y : Ground(p.Pos)) + 2.05f * p.Scale + p.Lift, p.Pos.Y), m.Line!, 21); }
}

public sealed partial class Sim
{
    public bool Captions = true;
    /// Has this person got a reason to remember the player? Filled in by the daily routines.
    public Func<People.Ped, bool> Remembers = _ => false; public bool Grudge(People.Ped p) => Remembers(p);
}

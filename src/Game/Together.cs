using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Things to do with other people: races, police chases and jobs from the story. The host runs them and everybody else is told.
public sealed class Together : Feature
{
    public override string Name => "Playing together"; public override bool Online => true; public override int Order => 900;
    public enum What { None, Race, Chase, Job } enum Note : byte { Ask = 1, Begin, Step, Got, Taken, Ram, Finish, Placed, End, Life, Quit }
    public What On_; public int Pick_, Stage, Hunted = -1; public float Clock_, Count, T, Life = 100, Net, Held; public Path? Way; float end, lap; public float D; int gate; float ending; string title = "", result = ""; float resultT;
    public readonly List<Vector2> Things = new(); public Vector2 Goal; public readonly List<(int who, float t)> Order_ = new(); readonly Dictionary<int, float> far = new(); Wheelman? target; Driver? dr; float ramIn, wayT; readonly List<float> gates = new(); bool sent;
    const int Ghost = 200; const float ChaseTime = 150; public Vehicle? Target => target?.V ?? (O?.Others.TryGetValue(Ghost, out var g) == true ? g.Car : null);
    Online? O => Sim.Online; bool Host_ => O is { IsHost: true }; int Me => O?.Me ?? 0; string Who(int id) => id == Me ? "You" : O!.Others.TryGetValue(id, out var q) ? q.Name : "Somebody";
    /// The jobs from the story that work with several people.
    public static readonly int[] Shared = [.. Enumerable.Range(0, Sim.Jobs.Length).Where(i => Sim.Jobs[i].Steps.All(s => s.What is Do.Go or Do.Collect or Do.Wreck))];
    Job Job_ => Sim.Jobs[Pick_]; public Step Now_ => Job_.Steps[Math.Min(Stage, Job_.Steps.Length - 1)];
    static Writer W(Note n) => new Writer().U8((int)n); void Tell(Writer w) => O!.Tell(w.ToArray()); void Ask(Writer w) => O!.Ask(w.ToArray());
    IEnumerable<(int id, Vector2 at, Vehicle? car)> Everyone() { yield return (Me, Player, Car); foreach (var o in O!.Others.Values) if (o.Seen && o.Id != Ghost) yield return (o.Id, o.Now.Pos, o.Car); }

    // ---- picking something
    public void Menu() => Show(new("Play together", () =>
    {
        var l = new List<Pick>(); if (On_ != What.None) { l.Add(new("Stop this", title, true, () => { Shut(); Ask(W(Note.Quit)); })); return l; }
        l.Add(new("Police chase", O!.Others.Count == 0 ? "Needs two" : "", O.Others.Count > 0, () => Go(What.Chase, 0), null, "One of you runs. Everybody else has two and a half minutes")); foreach (var (d, i) in Sim.Races.Select((d, i) => (d, i)).Take(8)) l.Add(new(d.Name, "Race", true, () => Go(What.Race, i), null, d.Where)); foreach (int j in Shared) l.Add(new(Sim.Jobs[j].Name, "Job", true, () => Go(What.Job, j), null, Sim.Jobs[j].Steps[0].Text)); return l;
    }, null, "Just driving about"));
    void Go(What w, int i) { if (Listing) Shut(); Ask(W(Note.Ask).U8((int)w).U8(i)); }
    public void Start_(What w, int i) => Go(w, i);

    // ---- the host's side
    void Begin(What w, int i)
    {
        if (On_ != What.None || w == What.Chase && O!.Others.Count == 0 || w == What.None || w == What.Race && i >= Sim.Races.Length || w == What.Job && !Shared.Contains(i)) return; O!.Relax(6); var ids = Everyone().Select(e => e.id).ToArray(); int run = w == What.Chase ? ids[(int)Random(0, ids.Length - .01f)] : 255;
        Vector2 at = default, dir = default; if (w == What.Chase) { (at, dir) = Sim.Road_(Player); } var m = W(Note.Begin).U8((int)w).U8(i).U8(run).V2(at).V2(dir).U8(ids.Length); foreach (int id in ids) m.U8(id); Tell(m); if (w == What.Job) Next(0);
    }
    void Next(int step)
    {
        if (target != null) { Sim.Wheelmen.Remove(target); target = null; dr = null; } if (step >= Job_.Steps.Length) { Finish(true, Job_.After); return; } var s = Job_.Steps[step]; var list = new List<Vector2>(); var goal = s.To == default ? default : Sim.Road_(s.To).at; float time = 0; int crew = Everyone().Count();
        if (s.What == Do.Collect) { for (int k = 0; k < 400 && list.Count < Math.Min(24, s.N + (crew - 1) * 3); k++) { var p = Sim.Road_(goal + M.Fwd(k * 2.4f) * (12 + k * 3)).at; if (list.All(q => Vector2.Distance(p, q) > 14) && Sim.Map.Push(p, 1.2f) == Vector2.Zero) list.Add(p); } time = 60 + Vector2.Distance(Player, goal) / 7 + list.Count * 9; } else if (s.What == Do.Go) time = 60 + Vector2.Distance(Player, goal) / 5;
        else if (s.What == Do.Wreck) { var (at, d) = Sim.Road_(Sim.Handy(60, 140) ?? Player + new Vector2(80, 0)); var v = new Vehicle(Models.Spec(s.Kind), at, M.Yaw(d), new(.95f, .95f, .94f)) { Boost = 1 }; v.Snap(Sim.Map); dr = new(v) { Top = 17 }; target = new(v, (dt, o) => dr!.Think(dt, null, o)) { Crew = true }; Sim.Wheelmen.Add(target); time = 240; Net = 70 + 45 * crew; }
        var m = W(Note.Step).U8(step).V2(goal).F(time).F(Net).U8(list.Count); foreach (var p in list) m.V2(p); Tell(m);
    }
    void Finish(bool won, string text) => Tell(W(Note.End).U8(won ? 1 : 0).Str(text.Length > 90 ? text[..90] : text));
    /// Something a player has told the host.
    internal void FromPlayer(int id, ref Reader r)
    {
        switch ((Note)r.U8())
        {
            case Note.Ask: { int w = r.U8(), i = r.U8(); if (w <= 3) Begin((What)w, i); break; }
            case Note.Quit: if (On_ != What.None) Finish(false, $"{Who(id)} called it off".Replace("You called", "The host called")); break;
            case Note.Got: { int step = r.U8(); var p = r.V2(); int k = Things.FindIndex(q => Vector2.Distance(q, p) < .5f); if (On_ != What.Job || step != Stage || k < 0 || Everyone().FirstOrDefault(e => e.id == id) is var e && Vector2.Distance(e.at, p) > 30) break; Tell(W(Note.Taken).U8(id).V2(p)); if (Things.Count == 0) Next(Stage + 1); break; }
            case Note.Ram: { float f = M.Clamp(r.F(), 0, 30); if (On_ != What.Job || target is not { } t || Everyone().FirstOrDefault(q => q.id == id) is var e && Vector2.Distance(e.at, t.V.Pos) > 25) break; Net -= f * 1.6f; t.V.Hp = M.Clamp(Net / 115 * 100, 1, 100); Tell(W(Note.Life).F(Net)); if (Net <= 0) { Sim.Explode(t.V); Next(Stage + 1); } break; }
            case Note.Finish: { float t = r.F(); if (On_ != What.Race || Order_.Any(o => o.who == id)) break; Tell(W(Note.Placed).U8(id).F(t)); break; }
        }
    }
    // ---- everybody's side
    internal void FromHost(ref Reader r)
    {
        switch ((Note)r.U8())
        {
            case Note.Begin:
                {
                    Clear_(); On_ = (What)r.U8(); Pick_ = r.U8(); Hunted = r.U8(); var at = r.V2(); var dir = r.V2(); int n = r.U8(), slot = 0; for (int i = 0; i < n; i++) if (r.U8() == Me) slot = i; Count = 4; T = 0; sent = false; if (Listing) Shut(); title = On_ switch { What.Race => Sim.Races[Pick_].Name, What.Chase => "Police chase", _ => Job_.Name };
                    if (On_ == What.Race) { var l = Sim.Lay(Sim.Races[Pick_])!.Value; Way = l.path; lap = l.lap; end = l.path.Len - 12; for (float g = Game.Race.Grid + 60; g < end - 30; g += 110) gates.Add(g); gates.Add(end); D = Game.Race.Grid - 3 - slot / 2 * 7; var p = Way.Pos(D, out var d); Put(p + M.RightOf(d) * (slot % 2 == 0 ? -1.6f : 1.6f), d); }
                    else if (On_ == What.Chase) { bool run = Hunted == Me; if (M.Norm(dir) == default) dir = Vector2.UnitY; if (!run) { var b = Sim.Road_(at - dir * 45 - dir * slot * 7); Put(b.at + M.RightOf(b.dir) * (slot % 2 * 3 - 1.5f), Vector2.Dot(b.dir, dir) < 0 ? -b.dir : b.dir, CarKind.Police); } else Put(at, dir); Clock_ = ChaseTime; Say(run ? "Run for it!" : $"Stop {Who(Hunted)}!"); }
                    else { Count = 0; Say(title); } break;
                }
            case Note.Step: { Stage = r.U8(); Goal = r.V2(); Clock_ = r.F(); Net = Life = r.F(); Things.Clear(); for (int n = r.U8(); n > 0; n--) Things.Add(r.V2()); Way = null; wayT = 0; Say(Now_.Text); break; }
            case Note.Taken: { int id = r.U8(); var p = r.V2(); Things.RemoveAll(q => Vector2.Distance(q, p) < .5f); if (id == Me) Sim.Audio.Ping(); Say($"{Who(id)} got one. {Things.Count} left"); break; }
            case Note.Life: Life = r.F(); break;
            case Note.Placed: { int id = r.U8(); Order_.Add((id, r.F())); if (id != Me) Say($"{Who(id)} finished {Sim.Ordinal(Order_.Count)}"); break; }
            case Note.End: { bool won = r.U8() == 1; result = r.Str(); resultT = 7; int pay = 0; if (On_ == What.Race) { int at = Order_.FindIndex(o => o.who == Me); pay = at < 0 ? 0 : Sim.Races[Pick_].Prize / (at + 1); } else if (On_ == What.Chase) pay = won == (Hunted == Me) ? 200 : 40; else if (won) pay = Job_.Prize; if (pay > 0) { Pay(pay); Sim.Dirty = true; result += $"  £{pay}"; } if (won) Sim.Audio.Coin(); Clear_(); break; }
        }
    }
    /// Sat in a car on the spot, facing that way.
    void Put(Vector2 p, Vector2 d, CarKind? kind = null)
    {
        if (Sim.Car is { } old && (kind != null && old.S.Kind != kind || old.Wreck)) { old.Vel = default; if (!Sim.Exit()) Sim.Car = null; } if (Sim.Car == null) { var v = new Vehicle(Models.Spec(kind ?? CarKind.Nova), p, M.Yaw(d), kind == CarKind.Police ? new(.95f, .95f, .96f) : Sim.PaintOf(CarKind.Nova)); Sim.Enter(v); } var c = Sim.Car!; c.Pos = p; c.Yaw = M.Yaw(d); c.Vel = default; c.W = 0; c.Drift = 0; c.Hp = 100; c.Boost = .5f; c.Snap(Sim.Map); Sim.LookYaw = c.Yaw;
    }
    void Clear_() { On_ = What.None; Things.Clear(); Order_.Clear(); gates.Clear(); far.Clear(); Way = null; gate = 0; D = Held = ending = 0; Stage = 0; Hunted = -1; if (target != null) { Sim.Wheelmen.Remove(target); target = null; dr = null; } }
    public override void Update(float dt)
    {
        if (resultT > 0) resultT -= dt; if (O == null) { if (On_ != What.None) Clear_(); if (Listing) Shut(); return; } if (Browse(dt)) return; if (Pressed("G") || Car == null && Now.Horn && On_ == What.None) { Menu(); return; } ramIn -= dt;
        if (Host_ && target is { } tv) { O.Extra = (Ghost, new() { InCar = true, Kind = tv.V.S.Kind, Colour = tv.V.Colour, Pos = tv.V.Pos, Y = tv.V.Y, Yaw = tv.V.Yaw, CarYaw = tv.V.Yaw, Pitch = tv.V.Pitch, Roll = tv.V.Roll, Steer = tv.V.Steer, Spin = M.Wrap(tv.V.Spin % M.Tau), Vel = tv.V.Vel, Braking = tv.V.Braking }); if (dr!.P == null || dr.D > dr.P.Len - 25 || dr.Idle > 6) { var to = Sim.RandomRoad(); if (to != null && Sim.Roads.Go(tv.V.Pos, to.Pos(1, out _), tv.V.F) is { Len: > 60 } w) dr.Follow(w); } } else O.Extra = null;
        if (On_ == What.None) return; if (Count > 0) { float was = Count; Count -= dt; if (MathF.Ceiling(was) != MathF.Ceiling(Count) && Count < 3) Sim.Audio.Beep(Count <= 0 ? 1320 : 660); if (Car is { } c) { c.Vel = default; c.W = 0; } return; } T += dt;
        if (On_ == What.Race) Racing(dt); else if (On_ == What.Chase) Chasing(dt); else Working(dt);
    }
    float Along(Vector2 p, float from, float back, float fwd) { float bd = 1e9f, b = from; for (float s = MathF.Max(0, from - back); s < MathF.Min(Way!.Len, from + fwd); s += 2) { float d = Vector2.DistanceSquared(Way.Pos(s, out _), p); if (d < bd) { bd = d; b = s; } } return bd < 1600 ? b : from; }
    public int Place { get { int n = 1; foreach (var o in O!.Others.Values) if (o.Id != Ghost && (Order_.Any(q => q.who == o.Id) && !Order_.Any(q => q.who == Me) || far.GetValueOrDefault(o.Id) > D)) n++; return Order_.FindIndex(q => q.who == Me) is >= 0 and var i ? i + 1 : n; } }
    void Racing(float dt)
    {
        if (Way == null) return; foreach (var o in O!.Others.Values) if (o.Seen && o.Id != Ghost) far[o.Id] = Along(o.Now.Pos, far.GetValueOrDefault(o.Id, Game.Race.Grid - 3), 5, 45); float next = gate < gates.Count ? gates[gate] : end; D = MathF.Min(Along(Player, D, 20, 45), next + 25);
        if (gate < gates.Count && Close(Way.Pos(next, out _), 13)) { gate++; Sim.Audio.Beep(980); } if (gate >= gates.Count && !sent) { sent = true; Ask(W(Note.Finish).F(T)); }
        if (Host_ && Order_.Count > 0 && ((ending += dt) > 45 || Order_.Count >= Everyone().Count())) { if (ending > 45 || ending > 2) Finish(true, $"{Who(Order_[0].who).Replace("You", Sim.Online!.MyName)} wins"); }
    }
    void Chasing(float dt)
    {
        Clock_ -= dt; if (!Host_) return; var all = Everyone().ToList(); int hi = all.FindIndex(e => e.id == Hunted); if (hi < 0) { Finish(false, "They've gone home"); return; } var h = all[hi]; bool stuck = (h.car?.Speed ?? 0) < 4.5f && all.Any(e => e.id != Hunted && Vector2.Distance(e.at, h.at) < 10); Held = stuck ? Held + dt : MathF.Max(0, Held - dt); string who = Hunted == Me ? O!.MyName : Who(Hunted); if (Held > 2.2f) Finish(false, $"{who} is nicked"); else if (Clock_ <= 0) Finish(true, $"{who} got away");
    }
    void Working(float dt)
    {
        var s = Now_; Clock_ -= dt; if (Host_ && Clock_ <= 0) { Finish(false, "Out of time"); return; } if (s.What == Do.Collect) foreach (var p in Things.ToArray()) if (Close(p, Driving ? 4.2f : 2.4f) && ramIn <= 0) { ramIn = .15f; Ask(W(Note.Got).U8(Stage).V2(p)); break; }
        if (s.What == Do.Go && Host_ && Everyone().Any(e => Vector2.Distance(e.at, Goal) < 9 && (e.car?.Speed ?? 0) < 9)) { Next(Stage + 1); return; }
        if (s.What == Do.Wreck && Target is { } t && Car is { } c && ramIn <= 0) { float near = 1e9f; for (int i = 0; i < c.Circles; i++) for (int k = 0; k < t.Circles; k++) near = MathF.Min(near, Vector2.Distance(c.Circle(i), t.Circle(k)) - c.Rad - t.Rad); float hit = (c.Vel - t.Vel).Length(); if (near < .25f && hit > 3.5f) { ramIn = .7f; Sim.Show(FxKind.Pow, Sim.On((c.Pos + t.Pos) / 2, 1.6f), default, 1.2f, "WALLOP!"); Sim.Audio.Thud(.5f); Ask(W(Note.Ram).F(hit)); } }
        if ((wayT -= dt) <= 0) { wayT = 1.5f; var to = Aim(); Way = to is { } g ? Sim.Roads.Go(Player, g) : null; }
    }
    public Vector2? Aim() => On_ switch { What.Race => gate < gates.Count ? Way?.Pos(gates[gate], out _) : null, What.Chase => Hunted == Me ? null : O!.Others.TryGetValue(Hunted, out var h) ? h.Now.Pos : null, What.Job => Now_.What switch { Do.Collect => Things.Count == 0 ? null : Things.MinBy(p => Vector2.DistanceSquared(p, Player)), Do.Wreck => Target?.Pos, _ => Goal }, _ => null };
    public override void Draw()
    {
        if (On_ == What.None || O == null) return; if (On_ == What.Race && Way != null && gate < gates.Count) { var p = Way.Pos(gates[gate], out var d); Hoop(On(p, 2), 5, new(1, .7f, .1f), true, M.Yaw(d)); } if (On_ != What.Job) return; if (Now_.What == Do.Collect) foreach (var p in Things) if (Close(p, 220)) { Shape("shared thing", Homes_.GnomeShape, p, Clock * 2, .25f + .12f * MathF.Sin(Clock * 3 + p.X), null, 2); Hoop(On(p, .1f), 1.2f, new(1, .22f, .55f)); } if (Now_.What == Do.Go) Hoop(On(Goal, .15f), 5, new(1, .22f, .55f)); if (Target is { } t) Label(new(t.Pos.X, t.Y + 2.8f, t.Pos.Y), "Hit it!", 28);
    }
    public override void Hud(Ui ui)
    {
        if (List != null) { DrawList(ui); return; } if (O == null) return; float W = ScreenWidth; uint white = M.Hex(0xffffff), gold = M.Hex(0xffd34a); void Big(string s, float y, float size, uint c) { ui.BrushText(s, W / 2 + 2, y + 3, size, M.Hex(0x15101a), .5f); ui.BrushText(s, W / 2, y, size, c, .5f); } if (resultT > 0) Big(result, 210, MathF.Min(64, 64 * (W - 100) / MathF.Max(1, ui.BrushWidth(result, 64))), gold);
        if (On_ == What.None) { if (resultT <= 0) ui.Text(Prompt.Or("G  Play together", "Horn on foot  Play together"), W - 26, 60, 17, white, 1); return; } if (Count > 0) Big(Count > 3 ? "Ready" : $"{MathF.Ceiling(Count)}", 260, 120, gold); static string Time(float t) => $"{(int)MathF.Max(0, t) / 60}:{(int)MathF.Max(0, t) % 60:00}";
        if (On_ == What.Race) { Big($"{Sim.Ordinal(Place)} of {O.Others.Count(q => q.Key != Ghost) + 1}", 20, 46, white); ui.Text(Time(T), W / 2, 76, 22, white, .5f); } else if (On_ == What.Chase) { Big(Hunted == Me ? "Get away!" : $"Stop {Who(Hunted)}!", 20, 40, gold); ui.Text(Time(Clock_), W / 2, 70, 26, white, .5f); if (Held > .1f) { ui.Rect(W / 2 - 90, 106, 180, 12, M.Hex(0x15101a), 5); ui.Rect(W / 2 - 88, 108, 176 * M.Clamp(Held / 2.2f, 0, 1), 8, M.Hex(0xff3a2a), 4); } }
        else { Big(Now_.Text + (Now_.What == Do.Collect ? $"  {Things.Count} left" : ""), 20, 36, gold); ui.Text(Time(Clock_), W / 2, 66, 24, Clock_ < 20 ? M.Hex(0xff5a3a) : white, .5f); if (Now_.What == Do.Wreck) { ui.Rect(W / 2 - 122, 98, 244, 14, M.Hex(0x15101a), 5); ui.Rect(W / 2 - 120, 100, 240 * M.Clamp(Life / 205, 0, 1), 10, M.Hex(0xff3a2a), 4); } }
    }
    public override IEnumerable<(Vector2, int, string)> Marks { get { if (O == null) yield break; if (Way != null && On_ != What.Chase) for (float k = 10; k < MathF.Min(Way.Len - (On_ == What.Race ? D : 0), 400); k += 14) yield return (Way.Pos((On_ == What.Race ? D : 0) + k, out _), 0xff9fcc, ""); foreach (var q in Everyone().Where(q => q.id != Me)) yield return (q.at, On_ == What.Chase && q.id == Hunted ? 0xff3030 : 0x3fc0ff, Who(q.id)); if (Aim() is { } a) yield return (a, 0xff4fa0, ""); foreach (var t in Things) yield return (t, 0xff4fa0, ""); } }
    protected override void Cleanup() { Clear_(); if (List != null) { List = null; Sim.Seated = false; Sim.Doing = null; } base.Cleanup(); }
}

using System.Diagnostics;
using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Everything others need to draw a player.
public struct PlayerState
{
    public Vector2 Pos; public float Y, Yaw, Phase, Walk; public bool Run, InCar, Lights, Braking; public CarKind Kind; public Vector3 Colour; public float CarYaw, Pitch, Roll, Steer, Spin; public Vector2 Vel;
    static int B(float v, float r) => Math.Clamp((int)MathF.Round((v / r + 1) * 127.5f), 0, 255); static float R(int b, float r) => (b / 127.5f - 1) * r;
    public readonly void Write(Writer w)
    {
        w.U8((Run ? 1 : 0) | (InCar ? 2 : 0) | (Lights ? 4 : 0) | (Braking ? 8 : 0)).V2(Pos).F(Y).Angle(Yaw);
        if (InCar) w.U8((int)Kind).U8((int)(Colour.X * 255)).U8((int)(Colour.Y * 255)).U8((int)(Colour.Z * 255)).Angle(CarYaw).U8(B(Pitch, .7f)).U8(B(Roll, .7f)).U8(B(Steer, .8f)).Angle(Spin).F(Vel.X).F(Vel.Y); else w.Angle(Phase).U8(Math.Clamp((int)(Walk * 100), 0, 255));
    }
    public static PlayerState Read(ref Reader r)
    {
        int f = r.U8(); var s = new PlayerState { Run = (f & 1) != 0, InCar = (f & 2) != 0, Lights = (f & 4) != 0, Braking = (f & 8) != 0, Pos = r.V2(), Y = r.F(), Yaw = r.Angle() };
        if (s.InCar) { int k = r.U8(); if (k >= Models.Specs.Length) throw new InvalidDataException("vehicle"); s.Kind = (CarKind)k; s.Colour = new(r.U8() / 255f, r.U8() / 255f, r.U8() / 255f); s.CarYaw = r.Angle(); s.Pitch = R(r.U8(), .7f); s.Roll = R(r.U8(), .7f); s.Steer = R(r.U8(), .8f); s.Spin = r.Angle(); s.Vel = r.V2(); } else { s.Phase = r.Angle(); s.Walk = r.U8() / 100f; } return s;
    }
    public static PlayerState Of(Sim s) => s.Car is { } c ? new() { Pos = c.Pos, Y = c.Y, Yaw = c.Yaw, InCar = true, Kind = c.S.Kind, Colour = c.Colour, CarYaw = c.Yaw, Pitch = c.Pitch, Roll = c.Roll, Steer = c.Steer, Spin = M.Wrap(c.Spin % M.Tau), Vel = c.Vel, Braking = c.Braking, Lights = s.Headlights } : new() { Pos = s.Pos, Y = s.Y, Yaw = s.Yaw, Phase = M.Wrap(s.Phase % M.Tau), Walk = s.Grounded ? s.Walk : .6f, Run = s.Vel.Length() > 3.4f };
    public static PlayerState Lerp(PlayerState a, PlayerState b, float t)
    {
        if (a.InCar != b.InCar || Vector2.DistanceSquared(a.Pos, b.Pos) > 400) return t < .5f ? a : b; static float An(float x, float y, float t) => x + M.Wrap(y - x) * t; var o = b; o.Pos = Vector2.Lerp(a.Pos, b.Pos, t); o.Y = M.Lerp(a.Y, b.Y, t); o.Yaw = An(a.Yaw, b.Yaw, t); o.CarYaw = An(a.CarYaw, b.CarYaw, t); o.Phase = An(a.Phase, b.Phase, t); o.Spin = An(a.Spin, b.Spin, t); o.Walk = M.Lerp(a.Walk, b.Walk, t); o.Pitch = M.Lerp(a.Pitch, b.Pitch, t); o.Roll = M.Lerp(a.Roll, b.Roll, t); o.Steer = M.Lerp(a.Steer, b.Steer, t); return o;
    }
}
public sealed class Remote { public int Id; public string Name = ""; public readonly List<(double t, PlayerState s)> Buffer = new(); public PlayerState Now; public bool Seen; public Vehicle? Car; internal double Budget = 60, Checked; internal double Grace; internal PlayerState Last; internal bool Has; public Getup Look = new(); }

/// Playing together. The host keeps the roll of players, the state of parked vehicles, the time and the weather, and checks how fast everyone moves.
public sealed class Online : IDisposable
{
    public const int Port = 27750; const uint Version = 4; const double Delay = .1; enum Msg : byte { Name = 1, Left, Take, Park, Eject, Correct, State, All, Door, Look, Play }
    readonly Sim sim; readonly NetHost? host; readonly NetClient? client; readonly string name; readonly Stopwatch clock = Stopwatch.StartNew(); double nextSend; public readonly Dictionary<int, Remote> Others = new(); readonly Dictionary<int, int> drivers = new(); readonly Dictionary<int, byte[]> moved = new(); bool welcomed; readonly Dictionary<(int, int), bool> doors = new(); readonly byte[] look; /// One more car that the host drives, shown to everybody.
    public (int id, PlayerState s)? Extra; public string MyName => name; Together Fun => sim.Add_On<Together>();
    public bool IsHost => host != null; public int Me => client?.Link.Id ?? 0; public bool Connecting => client?.Link.State == LinkState.Connecting; public string? Ended => client?.Link.State == LinkState.Closed ? client.Link.Reason : null; public int Ping => client == null ? 0 : (int)(client.Link.Rtt * 1000); public int BoundPort => host?.Port ?? 0; public double Loss { set { if (host != null) host.Loss = value; if (client != null) client.Loss = value; } } public int Corrections;
    static string Clean(string s) { s = new string(s.Where(c => !char.IsControl(c)).Take(16).ToArray()).Trim(); return s == "" ? "Player" : s; }
    Online(Sim s, string name) { sim = s; this.name = Clean(name); s.Online = this; look = LookMsg(0, s.Look.Pack()); }
    public static Online Host(Sim s, string name, int port = Port) => new(s, name, new NetHost(port, Version));
    public static Online Join(Sim s, string name, string address) { var (h, p) = Parse(address); return new(s, name, new NetClient(h, p, Version, new Writer().Str(Clean(name)).Str(s.Project.Fingerprint()).ToArray())); }
    public static (string, int) Parse(string a) { a = a.Trim(); int c = a.LastIndexOf(':'); return c > 0 && int.TryParse(a[(c + 1)..], out int p) && p is > 0 and < 65536 ? (a[..c], p) : (a, Port); }
    Online(Sim s, string n, NetHost h) : this(s, n)
    {
        host = h; Quiet(); h.Admit = hi => { try { var r = new Reader(hi); r.Str(); return r.Str() == sim.Project.Fingerprint() ? null : "Your content folder is different from the host's. Copy theirs and try again."; } catch (InvalidDataException) { return "Bad greeting"; } }; h.Joined = (l, hi) =>
        {
            string nm; try { var r = new Reader(hi); nm = Clean(r.Str()); } catch (InvalidDataException) { nm = "Player"; } var q = new Remote { Id = l.Id, Name = nm, Checked = Now }; l.Reliable(Named(0, name)); foreach (var o in Others.Values) l.Reliable(Named(o.Id, o.Name)); foreach (var (v, d) in drivers) l.Reliable(new Writer().U8((int)Msg.Take).U16(v).U8(d).Span); foreach (var m in moved.Values) l.Reliable(m); foreach (var (k, open) in doors) if (open) l.Reliable(DoorMsg(k.Item1, k.Item2, true)); l.Reliable(look); foreach (var o in Others.Values) l.Reliable(LookMsg(o.Id, o.Look.Pack()));
            Others[l.Id] = q; l.User = q; Everyone(Named(l.Id, nm), l); sim.Say(nm + " joined");
        };
        h.Gone = l => { if (l.User is not Remote q) return; Others.Remove(q.Id); foreach (var (v, _) in drivers.Where(d => d.Value == q.Id).ToArray()) Leave(v, q.Last, null); Everyone(new Writer().U8((int)Msg.Left).U8(q.Id).ToArray(), null); sim.Say($"{q.Name} left"); };
        h.Message = FromClient;
    }
    Online(Sim s, string n, NetClient c) : this(s, n) { client = c; c.Message = FromHost; }
    double Now => clock.Elapsed.TotalSeconds; static byte[] Named(int id, string n) => new Writer().U8((int)Msg.Name).U8(id).Str(n).ToArray(); void Everyone(byte[] m, Link? but) { foreach (var l in host!.Links) if (l != but) l.Reliable(m); }
    /// Traffic and pedestrians are different on every computer, so they stay away while playing together.
    void Quiet() { sim.Traffic.Target = 0; sim.People.Target = 0; sim.Traffic.Cars.Clear(); sim.People.All.Clear(); }

    // ---- vehicles: the host decides who has which
    static byte[] ParkMsg(int id, CarKind k, Vector3 col, Vector2 p, float yaw) => new Writer().U8((int)Msg.Park).U16(id).U8((int)k).U8((int)(col.X * 255)).U8((int)(col.Y * 255)).U8((int)(col.Z * 255)).V2(p).Angle(yaw).ToArray();
    static byte[] TakeMsg(int id, int who) => new Writer().U8((int)Msg.Take).U16(id).U8(who).ToArray();
    void Leave(int id, PlayerState s, Link? from) { drivers.Remove(id); if (!s.InCar) return; var m = ParkMsg(id, s.Kind, s.Colour, s.Pos, s.CarYaw); moved[id] = m; Everyone(m, from); sim.PlaceVehicle(id, s.Kind, s.Colour, s.Pos, s.CarYaw); }
    public void Took(Vehicle v) { if (v.Id < 0) return; if (host != null) { drivers[v.Id] = 0; moved.Remove(v.Id); Everyone(TakeMsg(v.Id, 0), null); } else client!.Link.Reliable(TakeMsg(v.Id, Me)); }
    public void Parked(Vehicle v) { if (v.Id < 0) return; var m = ParkMsg(v.Id, v.S.Kind, v.Colour, v.Pos, v.Yaw); if (host != null) { drivers.Remove(v.Id); moved[v.Id] = m; Everyone(m, null); } else client!.Link.Reliable(m); }

    // ---- doors, faces and things to do together
    static byte[] DoorMsg(int shell, int n, bool open) => new Writer().U8((int)Msg.Door).U16(shell).U8(n).U8(open ? 1 : 0).ToArray();
    static byte[] LookMsg(int id, int[] v) { var w = new Writer().U8((int)Msg.Look).U8(id); foreach (int x in v) w.U8(x + 1); return w.ToArray(); }
    static Getup ReadLook(ref Reader r) { var v = new List<int>(); while (r.Left > 0 && v.Count < 13) v.Add(r.U8() - 1); return Getup.From(v); }
    /// The player has opened or shut a door.
    public void Door(DoorRef d, bool open) { int n = Array.IndexOf(sim.World.AllDoorsOf(d.Shell).Select(q => q.Door).ToArray(), d.Door); if (n < 0) return; doors[(d.Shell.Id, n)] = open; var m = DoorMsg(d.Shell.Id, n, open); if (host != null) Everyone(m, null); else client!.Link.Reliable(m); }
    /// A building somebody else has opened stays open for anyone who walks up to it.
    void Doors_() { if (sim.Car != null || sim.In != null) return; foreach (var ((id, n), open) in doors) { if (!open || !shells.TryGetValue(id, out var sh)) continue; var d = sim.World.AllDoorsOf(sh).ElementAtOrDefault(n); if (d.Shell != null && Vector2.Distance(d.At, sim.Pos) < 18) { sim.OpenDoor(d); return; } } }
    Dictionary<int, Shell> shells => all ??= sim.World.Shells.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First()); Dictionary<int, Shell>? all;
    void Swing(int id, int n, bool open) { doors[(id, n)] = open; if (sim.In is { } q && q.Shell.Id == id) { var d = sim.World.AllDoorsOf(q.Shell).ElementAtOrDefault(n); foreach (var l in q.Doors) if (d.Door != null && l.Ref.Door == d.Door) l.Want = open; } }
    /// From the host to every player, the host included.
    public void Tell(byte[] b) { if (host == null) return; Everyone([(byte)Msg.Play, .. b], null); var r = new Reader(b); Fun.FromHost(ref r); }
    /// From a player to the host.
    public void Ask(byte[] b) { if (host != null) { var r = new Reader(b); Fun.FromPlayer(0, ref r); } else client!.Link.Reliable([(byte)Msg.Play, .. b]); }
    /// Lets everybody be moved about by the game for a moment.
    public void Relax(double secs) { foreach (var o in Others.Values) o.Grace = Now + secs; }
    double doorT;

    void FromClient(Link l, byte[] d)
    {
        var q = (Remote)l.User!; var r = new Reader(d); switch ((Msg)r.U8())
        {
            case Msg.State:
                {
                    var s = PlayerState.Read(ref r); double t = Now; float max = s.InCar ? 75 : 9; q.Budget = Math.Min(q.Budget + (t - q.Checked) * max, 40 + max); q.Checked = t; float step = q.Has ? Vector2.Distance(s.Pos, q.Last.Pos) : 0;
                    if (step > q.Budget && t > q.Grace || MathF.Abs(s.Pos.X) > sim.Map.HX || MathF.Abs(s.Pos.Y) > sim.Map.HZ || MathF.Abs(s.Y - sim.Map.Ground(s.Pos)) > 40) { Corrections++; l.Reliable(new Writer().U8((int)Msg.Correct).V2(q.Last.Pos).Span); break; }
                    q.Budget = Math.Max(0, q.Budget - step); q.Last = s; q.Has = true; Add(q, s); break;
                }
            case Msg.Door: { int id = r.U16(), n = r.U8(); bool open = r.U8() == 1; if (!shells.TryGetValue(id, out var sh) || sim.World.AllDoorsOf(sh).ElementAtOrDefault(n) is not { Shell: not null } dr || Vector2.Distance(dr.At, q.Last.Pos) > 12) break; Swing(id, n, open); Everyone(DoorMsg(id, n, open), l); break; }
            case Msg.Look: { r.U8(); q.Look = ReadLook(ref r); Everyone(LookMsg(q.Id, q.Look.Pack()), l); break; }
            case Msg.Play: Fun.FromPlayer(q.Id, ref r); break;
            case Msg.Take: { int id = r.U16(); if (drivers.TryGetValue(id, out int who) && who != q.Id || drivers.Any(x => x.Value == q.Id && x.Key != id)) { l.Reliable(new Writer().U8((int)Msg.Eject).U16(id).Span); break; } drivers[id] = q.Id; moved.Remove(id); sim.RemoveVehicle(id); Everyone(TakeMsg(id, q.Id), l); break; }
            case Msg.Park:
                {
                    int id = r.U16(), k = r.U8(); var col = new Vector3(r.U8() / 255f, r.U8() / 255f, r.U8() / 255f); var p = r.V2(); float yaw = r.Angle(); if (k >= Models.Specs.Length || !drivers.TryGetValue(id, out int who) || who != q.Id || q.Has && Vector2.Distance(p, q.Last.Pos) > 20) break;
                    Leave(id, new() { InCar = true, Kind = (CarKind)k, Colour = col, Pos = p, CarYaw = yaw }, l); break;
                }
        }
    }
    void FromHost(byte[] d)
    {
        var r = new Reader(d); switch ((Msg)r.U8())
        {
            case Msg.Name: { int id = r.U8(); string n = Clean(r.Str()); if (id != Me) { Others[id] = new() { Id = id, Name = n }; if (welcomed) sim.Say(n + " joined"); } break; }
            case Msg.Left: if (Others.Remove(r.U8(), out var g)) sim.Say(g.Name + " left"); break;
            case Msg.Take: { int id = r.U16(); if (r.U8() != Me) sim.RemoveVehicle(id); break; }
            case Msg.Park: { int id = r.U16(), k = r.U8(); var c = new Vector3(r.U8() / 255f, r.U8() / 255f, r.U8() / 255f); var p = r.V2(); if (k < Models.Specs.Length) sim.PlaceVehicle(id, (CarKind)k, c, p, r.Angle()); break; }
            case Msg.Eject: sim.Eject(r.U16()); break;
            case Msg.Door: { int id = r.U16(), n = r.U8(); Swing(id, n, r.U8() == 1); break; }
            case Msg.Look: { int id = r.U8(); var g2 = ReadLook(ref r); if (Others.TryGetValue(id, out var q)) q.Look = g2; break; }
            case Msg.Play: Fun.FromHost(ref r); break;
            case Msg.Correct: { var p = r.V2(); sim.MoveTo(p); Corrections++; break; }
            case Msg.All:
                { float hour = r.F(); int w = r.U8(); if (MathF.Abs(hour - sim.Sky.Hour) > .03f) sim.Sky.Hour = hour % 24; if (w != sim.Weather) sim.SetWeather(Math.Clamp(w, 0, 2)); while (r.Left > 0) { int id = r.U8(); var s = PlayerState.Read(ref r); if (id == 200) { extraAt = Now; if (!Others.ContainsKey(200)) Others[200] = new() { Id = 200, Name = "" }; } if (Others.TryGetValue(id, out var q)) Add(q, s); } break; }
        }
    }
    void Add(Remote q, PlayerState s) { q.Buffer.Add((Now, s)); if (q.Buffer.Count > 40) q.Buffer.RemoveAt(0); }
    double extraAt; public void Update()
    {
        if (client != null && Others.ContainsKey(200) && Now - extraAt > 1) Others.Remove(200); if (Now > doorT) { doorT = Now + .3; Doors_(); }
        double t = Now; host?.Poll(t); client?.Poll(t); if (client?.Link.State == LinkState.Connected && !welcomed) { welcomed = true; Quiet(); sim.Say("Connected"); client.Link.Reliable(look); if (sim.Car != null) Took(sim.Car); }
        if (t >= nextSend)
        {
            nextSend = t + 1 / 30.0; var me = PlayerState.Of(sim); if (client?.Link.State == LinkState.Connected) { var w = new Writer().U8((int)Msg.State); me.Write(w); client.Link.Unreliable(w.Span); }
            if (host != null) foreach (var l in host.Links) { var w = new Writer().U8((int)Msg.All).F(sim.Sky.Hour).U8(sim.Weather).U8(0); me.Write(w); foreach (var o in Others.Values) if (o.Id != l.Id && o.Has) { w.U8(o.Id); o.Last.Write(w); } if (Extra is { } x) { w.U8(x.id); x.s.Write(w); } l.Unreliable(w.Span); }
        }
        foreach (var q in Others.Values)
        { // draw others slightly in the past, between two known positions
            var b = q.Buffer; if (b.Count == 0) continue; double at = t - Delay; while (b.Count > 2 && b[1].t <= at) b.RemoveAt(0); q.Now = b.Count == 1 || at <= b[0].t ? b[0].s : PlayerState.Lerp(b[0].s, b[1].s, (float)Math.Min((at - b[0].t) / Math.Max(b[1].t - b[0].t, 1e-3), 1)); q.Seen = true; var n = q.Now;
            if (!n.InCar) q.Car = null; else { if (q.Car == null || q.Car.S.Kind != n.Kind) q.Car = new(Models.Specs[(int)n.Kind], n.Pos, n.CarYaw, n.Colour); var c = q.Car; c.Colour = n.Colour; c.Pos = n.Pos; c.Vel = n.Vel; c.Y = n.Y; c.Yaw = n.CarYaw; c.Pitch = n.Pitch; c.Roll = n.Roll; c.Steer = n.Steer; c.Spin = n.Spin; c.Braking = n.Braking; }
        }
    }
    public void Dispose() { host?.Dispose(); client?.Dispose(); if (sim.Online == this) sim.Online = null; }
}

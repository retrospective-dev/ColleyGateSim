using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// One of the player's cars: what it costs, or 0 for one that has to be won.
public sealed record Deal(CarKind Kind, string Name, int Price, Vector3 Paint, string Blurb)
{
    public int Repair => Price == 0 ? Kind == CarKind.Nova ? 0 : 150 : Math.Max(15, Price / 8);
}
public sealed class Booth { public Vector2 At, Out, Drop; public float DropYaw; }
/// Something left on the pavement to drive through. 0 crate, 1 wheelie bin, 2 traffic cone.
public sealed class Junk { public Vector2 At; public float Yaw, Gone; public int Kind; }
public struct Loose { public Vector3 At, Vel, Col; public int Kind; }

/// Phone boxes, the cars you can ring for, and the change you find on the way.
public sealed partial class Sim
{
    public static readonly Deal[] Deals = [
        new(CarKind.Nova, "The Supernova", 0, new(.96f, .96f, .95f), "Weighs nothing, turns on a sixpence, free to fix"), new(CarKind.Hatch, "Little Red", 120, new(.86f, .10f, .08f), "Small, honest and easy to park"), new(CarKind.MilkFloat, "Two Pints", 90, new(.92f, .96f, .98f), "Goes nowhere fast. Clinks a lot"),
        new(CarKind.Mini, "Nipper", 150, new(.10f, .55f, .30f), "Tiny, light and full of beans"), new(CarKind.Estate, "Sunday Best", 200, new(.20f, .42f, .62f), "Room for the dog and the wallpaper"), new(CarKind.Saloon, "The Rep", 260, new(.42f, .45f, .52f), "Quick, comfy and wants to sell you a kitchen"),
        new(CarKind.Van, "White Lightning", 300, new(.95f, .95f, .94f), "Own the outside lane"), new(CarKind.IceCream, "Ninety-Nine", 420, new(.98f, .95f, .86f), "Heavy, tough and covered in sprinkles"), new(CarKind.Buggy, "Mudlark", 550, new(1.0f, .55f, .05f), "Happier on grass than on tarmac"),
        new(CarKind.Pickup, "The Gaffer", 650, new(.12f, .30f, .62f), "Hard as nails, climbs anything"), new(CarKind.Bus, "Last Bus", 800, new(.72f, .07f, .10f), "Eleven tons. Everyone gets out of the way"), new(CarKind.Muscle, "Bostin' Brute", 1000, new(.98f, .42f, .04f), "Loud, wide and always sideways"),
        new(CarKind.Sports, "Flash", 1300, new(.98f, .80f, .08f), "Sharp steering, big wing"), new(CarKind.HotRod, "Hot Pot", 1600, new(.10f, .10f, .14f), "All engine and no roof. Breaks easily"), new(CarKind.Rocket, "Chainmaker", 0, new(.12f, .72f, .92f), "Win every race and it's yours"), new(CarKind.Moped, "Chip Runner", 110, new(.10f, .62f, .72f), "Fits down any gap. Smells of vinegar"), new(CarKind.Motorbike, "Our Kid", 900, new(.86f, .12f, .10f), "Boost lifts the front wheel. Hang on")];
    public static readonly Vector3[] Sprays = [default, new(.90f, .10f, .08f), new(1.0f, .50f, .05f), new(1.0f, .84f, .10f), new(.24f, .72f, .20f), new(.08f, .62f, .70f), new(.10f, .30f, .85f), new(.52f, .16f, .70f), new(.98f, .42f, .66f), new(.96f, .96f, .94f), new(.10f, .10f, .12f)];
    public static Deal DealFor(CarKind k) => Deals.First(d => d.Kind == k);
    public readonly HashSet<CarKind> Owned = [CarKind.Nova], Broken = new(); public readonly HashSet<string> Won = new(); public readonly Dictionary<CarKind, int> Spray = new();
    public readonly List<Booth> Booths = new(); public readonly List<Junk> Junks = new(); public readonly List<Loose> Bits = new(); public Vehicle? Mine; public Booth? Calling;
    /// Lets the vehicle key change what you are driving, as it does online.
    public bool FreeSwap;
    public Vector3 PaintOf(CarKind k) => Spray.TryGetValue(k, out int i) && i > 0 && i < Sprays.Length ? Sprays[i] : DealFor(k).Paint;

    void PlaceBooths()
    {
        var r = new Random(77); foreach (float gap in new[] { 330f, 230f })
            for (int t = 0; t < 5000 && Booths.Count < 14; t++)
            { // the first goes near the start, the rest spread out
                bool first = Booths.Count == 0; var e = Map.Edges[r.Next(Map.Edges.Length)]; if (!e.Drivable || e.v <= 0 || e.Len < 34 || e.Rank > 4) continue; var path = new Path(e.Pts); float s = 8 + (float)r.NextDouble() * (e.Len - 26); var c = path.Pos(s, out var d); if (first && t < 4800 && (Vector2.Distance(c, Start) is < 12 or > 90)) continue; if (MathF.Abs(c.X) > Map.HX - 90 || MathF.Abs(c.Y) > Map.HZ - 90) continue;
                var left = -M.RightOf(d); var p = c + left * (e.w / 2 + e.v - .45f); if (Map.Push(p, .62f) != Vector2.Zero || Map.SurfaceAt(p) == Surf.Road || World.NearDoor(p, Map.Ground(p), 2.6f) != null || Vector2.Distance(p, Start) < 6 || Booths.Any(b => Vector2.Distance(b.At, p) < gap)) continue;
                var q = path.Pos(s + 6, out var qd); var drop = q - M.RightOf(qd) * (e.w / 2 - 1.15f); if (Map.SurfaceAt(drop) != Surf.Road || Map.Push(drop, 1.2f) != Vector2.Zero) continue; Booths.Add(new() { At = p, Out = -left, Drop = drop, DropYaw = M.Yaw(qd) });
            }
    }
    void PlaceJunk()
    {
        var r = new Random(58); for (int t = 0; t < 9000 && Junks.Count < 260; t++)
        {
            var e = Map.Edges[r.Next(Map.Edges.Length)]; if (!e.Drivable || e.v <= 0 || e.Len < 24) continue; float s = 6 + (float)r.NextDouble() * (e.Len - 12); var path = new Path(e.Pts); int kind = r.Next(10) is var z && z < 4 ? 0 : z < 8 ? 1 : 2, n = kind == 1 ? 1 + r.Next(3) : 2 + r.Next(3);
            for (int i = 0; i < n; i++) { var c = path.Pos(MathF.Min(s + i * .95f, e.Len - 2), out var d); var p = c - M.RightOf(d) * (e.w / 2 + (kind == 2 ? .35f : e.v * .72f)); if (Map.Push(p, .42f) != Vector2.Zero || Map.SurfaceAt(p) == Surf.Road || World.NearDoor(p, Map.Ground(p), 1.8f) != null || Vector2.Distance(p, Start) < 4 || Booths.Any(b => Vector2.Distance(b.At, p) < 2.5f)) continue; Junks.Add(new() { At = p, Yaw = M.Yaw(d) + ((float)r.NextDouble() - .5f) * .5f, Kind = kind }); }
        }
    }
    public Booth? BoothHere() { if (!Playing || Car != null || Inside || Race != null || Frozen || Talking != null) return null; foreach (var b in Booths) if (Vector2.DistanceSquared(b.At, Pos) < 1.75f * 1.75f) return b; return null; }

    public enum Ring { Ok, Short, Locked }
    /// What choosing this car would do: nothing to pay, a price, or a repair.
    public (string what, int cost) Quote(Deal d) => !Owned.Contains(d.Kind) ? d.Price == 0 ? ("Win it", 0) : ("Buy", d.Price) : Broken.Contains(d.Kind) ? ("Repair", d.Repair) : ("Drive", 0);
    /// Pays if need be and has the car brought round. The last one goes home.
    public Ring Call(Deal d, Booth b)
    {
        var (what, cost) = Quote(d); if (what == "Win it") { Say("Win every race to get this one"); return Ring.Locked; } if (Cash < cost) { Say($"You need £{cost - Cash} more"); Audio.Click(); return Ring.Short; }
        Cash -= cost; Owned.Add(d.Kind); Broken.Remove(d.Kind); SendHome(); var spec = Models.Spec(d.Kind); var p = b.Drop; var f = M.Fwd(b.DropYaw);
        foreach (float s in new[] { 0f, 5, -9, 10, -14, 15 }) { var q = b.Drop + f * s; if (Map.SurfaceAt(q) != Surf.Road || Map.Push(q, spec.Wid / 2) != Vector2.Zero || ParkedNear(q, 14).Any(v => Vector2.Distance(v.Pos, q) < (v.S.Len + spec.Len) / 2)) continue; p = q; break; }
        foreach (var t in Traffic.Cars.ToArray()) if (Vector2.Distance(t.V.Pos, p) < (t.V.S.Len + spec.Len) / 2 + 1) Traffic.Take(t);
        var car = new Vehicle(spec, p, b.DropYaw, PaintOf(d.Kind)); Refit(car); car.Snap(Map); Park(car); Mine = car; Audio.Coin(); Say(what switch { "Buy" => $"{d.Name} is yours!", "Repair" => $"{d.Name}, good as new", _ => $"{d.Name} is outside" }); return Ring.Ok;
    }
    void SendHome() { if (Mine is not { } v || v == Car) return; Unpark(v); loose.Remove(v); fuses.RemoveAll(x => x.v == v); Wrecks.RemoveAll(x => x.v == v); Mine = null; }
    /// Called when any car goes up.
    void Lost(Vehicle v) { if (v == loaner) loaner = null; if (v == Mine) { Broken.Add(v.S.Kind); Mine = null; var d = DealFor(v.S.Kind); Say(d.Repair > 0 ? $"{d.Name} is a write-off. £{d.Repair} to fix" : $"{d.Name} is a write-off"); } else if (Playing && Vector2.Distance(v.Pos, Focus) < 45) Coins(v.Pos, 12 + rnd.Next(14)); }
    public void WonRace(string name) { if (!Won.Add(name) || Won.Count < Races.Length || !Owned.Add(CarKind.Rocket)) return; Say("Every race won! Ring for the Chainmaker"); Audio.Coin(); }

    /// Bits fly off as a car is knocked about.
    void Shed(Vehicle v, float was)
    {
        foreach (var (at, kind) in new[] { (72f, 0), (48f, 1), (24f, 0) }) if (was > at && v.Hp <= at && Bits.Count < 40)
            for (int i = 0; i < 2; i++) { float a = (float)rnd.NextDouble() * M.Tau; Bits.Add(new() { At = new(v.Pos.X + v.F.X * v.S.Len * .4f, v.Y + .8f, v.Pos.Y + v.F.Y * v.S.Len * .4f), Vel = new(v.Vel.X * .7f + MathF.Cos(a) * 3, 4 + 2 * (float)rnd.NextDouble(), v.Vel.Y * .7f + MathF.Sin(a) * 3), Col = v.Colour, Kind = 4 + (kind + i) % 2 }); }
    }
    public int Smashed;
    void Smash(Junk j, Vector2 push)
    {
        j.Gone = 100; Smashed++; Tally("Smashed", 1); Bits.Add(new() { At = On(j.At, .5f), Vel = new(push.X, 3.5f + MathF.Min(push.Length() * .25f, 5), push.Y), Kind = j.Kind, Col = new(j.Yaw, 0, 0) }); int n = j.Kind switch { 0 => 3 + rnd.Next(5), 1 => 1 + rnd.Next(4), _ => 1 }; for (int i = 0; i < Math.Min(n, 5); i++) { float a = i * 2.4f; Bits.Add(new() { At = On(j.At, .7f), Vel = new(push.X * .5f + MathF.Cos(a) * 2.4f, 5 + i * .5f, push.Y * .5f + MathF.Sin(a) * 2.4f), Kind = 3 }); }
        Coins(j.At, n); Audio.Thud(.28f);
    }
    void Clutter(float dt)
    {
        foreach (var j in Junks)
        {
            if (j.Gone > 0) { j.Gone -= dt; if (j.Gone <= 0 && Vector2.DistanceSquared(j.At, Focus) < 90 * 90) j.Gone = 5; continue; } if (!Playing || Inside || Vector2.DistanceSquared(j.At, Focus) > 49) continue;
            if (Car is { } v) { if (v.Speed > 2) for (int i = 0; i < v.Circles; i++) if (Vector2.DistanceSquared(v.Circle(i), j.At) < (v.Rad + .32f) * (v.Rad + .32f)) { Smash(j, v.Vel * .85f + M.Norm(j.At - v.Pos) * 2); break; } }
            else { var d = Pos - j.At; float q = d.Length(); if (q < .58f && q > .001f) Pos += d / q * (.58f - q); }
        }
    }
    bool KickJunk(Vector2 f, float reach) { foreach (var j in Junks) { var d = j.At - Pos; if (j.Gone > 0 || d.Length() > reach || Vector2.Dot(M.Norm(d), f) < .4f) continue; Smash(j, f * 7); return true; } return false; }
}

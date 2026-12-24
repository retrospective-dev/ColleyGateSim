using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// A car driven by one of the add-ons. Think returns throttle and steering.
public sealed class Wheelman(Vehicle v, Func<float, IEnumerable<Vehicle>, (float, float)> think) { public readonly Vehicle V = v; public readonly Func<float, IEnumerable<Vehicle>, (float, float)> Think = think; public bool Crew = true, Boost; public Vector3? Shirt; }
/// A person moved by one of the add-ons. Walk goes from 0 to 1.5.
public sealed class Extra_(People.Ped p) { public readonly People.Ped P = p; public float Walk; public bool Run, Up, Guard, Aim, Sit; public int Gun; public float Punch; public float? High; }

public sealed partial class Sim
{
    public readonly List<Wheelman> Wheelmen = new(); public readonly List<Extra_> Folk_ = new(); /// Computer-driven cars hurt each other when they hit.
    public bool Knocks;
    public void SideJob(string name, int prize, string after, Step[] steps, Action? won = null, Action? lost = null, Vector3 paint = default) => Side(name, prize, after, steps, won, lost, paint);
    /// A spot on the roads between those two distances away, never near a school.
    public Vector2? Handy(float least, float most) => Somewhere(least, most) is { } p ? RoadAt(p).at : null; public (Vector2 at, Vector2 dir) Road_(Vector2 p) => RoadAt(p); public Local? Pavement(Vector2 near) => Verge(near);
    public void Best_On(string what, float v) => Best_(what, v); public void Clear_(Vector2 at) => Tidy(at);
}
public abstract partial class Script { /// Seconds since the game started, for things that bob about.
    protected static float Clock => (float)(Environment.TickCount64 % 10_000_000) / 1000; }

public sealed partial class App
{
    readonly Dictionary<string, InstancedMesh> props = new();
    /// Draws a shape that is made the first time it is asked for. Tint alpha is used by paint for lights and damage.
    internal void Prop(string name, Func<MeshBuilder> make, Matrix4x4 at, Vector4 tint) { if (!props.TryGetValue(name, out var m)) props[name] = m = new(make()); m.Add(at, tint); }
    internal readonly List<Light> lamps = new(); internal (Vector3 eye, Vector3 at, float fov)? Angle;
    internal void DrawGhost(Vehicle v) => DrawCar(v, true, false, false, null);
    internal Vector3 Eye_ => eye;
    void ExtraActors()
    {
        foreach (var w in sim.Wheelmen) DrawCar(w.V, sim.Sky.Night > .25f, w.V.Braking, w.Crew, w.Shirt);
        foreach (var e in sim.Folk_) { var p = e.P; if (!Near(p.Pos, 170)) continue; Figure(p.Pos, e.High ?? sim.Map.Ground(p.Pos), M.Yaw(p.Dir), p.Down > 0 ? p.Seed + time * (p.Lift > 0 ? 9 : 0) : p.Phase, p.Down > 0 ? 1 : e.Walk, p.Scale, p.Skin, p.Top, p.Legs, p.Hair, e.Run, p.Style, new() { Talk = p.Talk, Tilt = p.Tilt, Lift = p.Lift, Seed = p.Seed, Up = e.Up, Guard = e.Guard, Aim = e.Aim, Gun = e.Gun, Punch = e.Punch }); }
    }
}
public abstract partial class Feature
{
    protected void Shape(string name, Func<MeshBuilder> make, Matrix4x4 at, Vector3? tint = null) => Host_.App?.Prop(name, make, at, new(tint ?? Vector3.One, 0));
    protected void Shape(string name, Func<MeshBuilder> make, Vector2 at, float yaw = 0, float up = 0, Vector3? tint = null, float size = 1) => Shape(name, make, Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(On(at, up)), tint);
    /// A see-through-looking car: pale, and nobody in it.
    protected void Ghostly(Vehicle v) => Host_.App?.DrawGhost(v);
    /// A light for this frame.
    protected void Shine(Vector3 at, Vector3 colour, float range, Vector3? dir = null, float cone = -2) => Host_.App?.lamps.Add(new() { Pos = at, Color = colour, Range = range, Dir = dir ?? -Vector3.UnitY, Cone = cone });
    /// Where the picture is being taken from.
    protected Vector3 Lens => Host_.App?.Eye_ ?? On(Player, 2);
    /// Points the camera somewhere for this frame.
    protected void Film(Vector3 eye, Vector3 at, float fov = .9f) { if (Host_.App is { } a) a.Angle = (eye, at, fov); }
}

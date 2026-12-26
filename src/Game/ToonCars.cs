using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Takes a car of ordinary proportions and squeezes it into a cartoon one: fat wheels in swollen arches, stubby ends, a deep belly and a pinched cabin.
static partial class Detailed
{
    /// How much bigger the wheels are drawn than the physics thinks they are.
    public static float WheelGrow(CarSpec s) => s.Bike ? 1 : s.Kind == CarKind.Bus ? 1.06f : s.Open ? 1.10f : 1.19f;
    static readonly Dictionary<CarKind, (float belt, float roof)> heights = new();
    /// Where a point on the ordinary car ends up on the drawn one. Everything bolted to a car goes through this.
    public static Vector3 Toon(CarSpec s, Vector3 p)
    {
        if (s.Bike) return p; float grow = WheelGrow(s) - 1, lift = s.WheelR * grow, wb = s.Base / 2, L = s.Len / 2, W = s.Wid / 2; if (s.Open || s.Kind == CarKind.Bus) return new(p.X * 1.04f, p.Y + lift, p.Z); /* flat panels, and chunky to begin with */
        if (!heights.TryGetValue(s.Kind, out var h)) heights[s.Kind] = h = Shapes.TryGetValue(s.Kind, out var sh) ? (Soft(sh.Deck, 0, .05f), RoofMax(sh)) : (s.Tall * .5f, s.Tall);
        float az = MathF.Abs(p.Z), t = az / L, side = M.Smooth(W * .45f, W * .8f, MathF.Abs(p.X)), near = MathF.Min(MathF.Abs(p.Z - wb), MathF.Abs(p.Z + wb)); var q = p;
        /* open the arches out round the bigger wheel */
        { float c = p.Z < 0 ? -wb : wb, dy = p.Y - s.WheelR, dz = p.Z - c, r = MathF.Sqrt(dy * dy + dz * dz), R = s.WheelR + .06f; if (r > .05f) { float push = lift * 1.25f * (1 - M.Smooth(R * 1.05f, R * 1.9f, r)) * side; q.Y += dy / r * push; q.Z += dz / r * push; } }
        /* belly deep, cabin small */
        float up = M.Clamp((p.Y - h.belt) / MathF.Max(h.roof - h.belt, .1f), 0, 1); q.Y += lift + .085f * M.Smooth(.25f, h.belt, p.Y) - .03f * up;
        float low = M.Smooth(h.belt + .04f, h.belt * .55f, p.Y), hump = M.Smooth(s.WheelR * 2.3f, s.WheelR * .5f, near); q.X *= 1 + (.045f + .055f * low * hump + .03f * low - .15f * up * up);
        /* short ends that kick up, so it looks ready to jump */
        float over = az - wb; if (over > 0) q.Z = MathF.Sign(p.Z) * (MathF.Abs(q.Z) - over * .17f); q.Y += (.075f * t * t * t * t + (p.Z > 0 ? .035f : 0) * t) * (1 - .4f * up);
        /* the bonnet and boot bulge */
        q.Y += .045f * M.Smooth(h.belt * .72f, h.belt, p.Y) * (1 - up) * MathF.Max(0, 1 - p.X * p.X / (W * W)); return q;
    }
    static float RoofMax(Shape sh) { float r = 0; for (int i = 1; i < sh.Roof.Length; i += 2) r = MathF.Max(r, sh.Roof[i]); return r; }
    /// Bends a finished mesh, normals and all.
    static MeshBuilder Bend(MeshBuilder m, CarSpec s)
    {
        if (s.Bike) return m; const float e = .004f; for (int i = 0; i < m.V.Count; i++)
        {
            var v = m.V[i]; Vector3 p = v.P, a = Toon(s, p + new Vector3(e, 0, 0)) - Toon(s, p - new Vector3(e, 0, 0)), b = Toon(s, p + new Vector3(0, e, 0)) - Toon(s, p - new Vector3(0, e, 0)), c = Toon(s, p + new Vector3(0, 0, e)) - Toon(s, p - new Vector3(0, 0, e));
            var n = Vector3.Cross(b, c) * v.N.X + Vector3.Cross(c, a) * v.N.Y + Vector3.Cross(a, b) * v.N.Z; v.N = n.LengthSquared() > 1e-20f ? Vector3.Normalize(n) : v.N; v.P = Toon(s, p); m.V[i] = v;
        }
        return m;
    }
    public static MeshBuilder Car(CarSpec s, bool far = false) => Bend(Straight(s, far), s);
    public static MeshBuilder Decal(CarSpec s, int kind) => Bend(Flat(s, kind), s);
}

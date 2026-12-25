using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Fat clumps of grass, ferns, flowers and toadstools on the soft ground near the camera. Only for show: nothing bumps into them.
public sealed partial class World
{
    const float Patch = 1.5f; const int PatchN = 24;   // spacing in metres, and how many patches out from the eye
    InstancedMesh[]? plants; readonly Dictionary<(int, int), (int kind, Vector3 at, float turn, float size)?> soft = new();

    static uint Mix(uint a, uint b, float t) { float C(int s) => M.Lerp((a >> s & 255) / 255f, (b >> s & 255) / 255f, t); return M.Rgba(C(0), C(8), C(16), 1); }
    /// One thick leaf, folded down the middle, curling over as it rises. The normals lean up so it is lit like the ground it grows from.
    static void Leaf(MeshBuilder m, Vector3 foot, float a, float len, float wide, float curl, uint lo, uint hi)
    {
        var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var s = new Vector3(-o.Z, 0, o.X); const int n = 3; Vector3 At(float t) => foot + o * len * (.18f * t + curl * t * t) + Vector3.UnitY * len * (t - .42f * curl * t * t); float W(float t) => wide * (t < .35f ? .55f + 1.3f * t : 1.005f * (1 - (t - .35f) / .65f)); uint k = (uint)m.V.Count;
        for (int i = 0; i <= n; i++) { float t = i / (float)n; var c = At(t); var w = s * W(t); uint col = Mix(lo, hi, t); foreach (int z in new[] { -1, 0, 1 }) m.V.Add(new(c + w * z - Vector3.UnitY * (z == 0 ? W(t) * .5f : 0), Vector3.Normalize(Vector3.UnitY * 1.2f + s * z * .5f + o * .3f), default, z == 0 ? Mix(col, lo, .35f) : col, Mat.Plain)); }
        for (uint i = 0; i < n; i++) for (uint z = 0; z < 2; z++) { uint q = k + i * 3 + z; m.I.AddRange([q, q + 1, q + 4, q, q + 4, q + 3]); }
    }
    static MeshBuilder Plant(int kind)
    {
        var m = new MeshBuilder(); var r = new Random(kind * 17 + 3); float R() => (float)r.NextDouble(); uint lo = M.Hex(0x2f6a1c), hi = M.Hex(0xb4dc3c);
        if (kind < 2) for (int i = 0; i < 11; i++) { float a = i * 2.39996f, q = .20f * MathF.Sqrt(i / 11f); Leaf(m, new(MathF.Cos(a) * q, -.03f, MathF.Sin(a) * q), a + R() * .6f, (kind == 0 ? .20f : .32f) + .14f * R(), .030f + .012f * R(), .25f + .5f * R(), lo, hi); }
        else if (kind == 2) for (int i = 0; i < 9; i++) Leaf(m, new(0, -.03f, 0), i * .698f + R() * .3f, .62f + .2f * R(), .085f, .75f + .25f * R(), M.Hex(0x1d5a2c), M.Hex(0x6cc04a)); // a fern
        else if (kind == 3 || kind == 4)
        { // three flowers over a little grass
            for (int i = 0; i < 6; i++) Leaf(m, new(0, -.03f, 0), i * 1.05f, .22f, .034f, .7f, lo, hi); uint pet = M.Hex(kind == 3 ? 0xffd23c : 0xe85a9a), edge = M.Hex(kind == 3 ? 0xff9a1e : 0x9a3cc8);
            for (int j = 0; j < 3; j++) { float a = j * 2.1f + .4f, h = .26f + .09f * j; var c = new Vector3(MathF.Cos(a) * .12f, h, MathF.Sin(a) * .12f); m.Cylinder(new(c.X * .3f, -.03f, c.Z * .3f), c, .013f, .010f, 4, lo, Mat.Plain, false); for (int i = 0; i < 5; i++) Leaf(m, c, i * 1.2566f + j, .11f, .042f, 1.1f, edge, pet); m.Blob(c + Vector3.UnitY * .012f, new(.030f, .024f, .030f), 1, M.Hex(0x8a4a1c), Mat.Plain); }
        }
        else foreach (var (x, z, h) in new[] { (0f, 0f, .24f), (.15f, .07f, .15f), (-.08f, .14f, .11f) }) { m.Cylinder(new(x, -.03f, z), new(x, h, z), h * .24f, h * .17f, 7, M.Hex(0xf2e2c4), Mat.Plain, false); m.Blob(new(x, h, z), new(h * .62f, h * .40f, h * .62f), 2, M.Hex(0xe0542c), Mat.Plain); m.Cylinder(new(x, h * .92f, z), new(x, h * .80f, z), h * .60f, h * .20f, 9, M.Hex(0xf4d8a8), Mat.Plain, false); }
        return m;
    }
    public void DrawPlants(Vector3 eye, Frustum f, Interior? open)
    {
        if (eye.Y - map.Terrain(eye.X, eye.Z) > 25) return; plants ??= Enumerable.Range(0, 6).Select(k => new InstancedMesh(Plant(k))).ToArray(); App.Own.Start(); foreach (var p in plants) p.Items.Clear(); if (soft.Count > 14000) soft.Clear(); int cx = (int)MathF.Floor(eye.X / Patch), cz = (int)MathF.Floor(eye.Z / Patch); float reach = PatchN * Patch;
        for (int z = -PatchN; z <= PatchN; z++) for (int x = -PatchN; x <= PatchN; x++)
            {
                var k = (cx + x, cz + z);
                if (!soft.TryGetValue(k, out var it))
                { // decided once for each patch, always the same way
                    uint h = (uint)(k.Item1 * 73856093) ^ (uint)(k.Item2 * 19349663); h ^= h >> 13; h *= 1274126177; h ^= h >> 16; float a = (h & 1023) / 1023f, b = (h >> 10 & 1023) / 1023f, c = (h >> 20 & 1023) / 1023f; var at = new Vector2(k.Item1 + a, k.Item2 + b) * Patch; it = null; var on = map.SurfaceAt(at); bool wood = on == Surf.Wood;
                    if (on is Surf.Grass or Surf.Wood or Surf.Field && c < (wood ? .62f : .50f)) { bool ok = true; foreach (var o in new[] { new Vector2(.6f, 0), new(-.6f, 0), new(0, .6f), new(0, -.6f) }) ok &= map.SurfaceAt(at + o) is Surf.Grass or Surf.Wood or Surf.Field && !map.Blocked(at, at + o); if (ok) it = (wood ? c < .26f ? 2 : c < .30f ? 5 : c < .5f ? 1 : 0 : c < .035f ? 3 : c < .06f ? 4 : c < .25f ? 1 : 0, new(at.X, map.Ground(at), at.Y), a * 6.28f + b, .85f + .5f * b); }
                    soft[k] = it;
                }
                if (it is not { } t) continue; float d = Vector2.Distance(new(t.at.X, t.at.Z), new(eye.X, eye.Z)); if (d > reach || !f.Sphere(t.at + new Vector3(0, .3f, 0), 1) || open != null && open.Contains(new(t.at.X, t.at.Z))) continue; float s = t.size * M.Smooth(reach, reach * .6f, d);
                plants[t.kind].Items.Add(new(Matrix4x4.CreateScale(s) * Matrix4x4.CreateRotationY(t.turn) * Matrix4x4.CreateTranslation(t.at), new(1, 1, .98f, 0)));
            }
        App.Own.Stop(); foreach (var p in plants) { p.Upload(); p.Draw(); }
    }
}

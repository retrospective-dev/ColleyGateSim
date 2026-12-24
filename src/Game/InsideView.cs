using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

public sealed partial class Interior
{
    /// Somewhere clear at the edge of a room, for looking across it.
    public Vector2 Corner(Room q) { var best = q.Mid; float bd = -1; for (int i = 0; i < q.In.Length; i++) for (float t = .1f; t < 1; t += .2f) { var p = Vector2.Lerp(q.In[i], q.In[(i + 1) % q.In.Length], t) + q.S[i].In * .4f; float d = Vector2.Distance(p, q.Mid); if (d > bd && World.Within(q.In, p) && Push(p, Floors[q.Level]) == Vector2.Zero) { bd = d; best = p; } } return best; }
}
/// Draws the inside of the building whose door is open, and the door itself.
public sealed partial class App
{
    Interior? shown; readonly List<(Mesh mesh, int level)> rooms = new(); readonly List<(InstancedMesh mesh, Interior.Leaf leaf, int part)> leaves = new(); readonly Vector4[] cutC = new Vector4[8], cutD = new Vector4[8], poly = new Vector4[64];
    bool Within => sim.In is { } q && (Free is { } f ? q.Contains(new(f.eye.X, f.eye.Z)) && f.eye.Y > q.Floors[0] && f.eye.Y < q.Tops[^1] : sim.Inside); bool Seen => sim.Showing != null || Free != null && Within;
    public int RoomsBuilt;
    void Rooms()
    {
        var want = Seen ? sim.In : null; if (want != shown)          // nothing of an interior exists on the graphics card until its door starts to open
        {
            foreach (var r in rooms) r.mesh.Dispose(); foreach (var l in leaves) l.mesh.Dispose(); rooms.Clear(); leaves.Clear(); RoomsBuilt = 0; shown = want; if (shown == null) return; 
            foreach (var l in shown.Doors) { var h = l.Ref.Door; int parts = h.Kind == Hole.Door && h.Width > 1.35f ? 2 : 1; float w = h.Width / parts - .01f, ht = h.Y1 - h.Floor - .015f; uint col = (h.Colour & 0xffffff) == 0 ? M.Hex(0x35524a) : h.Colour; for (int p = 0; p < parts; p++) { var b = new MeshBuilder(); foreach (float z in new[] { -.02f, .02f }) b.Quad(new Vector3(0, 0, z), new Vector3(w, 0, z), new Vector3(w, ht, z), new Vector3(0, ht, z), col, h.Kind == Hole.Roller ? Mat.Cladding : Mat.Door, default, h.Kind == Hole.Roller ? new Vector2(w, ht) : Vector2.One); uint e = M.Hex(0x4a3a30); foreach (float x in new[] { 0f, w }) b.Quad(new(x, 0, -.02f), new(x, 0, .02f), new(x, ht, .02f), new(x, ht, -.02f), e, Mat.Solid); b.Quad(new(0, 0, -.02f), new(w, 0, -.02f), new(w, 0, .02f), new(0, 0, .02f), e, Mat.Solid); if (h.Kind == Hole.Door) foreach (float z in new[] { -.05f, .05f }) b.Blob(new(w - .08f, 1.0f, z), new(.035f), 1, M.Hex(0xd6a640), Mat.Solid); leaves.Add((new(b), l, p)); } }
        }
        // only the floors that can be seen, one a frame after the first
        if (shown != null) { bool inn = Within; int lv = inn ? shown.LevelAt(Free?.eye.Y - 1 ?? sim.Y) : 0; foreach (int k in inn ? new[] { lv, lv + 1, lv - 1 } : [0]) if (k >= 0 && k < shown.Floors.Count && rooms.All(q => q.level != k)) { rooms.Add((shown.Build(k).Build(), k)); if (k != lv) break; } }
        RoomsBuilt = rooms.Count; foreach (var (mesh, l, part) in leaves)
        {
            var h = l.Ref.Door; var o = -l.Ref.Out; var along = new Vector2(-l.Ref.Out.Y, l.Ref.Out.X) * (part == 0 ? 1 : -1); float a = l.Open * l.Open * (3 - 2 * l.Open), up = 0; var at = l.Ref.At - along * (h.Width / 2 - .005f) + o * .05f; var d = along; if (h.Kind == Hole.Roller) up = a * (h.Y1 - h.Floor - .12f); else { float t = a * 1.62f; d = along * MathF.Cos(t) + o * MathF.Sin(t); }
            mesh.Items.Clear(); mesh.Add(new(d.X, 0, d.Y, 0, 0, 1, 0, 0, -d.Y, 0, d.X, 0, at.X, h.Floor + .01f + up, at.Y, 1), new(1, 1, 1, 0)); mesh.Upload();
        }
    }
    /// Tells the shader which bits of the town to leave out.
    void Cut(Shader s)
    {
        s.Use(); if (sim.In is not { } q || !Seen) return; bool inside = Within; int n = 0; foreach (var l in q.Doors) if (n < 8 && (inside || l.Open > 0)) { var h = l.Ref.Door; var d = new Vector2(l.Ref.Out.Y, -l.Ref.Out.X); cutC[n] = new(l.Ref.At, h.Width / 2, 0); cutD[n++] = new(d, h.Floor - .012f, h.Y1); }
        int m = Math.Min(q.P.Length, 64); for (int i = 0; i < m; i++) poly[i] = new(q.P[i], 0, 0); s.Set("uCutC[0]", cutC, n); s.Set("uCutD[0]", cutD, n); s.Set("uCutN", n); s.Set("uPoly[0]", poly, m); s.Set("uPolyN", m); s.Set("uPolyY", new Vector4(q.Floors[0] - .5f, q.Shell.Eave - .03f, inside ? 1 : 0, 0));
    }
    readonly Vector4[] winC = new Vector4[24], winD = new Vector4[24];
    /// The windows the sun shines through, nearest first, so that it can fall across the floor.
    void SunWindows(Shader s, Interior q, int level)
    {
        int n = 0; var sun = sim.Sky.SunDir; if (sim.Sky.Night < .6f) foreach (var h in q.Shell.Holes.Where(h => h.Kind is Hole.Window or Hole.Glass && Vector2.Dot(q.Shell.Out(h.Edge), new(sun.X, sun.Z)) > .03f && h.Y1 > q.Floors[level] && h.Y0 < q.Tops[level]).OrderBy(h => Vector2.DistanceSquared(q.Shell.At(h.Edge, h.Mid), new(eye.X, eye.Z))).Take(24)) { winC[n] = new(q.Shell.At(h.Edge, h.Mid), h.Width / 2, h.Y0); winD[n++] = new(q.Shell.Dir(h.Edge), h.Y1, 0); }
        s.Set("uWinN", n); s.Set("uWinC[0]", winC, n); s.Set("uWinD[0]", winD, n);
    }
    void DrawRooms(Shader s, Shader si)
    {
        if (sim.In is not { } q || !Seen) return; bool inside = Within; int at = inside ? q.LevelAt(Free?.eye.Y - 1 ?? sim.Y) : 0; s.Use(); SunWindows(s, q, at); s.Set("uIndoor", 1f); foreach (var (m, k) in rooms) if (Math.Abs(k - at) <= (inside ? 1 : 0)) m.Draw(); s.Set("uIndoor", 0f);
        si.Use(); si.Set("uIndoor", inside ? 1f : 0f); foreach (var l in leaves) if (inside || l.leaf.Open > 0) l.mesh.Draw(); si.Set("uIndoor", 0f);
    }
}

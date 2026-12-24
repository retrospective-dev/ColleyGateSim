using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

public sealed partial class Interior
{
    /// Local space of a piece of furniture: u along its back, v towards the room, y up from the floor.
    readonly struct Frame(MeshBuilder m, Vector2 back, Vector2 u, Vector2 v, float floor)
    {
        public Vector3 P(float a, float b, float y) { var p = back + u * a + v * b; return new(p.X, floor + y, p.Y); }
        public void Box(float u0, float u1, float v0, float v1, float y0, float y1, uint c, Mat mat = Bostin.Mat.Solid) => m.Box(P((u0 + u1) / 2, (v0 + v1) / 2, (y0 + y1) / 2), u, (u1 - u0) / 2, (y1 - y0) / 2, (v1 - v0) / 2, c, mat, true);
        public void Tube(float a, float b, float y0, float y1, float r, uint c) => m.Cylinder(P(a, b, y0), P(a, b, y1), r, r, 10, c, Bostin.Mat.Solid);
        public void Ball(float a, float b, float y, Vector3 s, uint c) => m.Blob(P(a, b, y), s, 1, c, Bostin.Mat.Solid);
        public void Legs(float hu, float v0, float v1, float h, uint c) { foreach (float a in new[] { -hu, hu - .06f }) foreach (float b in new[] { v0, v1 - .06f }) Box(a, a + .06f, b, b + .06f, 0, h, c); }
    }
    static uint H(int c) => M.Hex(c); T Any<T>(params T[] a) => a[r.Next(a.Length)];
    static readonly int[] Cloth = [0x3f6f8c, 0xa8443a, 0x5b7a4a, 0xc08a3a, 0x7a5a86, 0x8a8d92, 0x2f5d62], Wood = [0x9a6a3e, 0x7a4e2c, 0xb98a56, 0x5e3b22], Bright = [0xd8483c, 0x2f7fb8, 0xf0b63a, 0x4d9950, 0x8a4d9b, 0xe8804a, 0x35a7a0, 0xece4d2];

    bool Free(Room q, Rect a, float pad)
    {
        if (!Fits(q.In, a with { Hu = a.Hu - .01f, Hv = a.Hv - .01f })) return false; if (Floors.Count > 1 && q.Stairs && a.Hits(StairZone)) return false; foreach (var i in Items) if (i.Level == q.Level && a.Hits(i.R, pad)) return false;
        foreach (var g in Gaps) if (q.S.Any(e => e.Src == g.Part) && a.Hits(new(g.At, g.D, g.W / 2 + .08f, .85f))) return false; if (q.Level == 0) foreach (var d in Doors) if (a.Hits(Mat(d.Ref, d.Ref.Door.Kind == Hole.Roller && Kind == "works" ? 3.5f : 1.15f))) return false; return true;
    }
    void Add(Room q, Rect a, Vector2 back, Vector2 u, Vector2 v, Action<Frame> draw, float tall = 1.1f) { float y = Floors[q.Level]; Items.Add(new() { Tall = tall, R = a, Level = q.Level, Room = q, Lo = y - .35f, Hi = y + 2.1f, Draw = m => draw(new(m, back, u, v, y)) }); }
    /// Stands something against a wall; tall things keep clear of windows. False if there is no room.
    bool Against(Room q, float w, float d, float h, Action<Frame> draw, int tries = 26, bool longest = false)
    {
        float y = Floors[q.Level]; int n = q.S.Count; var order = Enumerable.Range(0, n).OrderByDescending(i => longest ? q.S[i].Len : (float)r.NextDouble() * q.S[i].Len).ToArray(); foreach (int i in order)
        {
            Vector2 a = q.In[i], u = q.S[i].D, v = q.S[i].In; float len = Vector2.Dot(q.In[(i + 1) % n] - a, u); if (len < w + .04f) continue; var holes = Openings(q, i); int steps = Math.Max(1, (int)((len - w) / .2f)), from = longest ? 0 : r.Next(3) switch { 0 => 0, 1 => steps - 1, _ => r.Next(steps) };
            for (int t = 0; t < Math.Min(steps, tries); t++) { float s = .02f + w / 2 + (from + t) % steps * .2f; if (holes.Any(o => (o.hole == null || o.hole.IsDoor || o.y0 < y + h) && o.a < s + w / 2 && o.b > s - w / 2)) continue; var c = a + u * s; var box = new Rect(c + v * (d / 2 + .012f), u, w / 2, d / 2); if (!Free(q, box, 0)) continue; Add(q, box, c + v * .012f, u, v, draw, h); return true; }
        }
        return false;
    }
    /// Stands something out in the room.
    bool Middle(Room q, float w, float d, Action<Frame> draw, float gap = .62f, Vector2? at = null, bool turn = true)
    {
        var u0 = q.S.MaxBy(e => e.Len).D; var v0 = new Vector2(u0.Y, -u0.X); float a0 = q.In.Min(p => Vector2.Dot(p, u0)), a1 = q.In.Max(p => Vector2.Dot(p, u0)), b0 = q.In.Min(p => Vector2.Dot(p, v0)), b1 = q.In.Max(p => Vector2.Dot(p, v0));
        for (int t = 0; t < (at == null ? 24 : 1); t++) { var c = at ?? (t == 0 ? u0 * (a0 + a1) / 2 + v0 * (b0 + b1) / 2 : u0 * M.Lerp(a0, a1, .15f + .7f * (float)r.NextDouble()) + v0 * M.Lerp(b0, b1, .15f + .7f * (float)r.NextDouble())); var u = turn && t % 2 == 1 ? v0 : u0; var v = new Vector2(u.Y, -u.X); var box = new Rect(c, u, w / 2, d / 2); if (!Fits(q.In, box with { Hu = box.Hu + gap * .7f, Hv = box.Hv + gap * .7f }) || !Free(q, box, gap)) continue; Add(q, box, c - v * d / 2, u, v, draw); return true; }
        return false;
    }
    /// Rows across a big room. `draw` gets the length of each run.
    void Rows(Room q, float depth, float aisle, float maxLen, float margin, Action<Frame, float> draw, bool across = false)
    {
        var u = q.S.MaxBy(e => e.Len).D; if (Doors.Count > 0 && q.Front) u = Doors[0].Ref.Out; if (across) u = new(-u.Y, u.X); var v = new Vector2(u.Y, -u.X); float a0 = q.In.Min(p => Vector2.Dot(p, u)) + margin, a1 = q.In.Max(p => Vector2.Dot(p, u)) - margin, b0 = q.In.Min(p => Vector2.Dot(p, v)) + aisle, b1 = q.In.Max(p => Vector2.Dot(p, v)) - aisle; int n = 0; float step = 1.2f;
        for (float b = b0; b + depth <= b1 && n < 260; b += depth + aisle)
        { float from = float.NaN; for (float a = a0; ; a += step) { bool ok = a + step <= a1 && Free(q, new(u * (a + step / 2) + v * (b + depth / 2), u, step / 2, depth / 2), .5f); if (ok && float.IsNaN(from)) from = a; if (!float.IsNaN(from) && (!ok || a + step - from > maxLen)) { float end = ok ? a + step : a, len = end - from; if (len >= step - .01f) { var c = u * (from + end) / 2 + v * b; Add(q, new(c + v * depth / 2, u, len / 2, depth / 2), c, u, v, f => draw(f, len)); n++; } from = float.NaN; if (ok) a += aisle; } if (a + step > a1) break; } }
    }
    void Many(int n, Func<bool> f) { for (int i = 0; i < n; i++) if (!f()) return; }

    void Furnish() { if (Shell.Derelict) return; foreach (var q in Rooms.OrderBy(q => q.Level)) { Fill(q); Extras(q); } }
    void Fill(Room q)
    {
        uint wood = H(Any(Wood)), white = H(0xf1ede2), dark = H(0x2c2b30), steel = H(0xa9b0b4), cloth = H(Any(Cloth)), cloth2 = H(Any(Cloth));
        // ---- things for the home
        bool Sofa(float w) => Against(q, w, .85f, .8f, f => { f.Box(-w / 2, w / 2, 0, .85f, .08f, .42f, cloth); f.Box(-w / 2, w / 2, 0, .24f, .42f, .82f, cloth); foreach (int s in new[] { -1, 1 }) f.Box(s < 0 ? -w / 2 : w / 2 - .17f, s < 0 ? -w / 2 + .17f : w / 2, 0, .85f, .42f, .6f, cloth); foreach (int s in new[] { -1, 1 }) f.Box(s * w * .22f - .17f, s * w * .22f + .17f, .22f, .34f, .44f, .76f, cloth2); });
        bool Tv() => Against(q, 1.35f, .4f, 1.25f, f => { f.Box(-.67f, .67f, 0, .4f, 0, .48f, wood); f.Box(-.55f, .55f, .1f, .16f, .56f, 1.2f, dark); f.Box(-.51f, .51f, .16f, .165f, .6f, 1.16f, H(0x2f6f8c)); f.Box(-.12f, .12f, .05f, .22f, .48f, .56f, dark); });
        bool Books() { var c = Enumerable.Range(0, 24).Select(_ => H(Any(Bright))).ToArray(); return Against(q, .9f, .3f, 1.9f, f => { f.Box(-.45f, .45f, 0, .03f, 0, 1.9f, wood); foreach (float a in new[] { -.45f, .41f }) f.Box(a, a + .04f, 0, .3f, 0, 1.9f, wood); for (int k = 0; k < 6; k++) { float y = k * .372f; f.Box(-.45f, .45f, 0, .3f, y, y + .035f, wood); if (k < 5) for (int b = 0; b < 4; b++) f.Box(-.38f + b * .19f, -.24f + b * .19f, .04f, .23f, y + .035f, y + .24f + (b * 7 + k * 3) % 4 * .025f, c[k * 4 + b]); } }); }
        bool Table(float w, float d, int chairs) => Middle(q, w + (chairs > 2 ? .1f : 0), d + .9f, f => { f.Box(-w / 2, w / 2, .45f, .45f + d, .7f, .76f, wood); f.Legs(w / 2, .47f, .43f + d, .7f, wood); f.Tube(0, .45f + d / 2, .76f, .88f, .045f, cloth2); f.Ball(0, .45f + d / 2, .95f, new(.09f, .08f, .09f), H(0x4f8a3a)); for (int k = 0; k < Math.Min(chairs, 4); k++) { float px = chairs <= 2 ? .0f + (k * 2 - 1) * .0f : k / 2 % 2 == 0 ? -w * .24f : w * .24f, pz = k % 2 == 1 ? .45f + d - .17f : .45f + .17f; f.Tube(px, pz, .76f, .772f, .105f, white); f.Tube(px + .16f, pz, .76f, .84f, .033f, cloth); } for (int k = 0; k < chairs; k++) { float a = chairs <= 2 ? 0 : k / 2 % 2 == 0 ? -w * .24f : w * .24f; bool far = k % 2 == 1; float b0 = far ? d + .42f : .04f; f.Box(a - .2f, a + .2f, b0, b0 + .42f, .41f, .46f, cloth); f.Box(a - .2f, a + .2f, far ? b0 + .38f : b0, far ? b0 + .42f : b0 + .04f, .46f, .92f, wood); foreach (float x in new[] { a - .2f, a + .16f }) foreach (float z in new[] { b0, b0 + .38f }) f.Box(x, x + .04f, z, z + .04f, 0, .41f, wood); } });
        bool Bed(float w) => Against(q, w, 2.0f, .5f, f => { f.Box(-w / 2, w / 2, 0, .06f, 0, 1.05f, wood); f.Box(-w / 2, w / 2, .06f, 2.0f, .1f, .34f, wood); f.Box(-w / 2 + .03f, w / 2 - .03f, .06f, 1.98f, .34f, .52f, white); f.Box(-w / 2 + .01f, w / 2 - .01f, .72f, 2.0f, .36f, .57f, cloth); for (int k = 0; k < (w > 1.2f ? 2 : 1); k++) { float a = w > 1.2f ? (k * 2 - 1) * w * .24f : 0; f.Box(a - .29f, a + .29f, .12f, .5f, .52f, .64f, white); } });
        bool Wardrobe() => Against(q, 1.1f, .56f, 1.95f, f => { f.Box(-.55f, .55f, 0, .54f, 0, 1.95f, wood); foreach (int s in new[] { -1, 1 }) { f.Box(s < 0 ? -.52f : .02f, s < 0 ? -.02f : .52f, .54f, .56f, .1f, 1.88f, H(0xe6dcc2)); f.Box(s * .07f - .012f, s * .07f + .012f, .56f, .59f, .9f, 1.1f, dark); } });
        bool Drawers() => Against(q, .8f, .42f, .85f, f => { f.Box(-.4f, .4f, 0, .4f, 0, .85f, wood); for (int k = 0; k < 4; k++) { if (k == 0) { f.Box(-.3f, -.12f, .12f, .14f, .85f, 1.05f, dark); f.Box(-.28f, -.14f, .14f, .145f, .87f, 1.03f, cloth2); f.Tube(.2f, .2f, .85f, .98f, .05f, cloth); f.Box(0, .12f, .1f, .28f, .85f, .88f, cloth2); } f.Box(-.37f, .37f, .4f, .42f, .05f + k * .2f, .22f + k * .2f, H(0xe6dcc2)); f.Box(-.05f, .05f, .42f, .44f, .12f + k * .2f, .145f + k * .2f, dark); } });
        bool Plant() => Against(q, .4f, .4f, .9f, f => { f.Tube(0, .2f, 0, .3f, .15f, H(0xb5653f)); foreach (var (a, b, y) in new[] { (0f, .2f, .75f), (-.12f, .14f, .58f), (.12f, .26f, .6f) }) f.Ball(a, b, y, new(.17f, .24f, .17f), H(0x4f8a3a)); });
        void Units(float max) { float w = MathF.Min(max, q.S.Max(e => e.Len) - .8f); uint door = H(Any(0xe9e3d3, 0x7f9a8c, 0x4f6f80, 0xc9b48a)); while (w >= 1.2f && !Against(q, w, .6f, .92f, f => { f.Box(-w / 2, w / 2, 0, .56f, .1f, .88f, door); f.Box(-w / 2, w / 2, 0, .6f, .88f, .92f, H(0x55504c)); int n = Math.Max(2, (int)(w / .55f)); for (int k = 0; k < n; k++) { float a = -w / 2 + w * k / n; f.Box(a + .02f, a + w / n - .02f, .56f, .58f, .13f, .84f, door); f.Box(a + .1f, a + w / n - .1f, .58f, .6f, .77f, .79f, dark); } f.Box(-.28f, .28f, .1f, .5f, .92f, .925f, steel); f.Tube(0, .08f, .92f, 1.18f, .015f, steel); f.Box(-.015f, .015f, .08f, .24f, 1.16f, 1.19f, steel); f.Tube(w / 2 - .2f, .25f, .92f, 1.14f, .07f, H(0xb3261e)); f.Box(-w / 2 + .06f, -w / 2 + .34f, .08f, .26f, .92f, 1.10f, steel); f.Box(w / 2 - .52f, w / 2 - .34f, .12f, .4f, .92f, .94f, H(0xb98a56)); if (w > 1.9f) f.Box(-w / 2 + .42f, -w / 2 + .56f, .06f, .3f, .92f, 1.12f, H(0xf0b63a)); }, longest: true)) w -= .5f; }
        bool Cooker() => Against(q, .6f, .6f, .95f, f => { f.Box(-.3f, .3f, 0, .58f, 0, .9f, white); f.Box(-.3f, .3f, 0, .6f, .9f, .93f, dark); f.Box(-.24f, .24f, .58f, .6f, .2f, .6f, dark); f.Box(-.22f, .22f, .6f, .63f, .64f, .66f, steel); foreach (float a in new[] { -.14f, .14f }) foreach (float b in new[] { .17f, .43f }) f.Tube(a, b, .93f, .945f, .09f, H(0x4a4a50)); });
        bool Fridge() => Against(q, .6f, .62f, 1.75f, f => { f.Box(-.3f, .3f, 0, .6f, .03f, 1.75f, white); f.Box(-.29f, .29f, .6f, .62f, .05f, .62f, H(0xe4dfd2)); f.Box(-.29f, .29f, .6f, .62f, .65f, 1.73f, H(0xe4dfd2)); f.Box(-.26f, -.23f, .62f, .65f, .8f, 1.2f, steel); f.Box(.02f, .14f, .62f, .625f, 1.2f, 1.36f, cloth); });
        bool Bath() => Against(q, 1.65f, .72f, .55f, f => { f.Box(-.82f, .82f, 0, .72f, 0, .5f, white); f.Box(-.74f, .74f, .08f, .64f, .5f, .515f, H(0x9cc9d6)); f.Box(-.82f, .82f, 0, .08f, .5f, .56f, white); f.Box(-.82f, .82f, .64f, .72f, .5f, .56f, white); f.Tube(-.7f, .1f, .56f, .72f, .02f, steel); }) || Against(q, .85f, .85f, 1.9f, f => { f.Box(-.42f, .42f, 0, .85f, 0, .12f, white); f.Box(.39f, .42f, 0, .85f, .12f, 1.9f, H(0xa9d2dc)); f.Tube(-.3f, .08f, .9f, 1.9f, .015f, steel); f.Ball(-.3f, .16f, 1.88f, new(.08f, .03f, .08f), steel); });
        bool Loo() => Against(q, .42f, .68f, .8f, f => { f.Box(-.2f, .2f, 0, .17f, .38f, .8f, white); f.Tube(0, .42f, 0, .38f, .15f, white); f.Tube(0, .42f, .38f, .43f, .21f, H(0xe0d9c8)); });
        bool Basin() => Against(q, .55f, .42f, .9f, f => { f.Tube(0, .16f, 0, .74f, .08f, white); f.Box(-.27f, .27f, 0, .42f, .74f, .88f, white); f.Box(-.2f, .2f, .1f, .36f, .88f, .885f, H(0x9cc9d6)); f.Box(-.02f, .02f, .03f, .15f, .88f, .98f, steel); f.Box(-.25f, .25f, 0, .02f, 1.15f, 1.75f, H(0xa9d2dc)); });
        bool Desk() => Against(q, 1.2f, 1.1f, .76f, f => { f.Box(-.6f, .6f, 0, .6f, .71f, .75f, wood); f.Legs(.6f, .03f, .58f, .71f, dark); f.Box(-.27f, .27f, .14f, .18f, .86f, 1.2f, dark); f.Box(-.24f, .24f, .18f, .185f, .89f, 1.17f, H(0x5fa8c8)); f.Box(-.05f, .05f, .12f, .2f, .75f, .88f, dark); f.Box(-.2f, .2f, .3f, .43f, .75f, .77f, steel); f.Box(-.54f, -.34f, .12f, .42f, .75f, .79f, white); f.Box(-.52f, -.34f, .16f, .44f, .79f, .81f, H(0xf6e08a)); f.Tube(.42f, .36f, .75f, .84f, .035f, cloth); f.Tube(.48f, .14f, .75f, .87f, .04f, dark); foreach (float px in new[] { -.015f, .015f }) f.Tube(.48f + px, .14f, .87f, .95f, .006f, cloth2); f.Tube(0, .82f, .06f, .44f, .03f, dark); f.Box(-.22f, .22f, .62f, 1.03f, .44f, .5f, cloth); f.Box(-.2f, .2f, 1.02f, 1.07f, .55f, .95f, cloth); f.Tube(0, .82f, .03f, .06f, .24f, dark); });
        // ---- things for shops and work
        void Goods(Frame f, float w, float v0, float v1, float top, uint body, int seed) { int n = Math.Max(1, (int)(w / .32f)); for (float y = .12f; y < top - .2f; y += .42f) { f.Box(-w / 2, w / 2, v0, v1, y, y + .03f, body); for (int k = 0; k < n; k++) { int h = (k * 73 + (int)(y * 100) * 31 + seed) & 1023; if (h % 9 == 0) continue; float a = -w / 2 + (k + .12f) * w / n; f.Box(a, a + w / n * .78f, v0 + .03f, v1 - .03f, y + .03f, y + .15f + h % 5 * .035f, H(Bright[h % Bright.Length])); } } }
        bool Shelf(float w, float h = 1.95f, float d = .42f) { int sd = r.Next(900); return Against(q, w, d, h, f => { f.Box(-w / 2, w / 2, 0, .03f, 0, h, white); foreach (float a in new[] { -w / 2, w / 2 - .04f }) f.Box(a, a + .04f, 0, d, 0, h, steel); Goods(f, w - .08f, .03f, d, h, steel, sd); }); }
        void Gondolas() { int sd = r.Next(900); Rows(q, .8f, 1.3f, 7.5f, 1.4f, (f, w) => { f.Box(-w / 2, w / 2, .38f, .42f, 0, 1.5f, white); Goods(f, w, 0, .38f, 1.5f, steel, sd); Goods(f, w, .42f, .8f, 1.5f, steel, sd + 5); }); }
        bool Counter(float w, bool till = true) { bool Put(Room z) => Middle(z, w, .6f, f => { f.Box(-w / 2, w / 2, 0, .55f, 0, 1.0f, wood); f.Box(-w / 2 - .03f, w / 2 + .03f, -.02f, .62f, 1.0f, 1.05f, H(0xe9e1cd)); if (till) { f.Box(w / 2 - .5f, w / 2 - .15f, .12f, .45f, 1.05f, 1.2f, dark); f.Box(w / 2 - .45f, w / 2 - .2f, .14f, .18f, 1.2f, 1.42f, H(0x5fa8c8)); } }, .7f); return Put(q); }
        bool Wall1(float w, float d, float h, Action<Frame> a) => Against(q, w, d, h, a);
        bool Crates() { uint c = H(Any(0xb98a56, 0xa5763f, 0x8c98a0)); int n = r.Next(1, 4); return Wall1(1.0f, .8f, 1.5f, f => { for (int k = 0; k < n; k++) { f.Box(-.45f + k * .04f, .42f + k * .02f, .04f, .74f, k * .48f, k * .48f + .46f, c); f.Box(-.46f + k * .04f, .43f + k * .02f, .03f, .75f, k * .48f + .2f, k * .48f + .25f, H(0x6e4a28)); } }); }
        float area = q.Area; int S(float per, int max) => Math.Clamp((int)(area / per), 1, max);
        switch (q.Use)
        {
            case "living": Sofa(area > 14 ? 2.0f : 1.5f); Tv(); if (area > 11) Middle(q, .95f, .5f, f => { f.Box(-.47f, .47f, 0, .5f, .36f, .41f, wood); f.Legs(.47f, 0, .5f, .36f, wood); f.Box(-.2f, .05f, .12f, .3f, .41f, .44f, cloth2); }, .45f); if (area > 15) Sofa(.95f); if (r.Next(2) == 0) Books(); Plant(); break;
            case "openplan": Units(2.6f); Cooker(); Fridge(); Sofa(1.9f); Tv(); if (area > 26) Table(1.2f, .75f, 4); Books(); Plant(); if (area > 34) Sofa(.95f); break;
            case "studio": Bed(1.4f); Units(1.8f); Cooker(); Fridge(); Loo(); Basin(); Sofa(1.5f); Tv(); Wardrobe(); if (area > 34) Table(1.1f, .7f, 2); break;
            case "kitchen": if (Trade && q.Level == 0) { if (area > 40) Rows(q, .8f, 1.4f, 5, 1.2f, (f, w) => { f.Box(-w / 2, w / 2, 0, .8f, .82f, .88f, steel); f.Box(-w / 2, w / 2, .05f, .75f, .25f, .28f, steel); for (float a = -w / 2; a <= w / 2 - .04f; a += 1.15f) foreach (float b in new[] { .02f, .74f }) f.Box(a, a + .05f, b, b + .05f, 0, .82f, steel); for (int k = 0; k < (int)w; k++) f.Tube(-w / 2 + .5f + k, .25f + k % 2 * .3f, .88f, 1.0f + k % 3 * .06f, .13f, k % 2 == 0 ? H(0x8c9498) : white); }); Many(S(9, 8), () => Wall1(1.4f, .7f, .92f, f => { f.Box(-.7f, .7f, 0, .7f, .82f, .88f, steel); f.Legs(.7f, .02f, .68f, .82f, steel); f.Box(-.68f, .68f, .04f, .66f, .25f, .28f, steel); f.Tube(-.4f, .35f, .88f, 1.08f, .16f, H(0x8c9498)); f.Box(.1f, .5f, .2f, .5f, .88f, .93f, white); })); Many(S(14, 3), Cooker); Many(2, Fridge); Basin(); } else { Units(3.2f); Cooker(); Fridge(); if (area > 11) Table(1.1f, .7f, area > 15 ? 4 : 2); } break;
            case "dining": Table(1.5f, .8f, 4); Drawers(); Plant(); Books(); break;
            case "bed": Bed(area > 9 ? 1.4f : .95f); Wardrobe(); Drawers(); if (area > 11) Desk(); if (r.Next(2) == 0) Books(); break;
            case "bath": Loo(); Basin(); Bath(); break;
            case "landing": Plant(); if (area > 9) Drawers(); break;
            case "corridor": break;
            case "office": Many(S(9, 6), Desk); Books(); Many(2, Drawers); Plant(); break;
            case "store": if (area > 45) Gondolas(); Many(S(6, 16), () => Shelf(1.2f)); Many(S(8, 10), Crates); break;
            case "market": Shelf(3.0f); Counter(1.8f); Gondolas(); Many(S(9, 14), () => Shelf(2.0f)); Many(S(40, 4), Fridge); break;
            case "shop": Counter(1.6f); if (area > 60) Gondolas(); else Middle(q, 1.2f, .8f, f => { f.Box(-.6f, .6f, 0, .8f, .7f, .75f, wood); f.Legs(.6f, .02f, .78f, .7f, wood); for (int k = 0; k < 6; k++) f.Box(-.5f + k % 3 * .36f, -.26f + k % 3 * .36f, .1f + k / 3 * .36f, .34f + k / 3 * .36f, .75f, .85f + k * .03f, H(Bright[k])); }); Many(S(7, 9), () => Shelf(1.6f)); Plant(); break;
            case "games": if (Trade) Counter(1.6f); else Sofa(1.7f); Many(S(14, 4), () => { uint c = H(Any(Bright)); return Wall1(.72f, .8f, 1.8f, f => { f.Box(-.34f, .34f, 0, .5f, 0, 1.8f, c); f.Box(-.34f, .34f, .5f, .76f, 0, .95f, c); f.Box(-.27f, .27f, .5f, .52f, 1.02f, 1.5f, H(0x5fd0c8)); f.Box(-.32f, .32f, .5f, .6f, 1.56f, 1.78f, H(0xf0b63a)); f.Tube(-.14f, .62f, .95f, 1.06f, .015f, dark); f.Ball(-.14f, .62f, 1.08f, new(.035f), H(0xd8483c)); foreach (float a in new[] { .05f, .15f }) f.Tube(a, .62f, .95f, .97f, .03f, H(0xf4e9d0)); }); }); Many(S(9, 4), Tv); Many(S(7, 6), () => Shelf(1.4f)); break;
            case "salon": Many(S(7, 5), () => Wall1(1.0f, 1.35f, 1.8f, f => { f.Box(-.45f, .45f, 0, .02f, .95f, 1.75f, H(0xa9d2dc)); f.Box(-.5f, .5f, 0, .32f, .78f, .83f, wood); f.Tube(0, .92f, 0, .42f, .05f, steel); f.Tube(0, .92f, 0, .04f, .26f, steel); f.Box(-.27f, .27f, .66f, 1.16f, .42f, .54f, dark); f.Box(-.25f, .25f, 1.12f, 1.24f, .54f, 1.05f, dark); f.Tube(-.3f, .15f, .83f, 1.0f, .03f, cloth); })); Sofa(1.5f); Counter(1.1f); Shelf(.9f); Plant(); break;
            case "takeaway": Counter(MathF.Min(2.6f, MathF.Sqrt(area) * .5f)); Many(S(18, 2), () => Wall1(.7f, .65f, 1.9f, f => { f.Box(-.35f, .35f, 0, .6f, 0, 1.9f, H(0xb3261e)); f.Box(-.3f, .3f, .6f, .62f, .25f, 1.6f, H(0xa9d2dc)); for (int k = 0; k < 15; k++) f.Tube(-.22f + k % 5 * .11f, .63f, .35f + k / 5 * .42f, .55f + k / 5 * .42f, .035f, H(Bright[k % 7])); })); Many(S(12, 6), () => Table(.8f, .7f, 2)); Many(2, () => Wall1(1.2f, .4f, .5f, f => { f.Box(-.6f, .6f, .02f, .4f, .4f, .46f, wood); f.Legs(.58f, .04f, .38f, .4f, wood); })); break;
            case "pub": { float w = MathF.Min(4, MathF.Sqrt(area) * .55f); if (!Against(q, w, 1.7f, 2.0f, f => { f.Box(-w / 2, w / 2, 0, .3f, 0, .9f, wood); for (int k = 0; k < 3; k++) { f.Box(-w / 2, w / 2, 0, .22f, 1.1f + k * .32f, 1.13f + k * .32f, wood); for (float a = -w / 2 + .1f; a < w / 2 - .05f; a += .15f) f.Tube(a, .11f, 1.13f + k * .32f, 1.33f + k * .32f, .035f, H(Bright[(int)(a * 40 + 400 + k * 3) % 7])); } f.Box(-w / 2, w / 2, 1.2f, 1.6f, 0, 1.05f, wood); f.Box(-w / 2 - .04f, w / 2 + .04f, 1.12f, 1.7f, 1.05f, 1.11f, H(0x4a2c18)); for (int k = -1; k <= 1; k++) { f.Tube(k * .28f, 1.35f, 1.11f, 1.45f, .025f, H(0xd6a640)); f.Tube(k * .28f, 1.35f, 1.4f, 1.55f, .035f, H(Bright[k + 2])); } }, longest: true)) Counter(1.8f); Many(S(9, 12), () => Table(.8f, .7f, 2)); Many(3, () => Sofa(1.6f)); Many(2, Plant); break; }
            case "church": { var d = Doors.Count > 0 ? Doors[0].Ref.Out : axis; var far = q.In.MinBy(p => Vector2.Dot(p, d)); Against(q, 2.0f, 1.2f, .5f, f => { f.Box(-1, 1, .4f, 1.1f, 0, .95f, white); f.Box(-1.04f, 1.04f, .36f, 1.14f, .95f, 1.0f, H(0xd6a640)); f.Box(-.03f, .03f, .1f, .16f, 1.0f, 1.9f, H(0xd6a640)); f.Box(-.22f, .22f, .1f, .16f, 1.5f, 1.56f, H(0xd6a640)); }); Rows(q, .85f, .85f, 4.2f, 1.6f, (f, w) => { f.Box(-w / 2, w / 2, .1f, .5f, .4f, .46f, wood); f.Box(-w / 2, w / 2, .05f, .1f, 0, .95f, wood); foreach (float a in new[] { -w / 2, w / 2 - .05f }) f.Box(a, a + .05f, .05f, .52f, 0, .7f, wood); }, true); break; }
            case "class": Against(q, 2.4f, .1f, 1.9f, f => { f.Box(-1.2f, 1.2f, 0, .04f, .85f, 1.85f, wood); f.Box(-1.14f, 1.14f, .04f, .05f, .9f, 1.8f, H(0x2f5a45)); }); Desk(); Rows(q, 1.0f, .75f, 1.2f, 1.2f, (f, w) => { f.Box(-w / 2, w / 2, .45f, .95f, .62f, .67f, wood); f.Legs(w / 2, .47f, .93f, .62f, steel); foreach (float a in new[] { -.28f, .28f }) { f.Box(a - .17f, a + .17f, .02f, .36f, .36f, .41f, cloth); f.Box(a - .17f, a + .17f, 0, .04f, .41f, .75f, cloth); f.Legs(.17f, .02f, .36f, .36f, steel); } }, true); Many(3, Books); break;
            case "hall": Rows(q, .55f, .7f, 3.6f, 1.8f, (f, w) => { int n = (int)(w / .6f); for (int k = 0; k < n; k++) { float a = -w / 2 + (k + .5f) * w / n; f.Box(a - .2f, a + .2f, .08f, .48f, .42f, .47f, cloth); f.Box(a - .2f, a + .2f, .04f, .08f, .47f, .9f, cloth); foreach (float x in new[] { a - .19f, a + .16f }) foreach (float z in new[] { .08f, .45f }) f.Box(x, x + .03f, z, z + .03f, 0, .42f, steel); } }, true); Desk(); Many(2, Plant); break;
            case "garage": Many(2, () => Wall1(1.6f, .55f, 1.0f, f => { f.Box(-.8f, .8f, 0, .55f, .82f, .88f, wood); f.Legs(.8f, .02f, .53f, .82f, wood); f.Box(-.6f, -.2f, .1f, .35f, .88f, 1.08f, H(0xb3261e)); f.Box(.2f, .5f, .2f, .26f, .88f, .93f, steel); })); Shelf(1.0f, 1.7f); Crates(); Wall1(.65f, .65f, .8f, f => { for (int k = 0; k < 3; k++) { f.Tube(0, .32f, k * .2f, k * .2f + .18f, .3f, dark); f.Tube(0, .32f, k * .2f + .01f, k * .2f + .185f, .15f, H(0x55555c)); } }); break;
            case "works": { int sd = r.Next(900); float tall = MathF.Min(Tops[0] - Floors[0] - .6f, 3.6f); if (area > 90) Rows(q, 1.1f, 2.7f, 11, 2.6f, (f, w) => { for (float a = -w / 2; a <= w / 2 + .01f; a += 1.2f * 2) foreach (float b in new[] { 0, 1.02f }) f.Box(a - .04f, a + .04f, b, b + .08f, 0, tall, H(0x2f6fa8)); for (float y = .15f; y < tall - .5f; y += 1.15f) { f.Box(-w / 2, w / 2, 0, 1.1f, y, y + .09f, H(0xe08a2c)); int n = (int)(w / 1.15f); for (int k = 0; k < n; k++) { int h = (k * 73 + (int)(y * 40) * 31 + sd) & 1023; if (h % 4 == 0) continue; float a = -w / 2 + (k + .1f) * w / n; f.Box(a, a + w / n * .8f, .1f, 1.0f, y + .09f, y + .5f + h % 5 * .1f, H(new[] { 0xb98a56, 0xa5763f, 0x8c98a0, 0xc9a06a, 0x5f7f92 }[h % 5])); } } }); Many(S(60, 6), () => Wall1(1.8f, .75f, 1.0f, f => { f.Box(-.9f, .9f, 0, .75f, .84f, .92f, wood); f.Legs(.9f, .02f, .73f, .84f, steel); f.Box(-.6f, -.1f, .1f, .5f, .92f, 1.25f, H(0x4d9950)); f.Box(.3f, .6f, .2f, .3f, .92f, 1.0f, steel); })); Many(S(40, 8), Crates); break; }
        }
    }

    // ------------------------------------------------------------ geometry
    static readonly int[] Paper = [0xe9dcc0, 0xcfdccb, 0xd9c7b8, 0xc9d6de, 0xe6cfa8, 0xd8c9d6, 0xefe6d4], Carpets = [0x8a5a4a, 0x5f7a72, 0x7a6a8a, 0xa08a62, 0x4f667a, 0x8f4a45];
    /// One floor of the building, ready to upload.
    public MeshBuilder Build(int level)
    {
        var m = new MeshBuilder(); var rng = new Random(Shell.Id * 31 + level); foreach (var q in Rooms) if (q.Level == level) Shape(m, q, rng); if (level + 1 < Floors.Count) Flight(m, level); if (level > 0) Rail(m, level); foreach (var i in Items) if (i.Level == level) i.Draw(m); foreach (var i in hung) if (i.Level == level) i.Draw(m); return m;
    }
    static Vector3 V3(Vector2 p, float y) => new(p.X, y, p.Y);
    void Shape(MeshBuilder m, Room q, Random rng)
    {
        float y0 = Floors[q.Level], y1 = Tops[q.Level]; bool wet = q.Use is "bath" or "kitchen", bare = q.Use is "works" or "garage" or "store", shop = q.Use is "market" or "takeaway" or "salon" or "corridor" or "class"; uint wc = H(bare ? 0xb9b3a6 : Paper[rng.Next(Paper.Length)]), fc = H(bare ? 0x9a978f : wet || shop ? 0xe4dcc8 : rng.Next(2) == 0 ? 0xa9743f : Carpets[rng.Next(Carpets.Length)]); var fm = bare ? Bostin.Mat.Solid : wet || shop ? Bostin.Mat.FloorTile : (fc & 0xffffff) == (H(0xa9743f) & 0xffffff) ? Bostin.Mat.Boards : Bostin.Mat.Carpet;
        if (q.Use is "pub" or "church" or "games" or "hall") { fc = H(0x8a5a30); fm = Bostin.Mat.Boards; } wc = wc & 0xffffff | (bare || wet ? 40u : 255u) << 24; var ax = axis; var ay = new Vector2(-ax.Y, ax.X); var tris = Ears(q.In); Rect? hole = Floors.Count > 1 && q.Stairs ? StairRect() : null;
        void Flat(float y, bool up, uint c, Mat mt, Rect? cut) { foreach (var t in tris) foreach (var piece in cut is { } h ? Minus(t, h) : [t]) { uint k = (uint)m.V.Count; foreach (var p in piece) m.V.Add(new(V3(p, y), up ? Vector3.UnitY : -Vector3.UnitY, new(Vector2.Dot(p, ax), Vector2.Dot(p, ay)), c, mt)); for (uint i = 1; i + 1 < piece.Length; i++) { m.I.Add(k); m.I.Add(k + i); m.I.Add(k + i + 1); } } }
        Flat(y0, true, fc, fm, q.Level > 0 ? hole : null); Flat(y1, false, H(0xf6f0e2), Bostin.Mat.Solid, q.Level + 1 < Floors.Count ? hole : null);
        uint trim = H(bare ? 0x8f8a80 : 0xfaf6ea); int n = q.S.Count; for (int i = 0; i < n; i++)
        {
            Vector2 a = q.In[i], d = q.S[i].D, o = -q.S[i].In * q.S[i].T; float len = Vector2.Dot(q.In[(i + 1) % n] - a, d); if (len < .02f) continue; var hs = Openings(q, i); var cuts = new SortedSet<float> { 0, len }; foreach (var h in hs) { cuts.Add(h.a); cuts.Add(h.b); } var xs = cuts.ToArray(); Vector3 At(float s, float y, float t) => V3(a + d * s, y) + new Vector3(o.X, 0, o.Y) * t;
            for (int k = 0; k + 1 < xs.Length; k++)
            {
                float s0 = xs[k], s1 = xs[k + 1], mid = (s0 + s1) / 2, y = y0; if (s1 - s0 < 1e-4f) continue; var here = hs.Where(h => h.a < mid && h.b > mid).OrderBy(h => h.y0).ToList(); void Face(float lo, float hi) { if (hi - lo > .002f) m.Quad(At(s1, lo, 0), At(s0, lo, 0), At(s0, hi, 0), At(s1, hi, 0), wc, Bostin.Mat.Wallpaper, new(s1, lo - y0), new(s0, hi - y0)); }
                foreach (var h in here) { Face(y, h.y0); y = MathF.Max(y, h.y1); } Face(y, y1); if (here.Count == 0 || here[0].y0 > y0 + .12f) { var p0 = At(s0, y0, 0) - new Vector3(o.X, 0, o.Y) * (.014f / q.S[i].T); var p1 = At(s1, y0, 0) - new Vector3(o.X, 0, o.Y) * (.014f / q.S[i].T); var u = new Vector3(0, .11f, 0); m.Quad(p1, p0, p0 + u, p1 + u, trim, Bostin.Mat.Solid); m.Quad(p1 + u, p0 + u, At(s0, y0 + .11f, 0), At(s1, y0 + .11f, 0), trim, Bostin.Mat.Solid); }
            }
            foreach (var h in hs)
            { // the sides of the hole, then a frame
                m.Quad(At(h.a, h.y0, 0), At(h.a, h.y0, 1), At(h.a, h.y1, 1), At(h.a, h.y1, 0), trim, Bostin.Mat.Solid); m.Quad(At(h.b, h.y0, 1), At(h.b, h.y0, 0), At(h.b, h.y1, 0), At(h.b, h.y1, 1), trim, Bostin.Mat.Solid); m.Quad(At(h.a, h.y1, 0), At(h.b, h.y1, 0), At(h.b, h.y1, 1), At(h.a, h.y1, 1), trim, Bostin.Mat.Solid); m.Quad(At(h.a, h.y0, 0), At(h.b, h.y0, 0), At(h.b, h.y0, 1), At(h.a, h.y0, 1), h.hole is { IsDoor: false } ? trim : H(0x6d5a48), Bostin.Mat.Solid);
                void Bar(float s0, float s1, float lo, float hi, float t, float th, uint c) => m.Box((At(s0, lo, t) + At(s1, hi, t)) / 2, d, (s1 - s0) / 2, (hi - lo) / 2, th, c, Bostin.Mat.Solid, true);
                if (h.hole is { IsDoor: false } win)
                {
                    uint c = win.Colour | 0xff000000; float w = h.b - h.a, th = .05f; Bar(h.a, h.b, h.y0, h.y0 + th, .8f, .025f, c); Bar(h.a, h.b, h.y1 - th, h.y1, .8f, .025f, c); Bar(h.a, h.a + th, h.y0, h.y1, .8f, .025f, c); Bar(h.b - th, h.b, h.y0, h.y1, .8f, .025f, c); int bars = win.Kind == Hole.Glass ? (int)MathF.Round(w / 1.5f) : w > 1.3f ? 3 : w > .8f ? 2 : 1; for (int k = 1; k < bars; k++) { float s = h.a + w * k / bars; Bar(s - .02f, s + .02f, h.y0, h.y1, .8f, .02f, c); }
                    if (win.Kind == Hole.Window) { Bar(h.a - .06f, h.b + .06f, h.y0 - .04f, h.y0, -.2f, .07f, trim); if (q.Use is "living" or "bed" or "openplan" or "studio" or "dining") { uint cc = H(Cloth[(Shell.Id + q.Level * 3 + i) % Cloth.Length]); Bar(h.a - .16f, h.b + .16f, h.y1 + .05f, h.y1 + .08f, -.9f, .015f, H(0x5e3b22)); foreach (int z in new[] { 0, 1 }) for (int f = 0; f < 3; f++) { float s = z == 0 ? h.a - .13f + f * .09f : h.b + .04f - f * .09f; Bar(s, s + .085f, MathF.Max(y0 + .15f, h.y0 - .15f), MathF.Min(h.y1 + .06f, y1 - .01f), f == 1 ? -.75f : -.6f, .022f, cc); } } }
                }
                else { float t = -.012f / q.S[i].T, w = .07f; Bar(h.a - w, h.a, y0, h.y1 + w, t, .014f, trim); Bar(h.b, h.b + w, y0, h.y1 + w, t, .014f, trim); Bar(h.a, h.b, h.y1, h.y1 + w, t, .014f, trim); }
            }
        }
        // a lamp overhead, or a row of tubes in the bigger rooms
        void Lamp(Vector2 c) { if (!World.Within(q.In, c) || hole is { } hr && hr.Hits(new(c, ax, .2f, .2f))) return; if (Homely || q.Use is "pub" or "church" || q.Level > 0) { float drop = MathF.Min(.35f, y1 - y0 - 1.95f); if (drop > .1f) m.Cylinder(V3(c, y1), V3(c, y1 - drop), .012f, .012f, 5, H(0x3a3634), Bostin.Mat.Solid, false); drop = MathF.Max(drop, .06f); m.Blob(V3(c, y1 - drop - .04f), new(.075f, .07f, .075f), 1, H(0xffe2a0), Bostin.Mat.Glow); if (Homely && drop > .1f) m.Cylinder(V3(c, y1 - drop - .06f), V3(c, y1 - drop + .10f), .19f, .11f, 12, H(Cloth[(Shell.Id + n) % Cloth.Length]), Bostin.Mat.Solid, false); } else m.Box(V3(c, y1 - .05f), ax, .62f, .04f, .08f, H(0xfff2cc), Bostin.Mat.Glow, true); }
        float u0 = q.In.Min(p => Vector2.Dot(p, ax)), u1 = q.In.Max(p => Vector2.Dot(p, ax)), v0 = q.In.Min(p => Vector2.Dot(p, ay)), v1 = q.In.Max(p => Vector2.Dot(p, ay)), gap = q.Area > 500 ? 9 : 5; int nu = Math.Max(1, (int)((u1 - u0) / gap)), nv = Math.Max(1, (int)((v1 - v0) / gap)); for (int x = 0; x < nu; x++) for (int z = 0; z < nv; z++) Lamp(ax * M.Lerp(u0, u1, (x + .5f) / nu) + ay * M.Lerp(v0, v1, (z + .5f) / nv));
    }
    void Flight(MeshBuilder m, int j)
    {
        float lo = Floors[j], hi = Floors[j + 1], top = Tops[j]; int n = Math.Max(8, (int)MathF.Round((hi - lo) / .19f)); uint side = H(0xefe6d2), tread = H(Carpets[Shell.Id % Carpets.Length]); var ax = StairU;
        for (int k = 0; k < n; k++) { float s0 = Run * k / n, s1 = Run * (k + 1) / n, y = M.Lerp(lo, hi, (k + 1f) / n), b = j == 0 ? lo : MathF.Max(lo, y - .34f); if (k == n - 1) y -= .004f; var c = StairAt + StairU * (s0 + s1) / 2 + StairV * StairW / 2; m.Box(V3(c, (b + y) / 2), ax, (s1 - s0) / 2, (y - b) / 2, StairW / 2 - .01f, side, Bostin.Mat.Solid, true); m.Box(V3(c, y + .006f), ax, (s1 - s0) / 2, .008f, StairW / 2 - .12f, tread, Bostin.Mat.Carpet); }
        // handrail up the open side, and the edge of the opening above
        uint wood = H(0x7a4e2c); Vector2 e = StairAt + StairV * (StairW - .04f); Vector3 P(float f, float up) => V3(e + StairU * Run * f, M.Lerp(lo, hi, f) + up); m.Cylinder(P(0, .95f), P(1, .95f), .03f, .03f, 7, wood, Bostin.Mat.Solid); foreach (float f in new[] { 0f, 1f }) m.Cylinder(P(f, 0), P(f, 1.02f), .045f, .045f, 8, wood, Bostin.Mat.Solid); for (int k = 1; k < n; k++) m.Cylinder(P((k + .0f) / n, 0), P((k + .0f) / n, .93f), .013f, .013f, 5, side, Bostin.Mat.Solid, false);
        var h = StairRect(); for (int i = 0; i < 4; i++) { var a = h.Corner(new[] { 0, 1, 3, 2 }[i]); var b = h.Corner(new[] { 1, 3, 2, 0 }[i]); m.Quad(V3(a, top), V3(b, top), V3(b, hi), V3(a, hi), side, Bostin.Mat.Solid); }
    }
    void Rail(MeshBuilder m, int level)
    {
        if (level + 1 < Floors.Count) return; uint wood = H(0x7a4e2c), white = H(0xefe6d2); float y = Floors[level]; Vector2 a = StairAt, b = StairAt + StairV * StairW, c = b + StairU * Run; void Run_(Vector2 p, Vector2 q) { m.Cylinder(V3(p, y + .95f), V3(q, y + .95f), .03f, .03f, 7, wood, Bostin.Mat.Solid); int n = (int)(Vector2.Distance(p, q) / .13f); for (int k = 1; k < n; k++) { var x = Vector2.Lerp(p, q, (float)k / n); m.Cylinder(V3(x, y), V3(x, y + .94f), .013f, .013f, 5, white, Bostin.Mat.Solid, false); } foreach (var x in new[] { p, q }) m.Cylinder(V3(x, y), V3(x, y + 1.03f), .045f, .045f, 8, wood, Bostin.Mat.Solid); } Run_(a, b); Run_(b, c);
    }
    /// Ear clipping. Copes with the odd shapes map footprints come in.
    public static List<Vector2[]> Ears(Vector2[] poly)
    {
        var l = new List<Vector2>(); foreach (var p in poly) if (l.Count == 0 || Vector2.Distance(l[^1], p) > .002f) l.Add(p); float a = 0; for (int i = 0; i < l.Count; i++) a += M.Cross(l[i], l[(i + 1) % l.Count]); if (a < 0) l.Reverse(); var o = new List<Vector2[]>();
        while (l.Count > 3)
        {
            int best = -1; float score = -1e9f; for (int i = 0; i < l.Count; i++) { Vector2 p = l[(i - 1 + l.Count) % l.Count], q = l[i], s = l[(i + 1) % l.Count]; float c = M.Cross(q - p, s - q); if (c <= 1e-7f) { if (MathF.Abs(c) <= 1e-5f) { best = i; score = 1e9f; } continue; } if (l.Any(x => x != p && x != q && x != s && M.Cross(q - p, x - p) >= -1e-6f && M.Cross(s - q, x - q) >= -1e-6f && M.Cross(p - s, x - s) >= -1e-6f)) continue; float k = c / MathF.Max((q - p).LengthSquared(), MathF.Max((s - q).LengthSquared(), (p - s).LengthSquared())); if (k > score) { score = k; best = i; } }
            if (best < 0) break; Vector2 u = l[(best - 1 + l.Count) % l.Count], w = l[(best + 1) % l.Count]; if (MathF.Abs(M.Cross(l[best] - u, w - l[best])) > 1e-6f) o.Add([u, l[best], w]); l.RemoveAt(best);
        }
        if (l.Count == 3) o.Add(l.ToArray()); return o;
    }
    /// A convex piece with a rectangle taken out of it.
    static IEnumerable<Vector2[]> Minus(Vector2[] t, Rect h)
    {
        var rest = t.ToList(); foreach (var (n, e) in new[] { (h.U, h.Hu), (-h.U, h.Hu), (h.V, h.Hv), (-h.V, h.Hv) })
        {
            List<Vector2> o = new(), i = new(); float D(Vector2 p) => Vector2.Dot(p - h.C, n) - e; for (int k = 0; k < rest.Count; k++) { Vector2 a = rest[k], b = rest[(k + 1) % rest.Count]; float da = D(a), db = D(b); (da > 0 ? o : i).Add(a); if (da > 0 != db > 0) { var x = Vector2.Lerp(a, b, da / (da - db)); o.Add(x); i.Add(x); } }
            if (o.Count > 2) yield return o.ToArray(); rest = i; if (rest.Count < 3) yield break;
        }
    }
}

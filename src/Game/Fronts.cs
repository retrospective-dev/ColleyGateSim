using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Shopfronts that change: the sign, the colours, what is in the window and what has been thrown through it.
public sealed partial class App
{
    sealed class Front { public string Key = ""; public InstancedMesh? Sign, Glass, Cover; }
    readonly Dictionary<Place, Front> fronts = new();
    /// What a shop sells, for the window: 0 groceries, 1 hot food, 2 hair, 3 baking, 4 games, 5 car parts, 6 pub, 7 carpets, 8 washing.
    public static uint Wares(string? name)
    { if (name == "Cradley Nick") return 9; /* notices, and nothing for sale */
        if (name == null) return 0; string t = " " + name.ToLowerInvariant() + " "; bool Has(params string[] w) => w.Any(t.Contains);
        if (Has("suds", "laund", "wash")) return 8; if (Has("rug", "carpet", "floor")) return 7; if (Has("tyre", "motor", "auto", "garage", " mot ")) return 5; if (Has(" arms ", " inn ", "bacon", "puddler", "witch", " bar ", "tavern", "barrel")) return 6; if (Has("bake", "bakes", "cake")) return 3;
        if (Has("groom", "barber", "hair", "beauty", "nail", "salon", "tan ", "cut above")) return 2; if (Has("game", "geek", "comput", "phone", "coin", "tech", "repair")) return 4; if (Has("pizza", "grill", "balti", "chop", "fish", "kebab", "chicken", "chinese", "cafe", "cob", "tandoori", "curry", "burger", "batter", "kitchen")) return 1; return 0;
    }
    static string TheirSign(Place p) => "Grubb's " + p.What;
    Front Paper(Place p)
    {
        bool grubb = p.Crew; var (_, colour, ink) = Sim.ShopPaints[p.Paint]; if (grubb) (colour, ink) = (0x4a1c6b, 0xf6d64a); string say = grubb ? TheirSign(p) : p.Sign, key = $"{say}|{colour}|{p.Awning && !grubb}|{p.Broken}|{p.Shut > 0}"; if (!fronts.TryGetValue(p, out var f)) fronts[p] = f = new(); if (f.Key == key) return f; f.Sign?.Dispose(); f.Glass?.Dispose(); f.Cover?.Dispose(); f.Key = key; f.Cover = null;
        var sh = p.Door.Shell; var door = p.Door.Door; int e = door.Edge; var d = sh.Dir(e); var o = sh.Out(e); var cuts = sh.Cuts.Where(c => c.edge == e).Select(c => c.s).Append(0).Append(sh.Len(e)).OrderBy(x => x).ToArray(); float u0 = cuts.Last(c => c <= door.Mid), u1 = cuts.First(c => c > door.Mid), s0 = u0 + .15f, w = u1 - u0 - .3f, y0 = door.Floor; var origin = p.Door.At; var d3 = new Vector3(d.X, 0, d.Y);
        Vector3 On(float s, float y, float outw) { var q = sh.P[e] + d * s + o * outw - origin; return new(q.X, y - y0, q.Y); } uint col = M.Hex(colour), pale = M.Hex(ink); void Bx(MeshBuilder b, float s, float wide, float a, float t, float deep, uint c, Mat m = Mat.Plain) => b.Box(On(s + wide / 2, (a + t) / 2, deep / 2), d, wide / 2, (t - a) / 2, deep / 2, c, m, true);
        var g = new MeshBuilder(); Bx(g, s0 - .11f, w + .22f, y0 + 2.35f, y0 + 3.01f, .235f, col); Bx(g, s0 - .02f, w + .04f, y0 + 2.41f, y0 + 2.44f, .25f, pale); Bx(g, s0 - .02f, w + .04f, y0 + 2.92f, y0 + 2.95f, .25f, pale); float size = MathF.Min(.44f, .44f * (w - .4f) / font.Width(say, .44f)); font.World(g, say, On(s0 + w / 2, y0 + 2.68f, .25f), d3, size, pale);
        var hang = On(s0 + w - .1f, y0 + 3.42f, .52f); g.Box(hang, o, .42f, .30f, .045f, col, Mat.Plain, true); g.Box(hang + new Vector3(0, .34f, 0), o, .5f, .02f, .02f, M.Hex(0x1c1a20), Mat.Plain, true); string small = grubb ? "GRUBB" : p.What; foreach (int z in new[] { -1, 1 }) font.World(g, small, hang + d3 * .055f * z, new Vector3(-o.X, 0, -o.Y) * z, MathF.Min(.18f, .18f * .74f / font.Width(small, .18f)), pale);
        var panes = sh.Holes.Where(h => h.Edge == e && h.Kind == Hole.Glass && h.Mid > u0 && h.Mid < u1).ToList(); foreach (var h in panes) Bx(g, h.S0, h.Width, y0 - .25f, h.Y0, .075f, col);
        if (p.Awning && !grubb) { float ay = y0 + 2.38f, ad = 1.05f; int st = Math.Max(4, (int)(w / .4f)); for (int q = 0; q < st; q++) { float a0 = s0 + w * q / st, a1 = s0 + w * (q + 1) / st; uint c = q % 2 == 0 ? col : M.Hex(0xf4ecd8); g.Quad(On(a0, ay - .34f, ad), On(a1, ay - .34f, ad), On(a1, ay, .24f), On(a0, ay, .24f), c, Mat.Plain); g.Quad(On(a0, ay - .50f, ad), On(a1, ay - .50f, ad), On(a1, ay - .34f, ad), On(a0, ay - .34f, ad), c, Mat.Plain); } }
        var gl = new MeshBuilder(); uint sort = Wares(p.Name) << 28 | 7u << 24; foreach (var h in panes) gl.Quad(On(h.S0, h.Y0, .056f), On(h.S1, h.Y0, .056f), On(h.S1, h.Y1, .056f), On(h.S0, h.Y1, .056f), col & 0xffffff | sort, Mat.ShopGlass, default, new(MathF.Max(1, MathF.Round(h.Width / 1.5f)) * 1.5f, 1.9f));
        if (p.Shut > 0 || p.Broken) { var c = new MeshBuilder(); if (p.Shut > 0) { foreach (var h in panes) Bx(c, h.S0, h.Width, h.Y0, h.Y1, .10f, M.Hex(0x9aa0a4), Mat.Cladding); if (panes.Count > 0) font.World(c, "CLOSED", On(panes[0].Mid, y0 + 1.5f, .11f), d3, .30f, M.Hex(0xc8202c)); } else foreach (var h in panes.Take(1)) { uint wood = M.Hex(0xc89a5c); for (int i = 0; i < 3; i++) { float cy = h.Y0 + .45f + i * .52f, lean = (i % 2 == 0 ? .10f : -.08f); var a = On(h.S0 + h.Width * .06f, cy - lean, .09f); var b2 = On(h.S0 + h.Width * .80f, cy + lean, .09f); var up = new Vector3(0, .12f, 0); c.Quad(a - up, b2 - up, b2 + up, a + up, wood, Mat.Boards, default, new(h.Width * .74f, .24f)); } } f.Cover = new(c); }
        f.Sign = new(g); f.Glass = new(gl); return f;
    }
    void ShopFronts()
    {
        foreach (var f in fronts.Values) { f.Sign?.Items.Clear(); f.Glass?.Items.Clear(); f.Cover?.Items.Clear(); } if (!sim.Playing) return;
        foreach (var p in sim.Places)
        {
            if (p.Sort != Sort.Shop || !(p.Crew || p.Mine) || !Near(p.At, 260)) continue; var f = Paper(p); var m = Matrix4x4.CreateTranslation(new(p.Door.At.X, p.Door.Door.Floor, p.Door.At.Y)); f.Sign!.Add(m, new(1, 1, 1, 0)); if (sim.Showing?.Shell == p.Door.Shell) continue; f.Glass!.Add(m, new(1, 1, 1, 1 + .98f * (p.Crew ? .35f + .6f * p.Grip : p.Stock) + (p.Broken ? 2 : 0))); f.Cover?.Add(m, new(1, 1, 1, 0));
        }
    }
    IEnumerable<InstancedMesh> FrontMeshes() { foreach (var f in fronts.Values) { if (f.Sign != null) yield return f.Sign; if (f.Glass != null) yield return f.Glass; if (f.Cover != null) yield return f.Cover; } }

    void Lot()
    {
        foreach (var h in sim.Heavies) if (Near(h.P.Pos, 170)) { var p = h.P; Figure(p.Pos, sim.Map.Ground(p.Pos), M.Yaw(p.Dir), p.Down > 0 ? p.Seed : p.Phase, p.Down > 0 ? 1 : h.Walk, p.Scale, p.Skin, p.Top, p.Legs, p.Hair, p.Speed > 3, p.Style, new() { Seed = p.Seed + .01f, Tilt = p.Tilt, Lift = p.Lift, Punch = h.Swing, Wind = p.Down <= 0 ? h.Wind : 0, Gun = h.Kind == Sort_.Bat ? 4 : 0 }); }
        if (junkM.Length > 8) foreach (var b in sim.Bottles) junkM[8].Add(Matrix4x4.CreateScale(.55f) * Matrix4x4.CreateFromYawPitchRoll(b.T * 9, b.T * 13, 0) * Matrix4x4.CreateTranslation(b.At), new(1, 1, 1, 0));
        foreach (var q in sim.Places) if (q.Mine && !q.Crew && q.Guard is { } g && Near(q.At, 120)) { int k = Math.Abs(g.Name.Sum(c => c * 7)); var side = M.RightOf(q.Out); var at = q.Door.At + q.Out * .75f + side * (Vector2.Dot(q.At - q.Door.At, side) > 0 ? -1 : 1) * (q.Door.Door.Width / 2 + .45f); Figure(at, sim.Map.Ground(at), M.Yaw(q.Out), 0, 0, 1.08f, People.Skins[k % People.Skins.Length], new(.09f, .09f, .11f), new(.08f, .08f, .10f), People.Hairs[k % People.Hairs.Length], false, 1, new() { Seed = 1 + k % 19 }); }
    }

    /// A warning over anyone about to swing, and how much fight is left in them.
    void Warnings(float W, float H)
    {
        foreach (var h in sim.Heavies) { if (h.Out || !h.Cross || !Near(h.P.Pos, 30)) continue; float top = 1.95f * h.P.Scale; if (Project(sim.On(h.P.Pos, top), W, H) is not { } q) continue; if (h.P.Down <= 0) { float full = h.Kind switch { Sort_.Hard => 100, Sort_.Bat => 38, Sort_.Thrower => 20, _ => 38 }; Bar(q.X - 24, q.Y - 6, 48, 6, h.Life / full, h.Open > 0 ? M.Hex(0xffd21f) : M.Hex(0xff5a3a)); } if (h.Wind > 0) Outline("!", q.X, q.Y - 62, 48, h.Kind == Sort_.Hard ? M.Hex(0xff3020) : M.Hex(0xffd21f)); }
        if (sim.Combo > 1) Outline(sim.Combo == 3 ? "BOSTIN'!" : "x" + sim.Combo, W / 2 + 90, H / 2 - 30, 38, M.Hex(0xffd21f));
    }

    // ---- who holds what, on the map
    void Turf(Func<Vector2, Vector2> P, float k)
    {
        foreach (var p in sim.Places) if (p.Price > 0 && (p.Mine || p.Crew)) { var c = P(p.At); float r = (p.Sort == Sort.House ? 45 : 85 + 15 * p.Level) * k; ui.Enso(c.X, c.Y, r, 1, p.Crew ? M.Hex(0x7a2fc0, .55f) : M.Hex(0x35c24a, .55f), true); }
    }
    void Closing(float W, float H)
    {
        var s = sim; if (s.Ended <= 0) return; float a = M.Clamp(s.Ended, 0, 1) * M.Clamp((14 - s.Ended) * 2, 0, 1); float w = 760, h = 330, x = W / 2 - w / 2, y = H / 2 - h / 2; ui.Brush(x - 10, y - 10, w + 20, h + 20, M.Hex(0xfbf6e6, .97f * a)); ui.BrushText(s.Duty ? "Case closed" : "It's your town now", W / 2, y + 14, 76, M.Hex(0xe5401c, a), .5f);
        (string, string)[] l = [("Worth", $"£{s.Worth:n0}, {s.Title}"), ("Property", $"{s.Owns} of {s.ForSale} places"), ("Police", s.Points > 0 || s.Duty ? s.RankName : "Never signed up"), ("Days", s.DayNo.ToString())]; for (int i = 0; i < l.Length; i++) { ui.Text(l[i].Item1, W / 2 - 24, y + 122 + i * 34, 22, M.Hex(0x6d5648, a), 1); ui.Text(l[i].Item2, W / 2 + 4, y + 122 + i * 34, 22, M.Hex(0x2b1a1c, a)); } ui.Text("The town's still open. Big Nev's coat is in your wardrobe", W / 2, y + 282, 18, M.Hex(0x6d5648, a), .5f);
    }
}

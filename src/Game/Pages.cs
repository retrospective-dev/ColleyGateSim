using System.Numerics;
using Bostin;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace ColleyGate.Game;

public sealed partial class Sim
{
    /// The road to wherever was marked by hand, shown on the radar when nothing else needs it.
    public Path? PinWay; float pinT;
    public void PinTick(float dt) { if (Pin is not { } p || !Playing) { PinWay = null; return; } if (Vector2.Distance(p, Focus) < 12) { Pin = null; PinWay = null; Say("You're there"); return; } if ((pinT -= dt) <= 0) { pinT = 1.5f; PinWay = Flying ? null : Roads.Go(Focus, p, Car?.F ?? default); } }
}

/// The map, the bag and the progress page.
public sealed partial class App
{
    // ------------------------------------------------------------ the map
    Vector2 mapC, dragFrom; float mapZ = 2.2f; int layer; bool dragging, dragged, mapFresh; sealed record Spot_(Vector2 At, uint Col, string Name, int Layer, float R, string Mark = "");
    static readonly string[] Layers = ["Everything", "Jobs and stories", "Races", "Property", "Things to find", "Getting about"]; readonly List<Spot_> spots = new();
    float MapK(float W, float H) => MathF.Min((W - 40) / (2 * sim.Map.HX), (H - 40) / (2 * sim.Map.HZ)) * mapZ;
    void OpenMap() { bigMap = !bigMap; bag = false; mapC = sim.Focus; mapFresh = true; dragging = false; }
    void MapKeys(KeyboardState k, float dt)
    {
        var fb = win.ClientSize; float sc = MathF.Max(.6f, fb.Y / 900f); var scr = new Vector2(fb.X, fb.Y) / sc; var mouse = new Vector2(win.MouseState.X, win.MouseState.Y) / sc; float K = MapK(scr.X, scr.Y); var mv = new Vector2((k.IsKeyDown(Keys.D) || k.IsKeyDown(Keys.Right) ? 1 : 0) - (k.IsKeyDown(Keys.A) || k.IsKeyDown(Keys.Left) ? 1 : 0), (k.IsKeyDown(Keys.S) || k.IsKeyDown(Keys.Down) ? 1 : 0) - (k.IsKeyDown(Keys.W) || k.IsKeyDown(Keys.Up) ? 1 : 0)) + pad.Pad.Left * new Vector2(1, -1); mapC += mv * dt * 620 / K;
        float zoom = win.MouseState.ScrollDelta.Y * .18f + (pad.Pad.RT - pad.Pad.LT) * dt * 1.8f + ((k.IsKeyDown(Keys.Equal) ? 1 : 0) - (k.IsKeyDown(Keys.Minus) ? 1 : 0)) * dt * 1.8f; if (zoom != 0) { var at = win.MouseState.ScrollDelta.Y != 0 ? (mouse - scr / 2) / K : default; mapZ = Math.Clamp(mapZ * MathF.Exp(zoom), 1, 9); mapC += at - at * K / MapK(scr.X, scr.Y); K = MapK(scr.X, scr.Y); }
        bool down = win.MouseState.IsButtonDown(MouseButton.Left); if (mapFresh) { if (!down) mapFresh = false; } else if (down) { if (!dragging) { dragging = true; dragged = false; dragFrom = mouse; } if (dragged || Vector2.Distance(mouse, dragFrom) > 6) { dragged = true; mapC -= new Vector2(win.MouseState.Delta.X, win.MouseState.Delta.Y) / sc / K; } } else if (dragging) { dragging = false; if (!dragged) Tack(mapC + (mouse - scr / 2) / K, 12 / K); }
        mapC = new(Math.Clamp(mapC.X, -sim.Map.HX, sim.Map.HX), Math.Clamp(mapC.Y, -sim.Map.HZ, sim.Map.HZ)); if (Hit(Keys.Tab)) { layer = (layer + 1) % Layers.Length; sim.Audio.Click(); } if (Hit(Keys.Enter) || Hit(Keys.Space)) Tack(mapC, 14 / K); if (Hit(Keys.C)) mapC = sim.Focus; if (Hit(Keys.Backspace) && sim.Pin != null) { sim.Pin = null; sim.Audio.Click(); }
    }
    /// Sticks the pin in, or takes it out if it is already there. It jumps to anything close by.
    void Tack(Vector2 at, float reach) { sim.Audio.Click(); if (sim.Pin is { } old && Vector2.Distance(old, at) < reach) { sim.Pin = null; return; } sim.Pin = spots.Where(s => Vector2.Distance(s.At, at) < reach).OrderBy(s => Vector2.Distance(s.At, at)).Select(s => (Vector2?)s.At).FirstOrDefault() ?? at; }
    void Collect()
    {
        spots.Clear(); var s = sim; if (!s.Playing) return; void Add(Vector2 at, uint c, string n, int l, float r = 6, string mark = "") => spots.Add(new(at, c, n, l, r, mark));
        foreach (var f in s.Features) { int l = f is Finds ? 4 : f is Choppers ? 5 : f is Trials ? 2 : 1; foreach (var (at, col, n) in f.Marks) Add(at, M.Hex(col), n, l, 6, n == "?" ? "?" : ""); }
        foreach (var q in s.Booths) Add(q.At, M.Hex(0x22c7e8), "Phone box: call for a car", 5, 5); foreach (var h in s.Hoardings) if (!h.Down) Add(h.At, M.Hex(0xe9dfc8), "Slick Homes board", 4, 3.5f); for (int i = 0; i < s.SpeedCams.Count; i++) { float best = s.Count("Camera " + i); Add(s.SpeedCams[i].At, best >= 60 ? M.Hex(0x35c24a) : best >= 45 ? M.Hex(0xffa02a) : M.Hex(0xf6e21e), best > 0 ? $"Speed camera, best {best:0} mph" : "Speed camera", 4, 3.5f); }
        Add(s.Pit.At, M.Hex(0xe5501c), "The Pit: fist fights for cash", 1, 7); foreach (var h in s.Hosts) Add(h.L.At, M.Hex(0xffb81f), h.League ? $"{h.L.Name}: Street League, round {s.League}" : $"{h.L.Name}: race for money, {(s.Wins(h.Race) is var won and > 0 ? $"beaten {won} time{(won == 1 ? "" : "s")}" : "not beaten yet")}", 2, 8, "!"); foreach (var p in s.Places) Add(p.At, PlaceColour(p), p.Name + (p.Crew ? ", held by the Grubbs" : p.Mine ? s.Home == p ? ", home" : ", yours" : p.Price > 0 ? $", £{p.Cost:n0}" : ""), 3, 7, "£"); if (s.Job == null && !s.Duty && !s.Opening) Add(s.Giver.At, M.Hex(0xff4fa0), s.Giver.Name + ": next job", 1, 9, "!"); if (s.Aim() is { } aim) Add(aim, M.Hex(0xff4fa0), s.Job?.Now.Text ?? "Goal", 1, 9, "!");
    }
    void BigMap(float W, float H)
    {
        var m = sim.Map; Collect(); if (offscreen && mapC == default) mapC = sim.Focus; float k = MapK(W, H), w = 2 * m.HX * k, h = 2 * m.HZ * k; Vector2 P(Vector2 q) => new(W / 2 + (q.X - mapC.X) * k, H / 2 + (q.Y - mapC.Y) * k); var o = P(new(-m.HX, -m.HZ)); ui.Rect(0, 0, W, H, M.Hex(0xe9dcbc)); ui.Map(o.X, o.Y, w, h, new(0, 0), new(1, 0), new(1, 1), new(0, 1), 0); if (sim.Playing && layer is 0 or 3) Turf(P, k);
        bool On(Vector2 q, float by = 0) => q.X > -by && q.X < W + by && q.Y > -by && q.Y < H + by; var used = new List<(float a, float b, float c, float d)> { (0, 0, W, 74), (0, H - 58, W, H) }; bool Fits((float a, float b, float c, float d) b) { foreach (var u in used) if (b.a < u.c && b.c > u.a && b.b < u.d && b.d > u.b) return false; return true; }
        var show = spots.Where(s => (layer == 0 || s.Layer == layer) && On(P(s.At), 20)).ToList(); foreach (var s in show) { var c = P(s.At); used.Add((c.X - s.R, c.Y - s.R, c.X + s.R, c.Y + s.R)); }
        var seen = new HashSet<string>(); foreach (var e in roadNames ??= [.. m.Edges.Where(e => e.n != "" && e.Len > 25).OrderBy(e => e.Rank).ThenByDescending(e => e.Len)]) { if (mapZ < 2 && e.Rank > 4 && e.Len < 170 || seen.Contains(e.n)) continue; var q = P(new Path(e.Pts).Pos(e.Len / 2, out _)); if (!On(q)) continue; float s = (e.Rank <= 3 ? 15 : 12) * MathF.Min(1.25f, .85f + mapZ * .08f), tw = ui.Width(e.n, s) + 8; var b = (q.X - tw / 2, q.Y - s * .7f, q.X + tw / 2, q.Y + s * .7f); if (!Fits(b)) continue; used.Add(b); seen.Add(e.n); ui.Rect(b.Item1, b.Item2, tw, s * 1.4f, M.Hex(0xf4e8cc, .85f), 3); ui.Text(e.n, q.X, b.Item2 + s * .06f, s, Ink, .5f); }
        if (sim.Pin != null && sim.PinWay is { } way && sim.Job == null && sim.Race == null) Trail(way, P, M.Hex(0x1f9fe0)); if (sim.Job?.Way is { } jw) Trail(jw, P, M.Hex(0xff4fa0));
        foreach (var s in show.OrderBy(s => s.R)) { var c = P(s.At); float r = s.R * MathF.Min(1.5f, .8f + mapZ * .14f); ui.Enso(c.X, c.Y, r + 2, 1, M.Hex(0x15101a), true); ui.Enso(c.X, c.Y, r, 1, s.Col, true); if (s.Mark != "" && r > 6) ui.Text(s.Mark, c.X, c.Y - r * .82f, r * 1.5f, M.Hex(0x15101a), .5f); }
        var look = offscreen || Prompt.Pad ? new Vector2(W / 2, H / 2) : new Vector2(win.MouseState.X, win.MouseState.Y) / ui.Scale; var near = show.Where(s => Vector2.Distance(P(s.At), look) < 16).MinBy(s => Vector2.Distance(P(s.At), look)); if (mapZ > 3.2f) foreach (var s in show) if (s != near) { var c = P(s.At); float nw = ui.Width(s.Name, 13) + 8; var b = (c.X + 11, c.Y - 9, c.X + 11 + nw, c.Y + 9); if (s.Name == "?" || !Fits(b)) continue; used.Add(b); ui.Rect(b.Item1, b.Item2, nw, 18, M.Hex(0xfaf4e4, .9f), 3); ui.Text(s.Name, c.X + 15, c.Y - 8, 13, Ink); }
        if (sim.Pin is { } pin) { var c = P(pin); ui.Tri(new(c.X - 7, c.Y - 18), new(c.X + 7, c.Y - 18), c, M.Hex(0x15101a)); ui.Enso(c.X, c.Y - 23, 12, 1, M.Hex(0x15101a), true); ui.Enso(c.X, c.Y - 23, 9.5f, 1, M.Hex(0x1f9fe0), true); } Arrow(P(sim.Focus), sim.Car?.Yaw ?? sim.Yaw, 11);
        if (Prompt.Pad) { ui.Enso(W / 2, H / 2, 15, 1, M.Hex(0x15101a)); ui.Rect(W / 2 - 1.5f, H / 2 - 8, 3, 16, M.Hex(0x15101a)); ui.Rect(W / 2 - 8, H / 2 - 1.5f, 16, 3, M.Hex(0x15101a)); } if (near != null) { var c = P(near.At); string n = near.Name == "?" ? "Something worth a look" : near.Name; float nw = ui.Width(n, 20) + 32, x = Math.Clamp(c.X - nw / 2, 8, W - nw - 8); ui.Brush(x, c.Y - 58, nw, 38, Panel); ui.Text(n, x + 16, c.Y - 51, 20, Ink); }
        ui.Brush(-20, -12, W + 40, 80, Panel); float tx = 28; for (int i = 0; i < Layers.Length; i++) { float tw = ui.BrushWidth(Layers[i], 26) + 36; if (i == layer) ui.Brush(tx, 12, tw, 44, Gold); ui.BrushText(Layers[i], tx + 18, 15, 26, i == layer ? Cream : Ink); tx += tw + 6; } if (tx < W - 200) ui.Text($"{(int)sim.Sky.Hour:00}:{(int)(sim.Sky.Hour % 1 * 60):00}   Day {sim.DayNo + 1}", W - 28, 22, 20, Dim, 1);
        ui.Brush(-20, H - 52, W + 40, 70, Panel); ui.Text(Prompt.Or("Click: set a marker     Drag or W A S D: move     Wheel: zoom     Tab: what to show     C: back to you     M: close", "A: set a marker     Left stick: move     LT RT: zoom     X: what to show     B: close"), W / 2, H - 37, 17, Ink, .5f);
    }
    Edge[]? roadNames;
    void Trail(Path w, Func<Vector2, Vector2> P, uint col) { float step = MathF.Max(6, w.Len / 400); var a = P(w.Pos(0, out _)); for (float d = step; d < w.Len; d += step) { var b = P(w.Pos(d, out _)); ui.Line(a, b, 5, col); a = b; } }

    // ------------------------------------------------------------ the bag
    bool bag; int bagSel; sealed record Thing(string Name, string Count, string Text, uint Col, Action? Do, string Verb, bool On = false);
    void OpenBag() { bag = !bag; bigMap = false; bagSel = 0; sim.Audio.Click(); }
    List<Thing> Carrying()
    {
        var l = new List<Thing>(); var f = sim.Add_On<Finds>(); string[] about = ["They've got you this far.", "Small, loud and frowned upon.", "Good for doors, vans and arguments.", "Uses bullets like they're free. They aren't."]; for (int i = 0; i < Sim.Guns.Length; i++) { int g = i; if (i > 0 && sim.Ammo[i] <= 0 && sim.Held != (Gun)i) continue; l.Add(new(Sim.Guns[i].Name, i == 0 ? "" : $"{sim.Ammo[i]} rounds", about[i], M.Hex(0x4c5560), () => { sim.Held = (Gun)g; }, "Hold", sim.Held == (Gun)i)); }
        for (int i = 0; i < Finds.Food.Length; i++) { int g = i; if (f.Has(i) > 0) l.Add(new(Finds.Food[i].Name, "x" + f.Has(i), $"{Finds.Food[i].Text} Gives back {Finds.Food[i].Heals} health.", M.Hex((int)Finds.Food[i].Colour), () => f.Consume(g), "Eat")); }
        if (f.Has(Finds.Maps) > 0) l.Add(new("Torn map", "x" + f.Has(Finds.Maps), "Somebody buried something and drew a cross on it. Read it to mark the spot.", M.Hex(0xe2b45a), () => f.Consume(Finds.Maps), "Read")); if (f.Grave != null) l.Add(new("Map you're following", "", f.Riddle + ". The red cross on your map is where to dig.", M.Hex(0xe02818), () => { sim.Pin = f.Grave; }, "Mark it")); return l;
    }
    (float x, float y, float w, float h) BagBox(float W, float H) { float w = MathF.Min(1280, W - 40), h = MathF.Min(800, H - 40); return (W / 2 - w / 2, H / 2 - h / 2, w, h); }
    void BagKeys()
    {
        var l = Carrying(); bagSel = Math.Clamp(bagSel, 0, l.Count - 1); int d = (Hit(Keys.Down) || Hit(Keys.S) ? 1 : 0) - (Hit(Keys.Up) || Hit(Keys.W) ? 1 : 0); if (d != 0) { bagSel = (bagSel + d + l.Count) % l.Count; sim.Audio.Click(); } var fb = win.ClientSize; float sc = MathF.Max(.6f, fb.Y / 900f); var mp = new Vector2(win.MouseState.X, win.MouseState.Y) / sc; var b = BagBox(fb.X / sc, fb.Y / sc); int hov = (int)MathF.Floor((mp.Y - b.y - 118) / 44); bool over = mp.X > b.x + 20 && mp.X < b.x + 400 && hov >= 0 && hov < l.Count; if (over && win.MouseState.Delta.LengthSquared > 0) bagSel = hov; if (Hit(Keys.Enter) || Hit(Keys.Space) || Hit(Keys.E) || over && win.MouseState.IsButtonPressed(MouseButton.Left)) { sim.Audio.Click(); l[bagSel].Do?.Invoke(); } if (Hit(Keys.Backspace)) bag = false;
    }
    void BagPage(float W, float H)
    {
        var (x, y, w, h) = BagBox(W, H); var l = Carrying(); bagSel = Math.Clamp(bagSel, 0, l.Count - 1); var f = sim.Add_On<Finds>(); var t = sim.Add_On<Tales>(); ui.Rect(0, 0, W, H, M.Hex(0x15101a, .45f)); ui.Brush(x, y, w, h, Panel); ui.BrushText("Your bag", x + 34, y + 14, 56, Gold); ui.Text($"£{sim.Cash:n0}", x + w - 40, y + 34, 26, Ink, 1); ui.Text($"Health {sim.Hp:0}", x + w - 190, y + 36, 20, Dim, 1);
        for (int i = 0; i < l.Count; i++) { var q = l[i]; float ry = y + 118 + i * 44; bool on = i == bagSel; if (on) ui.Brush(x + 20, ry, 384, 42, Gold); ui.Enso(x + 48, ry + 21, 13, 1, M.Hex(0x15101a), true); ui.Enso(x + 48, ry + 21, 10.5f, 1, q.Col, true); ui.Text(q.Name + (q.On ? " (in hand)" : ""), x + 74, ry + 10, 19, on ? Cream : Ink); ui.Text(q.Count, x + 390, ry + 11, 17, on ? Cream : Dim, 1); }
        float mx = x + 440, mw = w - 474; ui.BrushText($"Keepsakes  {f.FoundCount} of {Finds.Spots.Length}", mx, y + 92, 30, Ink); for (int s = 0; s < Finds.Sets.Length; s++) { float sy = y + 138 + s * 86; string set = Finds.Sets[s]; ui.Text(set, mx, sy, 17, f.Full(set) ? M.Hex(0x2f9c46) : Dim); int c = 0; for (int i = 0; i < Finds.Spots.Length; i++) if (Finds.Spots[i].Set == set) { float cw = mw / 4, cx = mx + c % 4 * cw, cy = sy + 24 + c / 4 * 28; bool got = f.Found(i); ui.Enso(cx + 9, cy + 11, 8, 1, got ? M.Hex(0xe2a432) : M.Hex(0xcdbf9f), true); string n = got ? Finds.Spots[i].Keep : f.Known(i) ? "Nearby" : "?"; ui.Text(n, cx + 24, cy + 1, MathF.Min(16, 16 * (cw - 30) / ui.Width(n, 16)), got ? Ink : Dim); c++; } }
        float ly = y + 138 + 5 * 86 + 6; ui.BrushText("The chain", mx, ly, 30, Ink); for (int i = 0; i < Tales.All.Length; i++) { bool got = t.HasLink(i); float cx = mx + 26 + i * (mw / 5); uint c = got ? M.Hex(0xe2a432) : M.Hex(0xcdbf9f); ui.Enso(cx, ly + 62, 20, 1, c); ui.Enso(cx, ly + 62, 16, 1, c); ui.Text(got ? Tales.All[i].Link : $"{Tales.All[i].Name}'s story", cx + 28, ly + 52, MathF.Min(15, 15 * (mw / 5 - 56) / ui.Width(got ? Tales.All[i].Link : $"{Tales.All[i].Name}'s story", 15)), got ? Ink : Dim); }
        var pick = l[bagSel]; ui.Rect(x + 24, y + h - 92, w - 48, 2, M.Hex(0xcdbf9f)); ui.Text(pick.Text, x + 34, y + h - 78, 19, Ink); ui.Text(Prompt.Or($"Enter: {pick.Verb.ToLowerInvariant()}     I: close", $"A: {pick.Verb.ToLowerInvariant()}     B: close"), x + 34, y + h - 44, 16, Dim); if (sim.ToastT > 0) Outline(sim.Toast, W / 2, 6, 28, Sun);
    }

    // ------------------------------------------------------------ progress
    sealed record Tick(string Name, float Have, float Need, string Say = "");
    (string head, Tick[] list)[] Standing()
    {
        var s = sim; var f = s.Add_On<Finds>(); var t = s.Add_On<Tales>(); var tr = s.Add_On<Trials>(); var ch = s.Add_On<Choppers>(); int cams = Enumerable.Range(0, Sim.CamCount).Count(i => s.Count("Camera " + i) >= 60);
        return [
            ("Story", [new("Main jobs", Math.Min(s.Story, Sim.Jobs.Length), Sim.Jobs.Length), new("Side story chapters", t.ChaptersDone, Tales.ChapterCount), new("Links of the chain", t.Links, Tales.All.Length), new("Mates", s.Add_On<Mates>().Count, 4), new("Heists", s.Add_On<Heists>().Done, 3), new("Cases solved", s.Count("Cases solved"), 10), new("Police rank", s.Rank, 5, s.Points > 0 || s.Duty ? s.RankName : "Not signed up"), new("The Grubbs", s.Nev, 2, s.Nev == 2 ? "Gone" : $"{s.Places.Count(q => q.Crew)} places")]),
            ("Driving and flying", [new("Races won", s.Won.Count, Sim.Races.Length), new("Race grades", Sim.Races.Sum(r => Math.Min(s.Wins(r.Name), Sim.Grades.Length)), Sim.Races.Length * Sim.Grades.Length), new("Street League", s.League - 1, 40), new("Trial medals", tr.All.Count(c => tr.MedalOf(c.T) > 0), tr.All.Count()), new("Sky courses", Enumerable.Range(0, Choppers.Courses.Length).Count(i => ch.MedalOf(i) > 0), Choppers.Courses.Length), new("Cars", s.Owned.Count, Sim.Deals.Length), new("Cars for Sparky", s.Add_On<Chopshop>().Sold, 10), new("Taxi fares", s.Count("Fares"), 25), new("Speed cameras at 60", cams, Sim.CamCount)]),
            ("Exploring", [new("Places found", f.FoundCount, Finds.Spots.Length), new("Full sets", f.SetsDone, Finds.Sets.Length), new("Lookouts", Enumerable.Range(0, f.LookoutCount).Count(f.Climbed), f.LookoutCount), new("Buried treasure", s.Count("Treasures"), 25), new("Golden gnomes", s.Found.Count, Sim.GnomeCount), new("Slick Homes boards", s.Hoardings.Count(h => h.Down), Sim.BoardCount), new("Pub games won", s.Count("Pub games won"), 5), new("Pit rounds", s.Count("Pit rounds"), 10)]),
            ("Business", [new("Property", s.Owns, s.ForSale), new("People on the payroll", s.Payroll.Count, 5), new("Trophies", s.Add_On<Homes_>().Trophies, 10), new("Achievements", s.Feats.Count, Sim.AllFeats.Length)])];
    }
    void ProgressPage(float W, float H)
    {
        var all = Standing(); var f = sim.Add_On<Finds>(); float x = 104, y = 214, cw = MathF.Min(420, (W - 250) / 3), top = all.SelectMany(a => a.list).Average(q => Math.Clamp(q.Have / q.Need, 0, 1)); ui.BrushText($"{top * 100:0}%", 56 + ProgressW(W) - 44, 118, 78, Gold, 1); ui.Text($"£{sim.Cash:n0} in hand     Worth £{sim.Worth:n0}, {sim.Title}     Day {sim.DayNo + 1}", x + 300, 158, 19, Dim);
        void List(string head, Tick[] l, float lx, ref float ly) { ui.BrushText(head, lx, ly, 28, Ink); ly += 38; foreach (var q in l) { bool done = q.Have >= q.Need; float u = Math.Clamp(q.Have / q.Need, 0, 1); ui.Text(q.Name, lx, ly, 16, Ink); ui.Text(q.Say != "" ? q.Say : $"{q.Have:n0} of {q.Need:n0}", lx + cw - 36, ly, 16, done ? M.Hex(0x2f9c46) : Dim, 1); ui.Rect(lx, ly + 22, cw - 36, 6, M.Hex(0xd9cba8), 3); if (u > 0) ui.Rect(lx, ly + 22, MathF.Max(6, (cw - 36) * u), 6, done ? M.Hex(0x2f9c46) : Gold, 3); ly += 38; } ly += 14; }
        float a = y, b = y, c = y; List(all[0].head, all[0].list, x, ref a); List(all[3].head, all[3].list, x + 2 * cw, ref c); List(all[1].head, all[1].list, x + cw, ref b); List(all[2].head, all[2].list, x + 2 * cw, ref c);
        if (sim.Playing) { ui.BrushText($"Today's list  £{f.Worth} each", x, a, 26, Ink); a += 34; for (int i = 0; i < 3; i++) { var q = f.Today(i); bool on = f.Ticked(i); ui.Enso(x + 9, a + 11, 8, 1, on ? M.Hex(0x2f9c46) : M.Hex(0xcdbf9f), true); ui.Text(q.Text, x + 26, a + 1, 16, on ? M.Hex(0x2f9c46) : Ink); ui.Text(on ? "Done" : q.Miles ? $"{MathF.Min(f.Done(i) / q.Need, 1):P0}" : $"{MathF.Min(f.Done(i), q.Need):0}/{q.Need:0}", x + cw - 36, a + 1, 15, Dim, 1); a += 25; } ui.Text(f.Streak > 0 ? $"{f.Streak} days running" : "Finish all three for a torn map", x, a + 3, 15, Dim); }
        float M_(string t) => sim.Count(t) / 1609.34f; string[] stats = [$"Driven {M_("Driven"):n1} miles, walked {M_("Walked"):n1}, flown {M_("Flown"):n1}", $"Best drift {sim.Count("Best drift"):n0}     Races run {sim.Count("Races run"):n0}", $"Knocked out {sim.Count("Knocked out"):n0}     Smashed {sim.Count("Smashed"):n0}", $"Parcels flown {sim.Count("Parcels"):n0}     Fed {sim.Count("Eaten"):n0} times"]; for (int i = 0; i < stats.Length; i++) ui.Text(stats[i], x + cw, b + 4 + i * 23, 15, Dim);
    }
    static float ProgressW(float W) => MathF.Min(1330, W - 112);
}

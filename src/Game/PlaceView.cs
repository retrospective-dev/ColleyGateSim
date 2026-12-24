using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// Boards outside property, the page for each, calls to answer and places on the map.
public sealed partial class App
{
    readonly Dictionary<(Place, int), InstancedMesh> boardM = new(); int placeRow; Place? placeWas;
    static uint PlaceColour(Place p) => p.Sort switch { Sort.Nick => M.Hex(0x2a66ff), Sort.Supplier => M.Hex(0xff8a1c), _ => p.Crew ? M.Hex(0x9a4be0) : p.Mine ? M.Hex(0x35c24a) : M.Hex(0xf4e8cc) };
    MeshBuilder Board(Place p)
    {
        bool mine = p.Mine && !p.Crew; // two posts and a board, lettered on both sides; faces -z
        var b = new MeshBuilder(); uint post = M.Hex(0xf4f0e4), back = p.Sort == Sort.Nick ? M.Hex(0x1c3f9c) : p.Sort == Sort.Supplier ? M.Hex(0xd8641a) : p.Crew ? M.Hex(0x4a1c6b) : mine ? M.Hex(0x1f7a3a) : M.Hex(0xc8202c), pale = M.Hex(0xfdf6e3); b.Box(new(-.52f, .95f, 0), Vector2.UnitX, .035f, .95f, .035f, post, Mat.Plain); b.Box(new(.52f, .95f, 0), Vector2.UnitX, .035f, .95f, .035f, post, Mat.Plain); b.Box(new(0, 1.45f, 0), Vector2.UnitX, .62f, .37f, .03f, back, Mat.Plain); b.Box(new(0, 1.84f, 0), Vector2.UnitX, .65f, .025f, .05f, post, Mat.Plain); b.Box(new(0, 1.07f, 0), Vector2.UnitX, .65f, .025f, .05f, post, Mat.Plain);
        string top = p.Sort switch { Sort.Nick => "POLICE", Sort.Supplier => "CASH & CARRY", _ => p.Crew ? "GRUBB'S" : mine ? "SOLD" : "FOR SALE" }, low = p.Sort switch { Sort.Nick => "Recruits wanted", Sort.Supplier => p.What, _ => mine || p.Crew ? p.Name : $"£{p.Cost:n0}" };
        foreach (int z in new[] { -1, 1 }) { var r = new Vector3(z, 0, 0); font.World(b, top, new(0, 1.60f, z * .034f), r, MathF.Min(.27f, .27f * 1.12f / font.Width(top, .27f)), pale); font.World(b, low, new(0, 1.27f, z * .034f), r, MathF.Min(.20f, .20f * 1.12f / font.Width(low, .20f)), pale); } return b;
    }
    void PlaceBoards()
    {
        foreach (var m in boardM.Values) m.Items.Clear(); if (!sim.Playing) return; foreach (var p in sim.Places) if (Near(p.At, 140)) { int st = p.Crew ? 3 : p.Mine ? 1 : p.Cut ? 2 : 0; if (!boardM.TryGetValue((p, st), out var m)) boardM[(p, st)] = m = new(Board(p)); m.Add(Matrix4x4.CreateRotationY(-M.Yaw(p.Out)) * Matrix4x4.CreateTranslation(sim.Map.On(p.At, 0)), new(1, 1, 1, 0)); }
    }
    void PlaceKeys(int move, bool go, bool back)
    {
        if (sim.Visiting is not { } p) return; string pageWas = sim.Page; if (sim.Lettering) { if (typing != 3) { typing = 3; typed = p.Sign; } return; } if (placeWas != p) { placeWas = p; placeRow = 0; } var l = sim.Choices(p); if (l.Count > 0) { placeRow = (placeRow + move + l.Count) % l.Count; if (move != 0) sim.Audio.Click(); if (go) { if (l[placeRow].Can) { l[placeRow].Do(); placeRow = Math.Clamp(placeRow, 0, Math.Max(0, sim.Choices(p).Count - 1)); } else { sim.Audio.Thud(.15f); sim.Say("You can't do that yet"); } } } if (back) { if (sim.Page.StartsWith("hire")) sim.Page = "staff"; else if (sim.Page != "") sim.Page = ""; else sim.Visiting = null; } if (sim.Page != pageWas) placeRow = 0; if (sim.Visiting == null) placeWas = null;
    }
    void PlaceHud(float W, float H)
    {
        var s = sim; var p = s.Visiting!; if (placeWas != p) { placeWas = p; placeRow = 0; } var l = s.Choices(p); const float w = 620; float h = 268 + l.Count * 42 + (l.Count == 0 ? 40 : 0), x = 60, y = H / 2 - h / 2; ui.Brush(x - 26, y - 24, w + 52, h + 30, Panel); string head = p.Mine && !p.Crew ? p.Sign : p.Name; ui.BrushText(head, x, y - 12, MathF.Min(54, 54 * (w - 20) / ui.BrushWidth(head, 54)), p.Crew ? M.Hex(0x7a2fc0) : Gold); ui.Text(p.Crew ? p.What + ". Run by the Grubbs" : s.Page == "staff" || s.Page.StartsWith("hire") ? "Staff" : s.Page == "front" ? "Shopfront" : p.What, x + 2, y + 54, 19, Dim);
        var info = new List<(string, string, float)>(); if (p.Crew) { info.Add(("Grip", p.Grip > .7f ? "Dug in" : p.Grip > .4f ? "Loosening" : "Hanging on", p.Grip)); info.Add(("Asking", p.Name == Sim.Lair ? "Not for sale" : p.Mine ? "It's yours. They're squatting" : $"£{Sim.Asking(p):n0}", -1)); info.Add(("Case", $"{s.Evidence} evidence", -1)); }
        else switch (p.Sort)
        {
            case Sort.Nick: info.Add(("Rank", s.RankName, s.NextRank > 0 ? (float)s.Points / s.NextRank : 1)); info.Add(("Pay", $"£{s.Wage(60)} to £{s.Wage(s.Rank >= 2 ? 240 : 130)} a call", -1)); break; case Sort.Supplier: info.Add(("You own", s.Owns == 0 ? "Nothing yet. Buy a shop first" : $"{s.Owns} of {s.ForSale} places", -1)); break;
            case Sort.Shop: info.Add(("Takes", !p.Mine ? $"£{p.Hourly:0} an hour" : p.Shut > 0 ? $"Shut for {p.Shut:0} more hours" : $"£{Sim.Rate(p):0} an hour" + (p.Broken ? ", window broken" : p.War > 0 ? ", being undercut" : p.Bent ? ", dodgy" : ""), p.Mine && p.Hold < 1 ? p.Hold : -1)); if (p.Mine) { info.Add(("Stock", p.Stock < .01f ? "Empty shelves" : $"{p.Stock * Sim.ShelfHours:0.0} hours left", p.Stock)); if (p.Keeper == null) info.Add(("Till", $"£{p.Till:n0}", p.Till / p.TillMax)); } break;
            case Sort.Warehouse: info.Add(("Holds", p.Mine ? $"{p.Loads:0} of {p.Room} loads" : $"{p.Room} loads", p.Mine ? p.Loads / p.Room : -1)); info.Add(("", "Keeps your shops stocked for you", -1)); break; case Sort.House: if (p.Mine) { var b = s.Today; info.Add(("Today", $"£{b.Sales:n0} sales, £{b.Rent:n0} rent, £{b.Wages:n0} wages, £{b.Stock:n0} stock", -1)); info.Add(("Profit", $"£{b.Net:n0} so far. Yesterday £{s.Yesterday.Net:n0}", -1)); } info.Add(("", s.Home == p ? "You wake up here" : "Live in it, or let it out", -1)); if (!p.Mine) info.Add(("Rent", $"£{p.Price / 90f:0} an hour", -1)); break;
        }
        float ty = y + 88; foreach (var (a, t, f) in info) { ui.Text(a, x + 2, ty, 18, Dim); ui.Text(t, x + (a == "" ? 2 : 84), ty, 18, Ink); if (f >= 0) Bar(x + 380, ty + 6, 210, 11, M.Clamp(f, 0, 1), f < .15f ? M.Hex(0xff5a3a) : M.Hex(0x35c24a)); ty += 28; } ty = y + 182;
        for (int i = 0; i < l.Count; i++) { var c = l[i]; float ry = ty + i * 42; bool on = i == placeRow; if (on) ui.Brush(x - 8, ry - 3, w + 8, 41, c.Can ? Gold : M.Hex(0x8a7c70)); uint col = on ? M.Hex(0xfdf6e3) : c.Can ? Ink : M.Hex(0xa89c8c); ui.BrushText(c.Text, x + 10, ry, 27, col); ui.BrushText(c.Note, x + w - 16, ry, 27, col, 1); } if (l.Count == 0) ui.Text("Shops and warehouses you own will be listed here", x + 2, ty, 18, Dim);
        if (l.Count > 0 && l[Math.Clamp(placeRow, 0, l.Count - 1)].Hint is { Length: > 0 } hint) ui.Text(hint, x + 2, y + h - 52, 18, Ink); ui.Text(s.Page == "" ? Prompt.Or("Up and down to choose    Enter to do it    E to leave", "Up and down to choose    A to do it    B to leave") : Prompt.Or("Up and down to choose    Enter to do it    E to go back", "Up and down to choose    A to do it    B to go back"), x + w / 2, y + h - 22, 16, Dim, .5f); Outline($"£{s.Cash:n0}", W - 26, 22, 40, M.Hex(0x8cf07a), 1); Outline(s.Title, W - 26, 70, 26, M.Hex(0xffd21f), 1);
        SignBox(W, H); if (s.ToastT > 0) { float a = M.Clamp(s.ToastT * 2, 0, 1), tw = ui.BrushWidth(s.Toast, 27) + 60; ui.Brush(W * .72f - tw / 2, H - 120, tw, 52, M.Hex(0xf4e8cc, .95f * a)); ui.BrushText(s.Toast, W * .72f, H - 116, 27, M.Hex(0x2b1a1c, a), .5f); }
    }
    void TypeSign(OpenTK.Windowing.GraphicsLibraryFramework.KeyboardState k)
    {
        if (typed.Length > 22) typed = typed[..22]; if (Hit(OpenTK.Windowing.GraphicsLibraryFramework.Keys.Backspace) && typed.Length > 0) typed = typed[..^1]; if (Hit(OpenTK.Windowing.GraphicsLibraryFramework.Keys.Enter)) { sim.Rename(typed); typing = 0; }
    }
    void SignBox(float W, float H) { if (typing != 3) return; ui.Brush(W / 2 - 330, H / 2 - 90, 660, 180, Ink); ui.Brush(W / 2 - 322, H / 2 - 82, 644, 164, Panel); ui.Text("What should the sign say?", W / 2, H / 2 - 64, 20, Dim, .5f); ui.BrushText(typed + (time * 2 % 1 < .5f ? "|" : " "), W / 2, H / 2 - 34, 46, Ink, .5f); ui.Text(Prompt.Or("Enter to hang it    Esc to leave it    Empty for the old name", "Up and down for letters, right to add    A to hang it    B to leave it"), W / 2, H / 2 + 44, 16, Dim, .5f); }
    void TipHud(float W, float H)
    {
        if (sim.Ringing is not { } t || !sim.Playing) return; float w = MathF.Max(ui.BrushWidth(t.Text, 27) + 60, 420), x = W / 2 - w / 2 + MathF.Sin(time * 40) * 3 * MathF.Max(0, 1 - (t.For - t.Left) * 2), y = 104; ui.Brush(x, y, w, 104, Panel); float nw = ui.BrushWidth(t.From, 28) + 36; ui.Brush(x + 18, y - 24, nw, 42, sim.Duty ? M.Hex(0x1c3f9c) : Gold); ui.BrushText(t.From, x + 18 + nw / 2, y - 21, 28, M.Hex(0xfdf6e3), .5f); ui.BrushText(t.Text, W / 2, y + 22, 27, Ink, .5f); ui.Text(Prompt.Or("N to answer", "D-pad up to answer"), W / 2, y + 62, 17, Dim, .5f); Bar(x + 30, y + 90, w - 60, 5, t.Left / t.For, M.Hex(0x22c7e8));
    }
    /// Numbered on the map, with the names down the side.
    void MapPlaces(Func<Vector2, Vector2> P, float W, float x1)
    {
        int n = 0; float x = MathF.Min(x1 + 16, W - 316), y = 46; ui.Brush(x, y - 26, 300, 60 + sim.Places.Count * 25, Panel); ui.BrushText("Property", x + 18, y - 20, 28, Gold); y += 18; foreach (var p in sim.Places) { n++; var c = P(p.At); uint col = PlaceColour(p); ui.Enso(c.X, c.Y, 10, 1, M.Hex(0x15101a), true); ui.Enso(c.X, c.Y, 8.4f, 1, col, true); uint ink = p.Mine || p.Crew || p.Price == 0 ? M.Hex(0xffffff) : Ink; ui.Text(n.ToString(), c.X, c.Y - 7, 12, ink, .5f); ui.Enso(x + 24, y + 9, 10, 1, M.Hex(0x15101a), true); ui.Enso(x + 24, y + 9, 8.4f, 1, col, true); ui.Text(n.ToString(), x + 24, y + 2, 12, ink, .5f); ui.Text(p.Name, x + 42, y, 16, Ink); ui.Text(p.Crew ? "Grubbs" : p.Mine ? sim.Home == p ? "Home" : "Yours" : p.Price > 0 ? $"£{p.Cost:n0}" : "", x + 268, y, 16, p.Crew ? M.Hex(0x7a2fc0) : p.Mine ? M.Hex(0x1f7a3a) : Dim, 1); y += 25; }
    }
}

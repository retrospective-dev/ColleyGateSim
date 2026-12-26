using System.Numerics;
namespace ColleyGate.Game;

/// Names for the shops the map leaves blank. All made up, handed out from the middle of town so the high street is never short.
public static class ShopNames
{
    static readonly string[] All =
    [
        "The Soggy Biscuit Cafe", "Pear Shaped Greengrocer", "Spine Tinglers Books", "Haddock Enough Fish Shop", "Fringe Benefits Hair", "Screw Loose Hardware", "Bloomin' Marvellous Florist", "Bready Or Not Bakery", "Wind Up Toys", "Eye Spy Opticians", "Deflated Tyres", "Forty Winks Beds",
        "Naan Better Curry", "Yesterday's News", "Meat Cute Butchers", "Sole Survivor Shoes", "Dead Battery Phones", "Wishy Washy Launderette", "Drip Drip Ices", "Magnolia Again Paints", "Groove Yard Records", "Corner Cut Stores", "Comb Over Barbers", "Second Helpings Charity Shop",
        "Brew Ha Ha Cafe", "Paws For Thought Pets", "Pile High Carpets", "Bun Intended Burgers", "Think Ink Tattoos", "Moving Story Lettings", "Spoke Too Soon Cycles", "Gobstopper Sweets", "Bitter Pill Chemist", "Turn It Off Computers", "Tough As Nails", "Lettuce Eat Greengrocer",
        "Shady Business Blinds", "Skewer Crossing Kebabs", "Grape Expectations Wines", "Sew What Fabrics", "Key Moment Locksmith", "Loaf Of Luxury Bakery", "Pane In The Glass Glazing", "Petal Pushers Florist", "Bits And Bobs Stores", "Fade Away Barbers", "Hook Line Tackle", "Page Turner Books",
        "Mugs Game Cafe", "Grate Expectations Fires", "Sit Happens Sofas", "Nut Case Hardware", "Treble Maker Music", "Wing And A Prayer Chicken", "Tat Trick Gifts", "Hair We Are Salon", "Open Ish Convenience", "Bright Spark Lighting", "Fetch Pets", "Crumbs Bakery",
        "Drip Dry Plumbing", "Slice Of Life Pizza", "Wheely Good Tyres", "Nice To Meat You Butchers", "Pop Bang Party", "Four Eyes Opticians", "Plaice Holder Fish Shop", "Soap Opera Launderette", "Stop Press News", "Lace Case Shoes", "Nan's Kettle", "Scoop Dreams Ices"
    ];
    public static void Fill(Building[] all)
    {
        var used = all.SelectMany(b => b.Signs).Select(s => s.name).ToHashSet(); int n = 0, empty = 0; string[] own = ["The Merry Puddler", "Side Of Bacon", "Jade Teapot"];
        foreach (var b in all.Where(b => b.k == "shop" && b.p.Length > 2 && !b.Signs.Any(s => own.Contains(s.name))).OrderBy(b => b.p[0][0] * b.p[0][0] + b.p[0][1] * b.p[0][1]).ThenBy(b => b.p[0][0]))
        {
            var give = b.Signs.ToList();
            foreach (int i in Enumerable.Range(0, Math.Min(b.p.Length, b.w.Length)).OrderBy(i => i == b.d ? 0 : 1))
            { // the same test the builder uses for where a shopfront goes
                float L = Vector2.Distance(Map.V(b.p[i]), Map.V(b.p[(i + 1) % b.p.Length])); int on = b.Signs.Count(s => s.edge == i); if (L <= 3 || on == 0 && !(b.w[i] == 2 && (i == b.d || L > 5))) continue; int units = Math.Max(1, Math.Max((int)MathF.Round(L / 7f), on));
                if (on == 0 && give.Count > 0) { var same = give.Select(g => g.name).Distinct().ToList(); for (int u = 0; u < units; u++) give.Add((same[u % same.Count], i)); continue; } // a second front on the same shop
                for (int u = on; u < units; u++) { if (u > 0 && u == units - 1 && ++empty % 9 == 0) break; if (n >= All.Length) break; string name = All[n++]; used.Add(name); give.Add((name, i)); }
            }
            b.Signs = [.. give];
        }
    }
}

using System.Numerics;
using Bostin;
namespace ColleyGate.Game;

/// What somebody looks like, as a row of choices.
public sealed class Getup
{
    public int Skin, Hair, HairCol, Eyes = 1, Head, Build = 1, Top, TopCol = -1, Legs, LegCol = -1, Shoe, ShoeCol, Extra; public Getup Copy() => (Getup)MemberwiseClone();
    public static readonly Vector3[] Skins = [new(.88f, .69f, .57f), new(.95f, .80f, .71f), new(.76f, .56f, .42f), new(.60f, .40f, .28f), new(.45f, .29f, .20f), new(.33f, .21f, .15f)], HairCols = [new(.16f, .10f, .06f), new(.05f, .045f, .05f), new(.38f, .22f, .10f), new(.80f, .60f, .24f), new(.66f, .22f, .07f), new(.62f, .62f, .66f), new(.90f, .24f, .50f), new(.12f, .50f, .72f), new(.16f, .58f, .28f)], EyeCols = [new(.36f, .19f, .08f), new(.10f, .42f, .78f), new(.16f, .52f, .26f), new(.55f, .34f, .10f), new(.28f, .38f, .46f)];
    public static readonly Vector3[] Cloth = [new(.13f, .17f, .5f), new(.74f, .10f, .10f), new(.06f, .34f, .20f), new(.95f, .66f, .08f), new(.93f, .88f, .76f), new(.05f, .05f, .07f), new(.38f, .39f, .42f), new(.42f, .05f, .16f), new(.34f, .62f, .86f), new(.90f, .30f, .54f), new(.92f, .40f, .08f), new(.40f, .22f, .56f), new(.34f, .24f, .15f)];
    public static readonly string[] Dyes = ["Navy", "Red", "Green", "Gold", "Cream", "Black", "Grey", "Claret", "Sky blue", "Pink", "Orange", "Violet", "Brown"], Hairs = ["Spikes", "Long", "Beanie", "Quiff", "Bun", "Baseball cap", "Bob", "Curls", "Crop", "Parting", "Ponytail"], Tops = ["Hoodie", "Jacket", "T-shirt", "Jumper", "Puffer", "Overcoat"], Bottoms = ["Jeans", "Joggers"], Shoes = ["Trainers", "Boots"], Extras = ["Nothing", "Glasses", "Beard", "Moustache", "Headphones", "Rucksack"], Builds = ["Slight", "Average", "Stout"], Heads = ["Soft", "Square", "Round"];
    public static readonly int[] HairKind = [0, 1, 2, 3, 4, 5, 7, 8, 9, 10, 11]; public int Kind => HairKind[Math.Clamp(Hair, 0, HairKind.Length - 1)];
    public int[] Pack() => [Skin, Hair, HairCol, Eyes, Head, Build, Top, TopCol, Legs, LegCol, Shoe, ShoeCol, Extra];
    public static Getup From(IReadOnlyList<int> v) { int At(int i, int lo, int n) => i < v.Count ? Math.Clamp(v[i], lo, n - 1) : lo; return new() { Skin = At(0, 0, Skins.Length), Hair = At(1, 0, Hairs.Length), HairCol = At(2, 0, HairCols.Length), Eyes = At(3, 0, EyeCols.Length), Head = At(4, 0, 3), Build = At(5, 0, 3), Top = At(6, 0, Tops.Length), TopCol = At(7, -1, Cloth.Length), Legs = At(8, 0, 2), LegCol = At(9, -1, Cloth.Length), Shoe = At(10, 0, 2), ShoeCol = At(11, 0, Cloth.Length + 1), Extra = At(12, 0, Extras.Length) }; }
    public Vector3 ShoeTint => ShoeCol == 0 ? new(.80f, .08f, .05f) : Cloth[ShoeCol - 1];
}
/// The mirror: change your face at home or the barber's, and buy clothes in the clothes shops.
public sealed class Looks : Feature
{
    public override string Name => "Looks"; static readonly string[] Clothes = ["Fancy That", "The Ribbon Box", "Buster's", "Velvet Moon"], Barbers = ["Short Back Barbers", "Clipper Row Barbers", "Curl Up Hair Salon", "The Hot Towel Barbers", "Sharp Side Grooming", "A Cut Above Nowt"]; public enum Kind { None, All, Clothes, Hair }
    Getup was = new(); Kind kind, here; float turn; Vector2 front; public Getup Me => Sim.Look;
    public override void Start() { var l = Enumerable.Range(0, 13).Select(i => (int)Load("L" + i, i is 3 or 5 ? 1 : i is 7 or 9 ? -1 : 0)).ToArray(); Sim.Look = Getup.From(l); }
    void Keep() { var p = Me.Pack(); for (int i = 0; i < p.Length; i++) Save("L" + i, p[i]); }
    public override void Update(float dt)
    {
        here = Kind.None; if (List != null) { Sim.Posing = true; turn += Now.Look.X * 2; Sim.Yaw = M.Yaw(front) + turn; Browse(dt); if (List == null) Sim.Posing = false; return; } if (!Sim.Inside || Sim.In is not { } i || !Free || Sim.AtDoor || i.LevelAt(Sim.Y) != 0) return; here = Clothes.Contains(i.Name) ? Kind.Clothes : Barbers.Contains(i.Name) ? Kind.Hair : Kind.None; if (here != Kind.None && !i.Play.Any(q => Close(q.at, 1.7f))) Offer(here == Kind.Clothes ? "Try some clothes on" : "Get your hair done");
    }
    public override bool Use() { if (List != null) return true; if (here == Kind.None) return false; Mirror(here); return true; }
    public int Bill { get { int n = 0; var m = Me; if (kind == Kind.Clothes) { if (m.Top != was.Top || m.TopCol != was.TopCol) n += 35; if (m.Legs != was.Legs || m.LegCol != was.LegCol) n += 25; if (m.Shoe != was.Shoe || m.ShoeCol != was.ShoeCol) n += 30; if (m.Extra != was.Extra && m.Extra is 1 or 4 or 5) n += 20; } if (kind == Kind.Hair) { if (m.Hair != was.Hair) n += 12; if (m.HairCol != was.HairCol) n += 15; if (m.Extra != was.Extra) n += 5; } return n; } }
    public void Mirror(Kind k, Action? after = null)
    {
        kind = k; was = Me.Copy(); turn = 0; float best = -1; front = M.Fwd(Sim.Yaw); for (int i = 0; i < 12; i++) { var f = M.Fwd(Sim.Yaw + i * M.Tau / 12); float d = 0; while (d < 3.2f && (Sim.Inside && Sim.In is { } q ? q.Contains(Player + f * (d + .2f)) && q.Push(Player + f * (d + .2f), Sim.Y, .12f) == Vector2.Zero : Sim.Map.Push(Player + f * (d + .2f), .2f) == Vector2.Zero)) d += .2f; if (d > best + .3f) { best = d; front = f; } } reach = MathF.Min(best, 2.7f);
        Show(new(k switch { Kind.Clothes => "Changing room", Kind.Hair => "In the chair", _ => "Who are you, then?" }, Rows, () => { Sim.Posing = false; int b = Bill; if (b > 0 && !Spend(b)) { Sim.Look = was; Say("You can't afford that. Everything back on the rail"); } else { if (b > 0) { Say($"Looking sharp. £{b}"); Sim.Tally("Spent on looks", b); } Keep(); Sim.Dirty = true; } after?.Invoke(); }, k == Kind.All ? "That's me" : "Pay and go"));
    }
    float reach = 2.7f; List<Pick> Rows()
    {
        var m = Me; var l = new List<Pick>(); static int Hex(Vector3 c) => ((int)(MathF.Pow(M.Clamp(c.X, 0, 1), .6f) * 255) << 16) | ((int)(MathF.Pow(M.Clamp(c.Y, 0, 1), .6f) * 255) << 8) | (int)(MathF.Pow(M.Clamp(c.Z, 0, 1), .6f) * 255); static int W(int v, int by, int lo, int n) => (v - lo + by + (n - lo)) % (n - lo) + lo;
        void R(string t, string note, Action<int> go, Vector3? dot = null) => l.Add(new(t, note, true, null, go, "Left and right to change. Move the camera to turn round", dot is { } d ? Hex(d) : -1)); bool all = kind == Kind.All;
        if (all) { R("Skin", $"{m.Skin + 1} of {Getup.Skins.Length}", d => m.Skin = W(m.Skin, d, 0, Getup.Skins.Length), Getup.Skins[m.Skin]); R("Face", Getup.Heads[m.Head], d => m.Head = W(m.Head, d, 0, 3)); R("Eyes", "", d => m.Eyes = W(m.Eyes, d, 0, Getup.EyeCols.Length), Getup.EyeCols[m.Eyes]); R("Build", Getup.Builds[m.Build], d => m.Build = W(m.Build, d, 0, 3)); }
        if (all || kind == Kind.Hair) { R("Hair", Getup.Hairs[m.Hair], d => m.Hair = W(m.Hair, d, 0, Getup.Hairs.Length)); R("Hair colour", "", d => m.HairCol = W(m.HairCol, d, 0, Getup.HairCols.Length), Getup.HairCols[m.HairCol]); }
        if (all || kind == Kind.Clothes) { R("Top", Getup.Tops[m.Top], d => m.Top = W(m.Top, d, 0, Getup.Tops.Length)); R("Top colour", m.TopCol < 0 ? Sim.Outfit.name : Getup.Dyes[m.TopCol], d => m.TopCol = W(m.TopCol, d, -1, Getup.Cloth.Length), m.TopCol < 0 ? Sim.Outfit.top : Getup.Cloth[m.TopCol]); R("Trousers", Getup.Bottoms[m.Legs], d => m.Legs = W(m.Legs, d, 0, 2)); R("Trouser colour", m.LegCol < 0 ? Sim.Outfit.name : Getup.Dyes[m.LegCol], d => m.LegCol = W(m.LegCol, d, -1, Getup.Cloth.Length), m.LegCol < 0 ? Sim.Outfit.legs : Getup.Cloth[m.LegCol]); R("Shoes", Getup.Shoes[m.Shoe], d => m.Shoe = W(m.Shoe, d, 0, 2)); R("Shoe colour", "", d => m.ShoeCol = W(m.ShoeCol, d, 0, Getup.Cloth.Length + 1), m.ShoeTint); }
        R(kind == Kind.Hair ? "Whiskers" : "Extras", Getup.Extras[m.Extra], d => m.Extra = kind == Kind.Hair ? m.Extra is 2 ? 3 : m.Extra is 3 ? 0 : 2 : W(m.Extra, d, 0, Getup.Extras.Length)); if (all) l.Add(new("Surprise me", "", true, () => { var r = System.Random.Shared; Sim.Look = Getup.From([r.Next(6), r.Next(11), r.Next(9), r.Next(5), r.Next(3), r.Next(3), r.Next(6), r.Next(-1, 13), r.Next(2), r.Next(-1, 13), r.Next(2), r.Next(14), r.Next(6)]); })); List!.Sub = Bill > 0 ? $"£{Bill} to pay" : ""; return l;
    }
    public override void Draw() { if (List == null) return; var p = Player; var side = M.RightOf(front); float h = Sim.Y; var e = p + front * reach; Film(new Vector3(e.X, h + 1.35f, e.Y), new Vector3(p.X, h + 1.02f, p.Y) + new Vector3(side.X, 0, side.Y) * .55f, 1.0f * 2.7f / MathF.Max(1.5f, reach) * .85f); if (!Sim.Inside) Shine(new(e.X, h + 2.2f, e.Y), new(2, 1.9f, 1.7f), 7); }
    public override void Hud(Ui ui) => DrawList(ui);
    protected override void Cleanup() { if (List != null) { Sim.Look = was; List = null; Sim.Seated = Sim.Posing = false; Sim.Doing = null; } base.Cleanup(); }
    public override void Demo(string how) { if (how == "barber") Sim.Look = Getup.From([3, 7, 6, 2, 1, 1, 4, 10, 1, 5, 0, 5, 1]); Mirror(how == "clothes" ? Kind.Clothes : Kind.All); }
    public override IEnumerable<(Vector2, int, string)> Marks { get { foreach (var n in Clothes) if (Sim.Map.FindSign(n) is { } s) yield return (s.at, 0xf06aa8, "Clothes"); } }
}
public sealed partial class Sim
{
    public Getup Look = new(); /// Stood in front of a mirror or a camera, so drawn even in first person.
    public bool Posing; public bool AtDoor => DoorAt() != null;
    public Vector3 TopNow => Look.TopCol < 0 ? Outfit.top : Getup.Cloth[Look.TopCol]; public Vector3 LegsNow => Look.LegCol < 0 ? Outfit.legs : Getup.Cloth[Look.LegCol];
}

/// Pays for getting a car off the ground. The longer the jump, the better the money.
public class StuntJumps : Script
{
    public override string Name => "Stunt jumps";

    float air, best, showing;
    Vector2 from;
    string line = "";

    public override void Start() => best = Load("best");

    public override void Update(float dt)
    {
        showing -= dt;
        if (Car is not { Wreck: false } car) { air = 0; return; }

        if (car.Air)
        {
            if (air == 0) from = car.Pos;
            air += dt;
            return;
        }
        if (air > .6f)
        {
            float far = Vector2.Distance(from, car.Pos);
            Pay((int)(air * 20 + far), car.Pos);
            Pop(air > 1.5f ? "BOSTIN' JUMP!" : "NICE AIR!", car.Pos, 3);
            line = $"{far:0} m jump";
            if (far > best) { best = far; Save("best", best); line += ", your best yet"; }
            showing = 3;
        }
        air = 0;
    }

    public override void Hud(Ui ui)
    {
        if (showing > 0) Text(line, ScreenWidth / 2, 210, 40);
    }
}

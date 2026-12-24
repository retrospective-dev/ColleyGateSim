// A giant football to boot about with a car. Drop the underscore from the file name to switch it on.
public class BigBall : Script
{
    public override string Name => "Big ball";

    const float R = 1.6f;
    Vector2 at, speed;
    Quaternion turn = Quaternion.Identity;

    public override void Start() => at = Unstick(Player + new Vector2(0, 8), R);

    public override void Update(float dt)
    {
        if (Pressed("B")) { at = Unstick(Player + new Vector2(0, 8), R); speed = default; }

        // anything that touches it knocks it on
        var hitter = Car?.Pos ?? Player;
        float reach = R + (Car?.S.Wid ?? .7f) * .8f;
        var away = at - hitter;
        if (away.Length() < reach && away.Length() > .01f)
        {
            var n = Vector2.Normalize(away);
            speed += n * MathF.Max(0, Vector2.Dot((Car?.Vel ?? Sim.Vel) * 1.3f - speed, n) + 1);
            at = hitter + n * reach;
        }

        // roll downhill, slow down, bounce off walls
        speed -= Sim.Map.Gradient(at) * 9.8f * .7f * dt;
        speed *= MathF.Exp(-.25f * dt);
        if (speed.Length() > 40) speed = Vector2.Normalize(speed) * 40;
        var to = at + speed * dt;
        var push = Unstick(to, R) - to;
        if (push.Length() > .001f)
        {
            var n = Vector2.Normalize(push);
            float into = Vector2.Dot(speed, n);
            if (into < 0) speed -= n * into * 1.7f;
        }
        at = to + push;
        if (speed.Length() > .01f)
        {
            var axis = Vector3.Normalize(new Vector3(speed.Y, 0, -speed.X));
            turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, speed.Length() * dt / R) * turn);
        }
    }

    public override void Draw() => Ball(On(at, R), R, new(.95f, .93f, .88f), turn);
}

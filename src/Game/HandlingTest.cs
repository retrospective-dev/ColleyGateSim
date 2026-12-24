using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

public static partial class SelfTest
{
    /// How sharply the hatchback answers a key press at a steady speed.
    static float Handling(Map map, Vector2 at, int mph, float speed, CarKind kind = CarKind.Hatch)
    {
        const float h = 1 / 120f; var v = new Vehicle(Models.Spec(kind), at, 0, default) { Vel = new(0, -speed) }; float turned = 0, bite = -1, t90 = -1, last = 0, lat = 0; int i = 0;
        for (; i < 120 * 12 && t90 < 0; i++) { v.Pos = at; v.Drive(map, h, v.Forward < speed ? 1 : 0, 1, false, 0); turned += M.Wrap(v.Yaw - last); last = v.Yaw; lat = MathF.Max(lat, MathF.Abs(v.W) * v.Speed / 9.81f); if (bite < 0 && turned > .0873f) bite = i * h; if (turned > M.Pi / 2) t90 = i * h; }
        float end = v.Speed, settle = -1; for (i = 0; i < 360 && settle < 0; i++) { v.Pos = at; v.Drive(map, h, .4f, 0, false, 0); if (MathF.Abs(v.W) < .06f && MathF.Abs(Vector2.Dot(v.Vel, v.R)) < .35f) settle = i * h; }
        Check($"{kind} handling at {mph} mph", HandlingOk(mph, bite, t90, settle), $"first 5 deg in {bite:0.00} s, 90 deg in {t90:0.00} s at up to {lat:0.0} g, straight {settle:0.00} s after letting go, left with {end * 2.237f:0} mph"); return t90;
    }
    static bool HandlingOk(int mph, float bite, float t90, float settle) => bite is > 0 and < .32f && t90 > 0 && t90 < (mph < 40 ? 1.6f : 2.6f) && settle is >= 0 and < .45f;
}

using System.Numerics;
using Phyrexian;
namespace ColleyGate.Game;

/// Golden gnomes tucked away round town, in the same places every time so that the ones already found can be remembered.
public sealed partial class Sim
{
    public const int GnomeCount = 30, GnomeCash = 25, GnomePrize = 1000; public readonly List<Vector2> Gnomes = new(); public readonly HashSet<int> Found = new();
    void PlaceGnomes()
    {
        var r = new Random(1909); for (float gap = 190; gap > 60 && Gnomes.Count < GnomeCount; gap -= 30) for (int t = 0; t < 6000 && Gnomes.Count < GnomeCount; t++)
            { // off the beaten track, but always with a clear way in from a road
                var e = Map.Edges[r.Next(Map.Edges.Length)]; if (e.Len < 12) continue; var from = new Path(e.Pts).Pos((float)r.NextDouble() * e.Len, out var d); var p = from + M.RightOf(d) * (r.Next(2) * 2 - 1) * (e.w / 2 + 9 + (float)r.NextDouble() * 34); if (MathF.Abs(p.X) > Map.HX - 60 || MathF.Abs(p.Y) > Map.HZ - 60 || Map.SurfaceAt(p) is Surf.Road or Surf.Water or Surf.Pave || Map.Push(p, .6f) != Vector2.Zero || Map.Blocked(from, p) || NearSchool(p, 110) || Vector2.Distance(p, Start) < 60 || World.NearDoor(p, Map.Ground(p), 4) != null || Gnomes.Any(g => Vector2.Distance(g, p) < gap)) continue; Gnomes.Add(p);
            }
    }
    void SeekGnomes()
    {
        if (!Playing || Inside || Frozen) return; for (int i = 0; i < Gnomes.Count; i++)
        {
            if (Found.Contains(i) || Vector2.DistanceSquared(Gnomes[i], Focus) > (Car != null ? 6.5f : 1.8f)) continue; Found.Add(i); Coins(Gnomes[i], GnomeCash); Modules.Raise(new GnomeFound(Found.Count)); Say($"Golden gnome {Found.Count} of {GnomeCount}"); if (Found.Count == GnomeCount) { Cash += GnomePrize; Say($"Every golden gnome found! £{GnomePrize}"); } return;
        }
    }
}

using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>What a square of an asteroid base without anything built on it is like.</summary>
public enum GroundKind { Open, Rock, BasicOre, ExoticOre, Energium, Hyperium, Salvage, Unclaimed, Blocked }

/// <param name="Name">What it is called, such as the mineral that lies there.</param>
/// <param name="IsClaimed">False when a stake has to be claimed before anything can be built, mined or salvaged here.</param>
public sealed record Ground(GroundKind Kind, string Name, bool IsClaimed);

internal static class GroundReader
{
    /// <summary>Bits of "sh", the game's own map of where hull can go.</summary>
    private const int Unclaimed = 0x100, Restricted = 0x40;

    /// <summary>Reads the squares of the asteroid. Empty for ships and for stations that float in space.</summary>
    public static IReadOnlyDictionary<Tile, Ground> Read(XElement ship, GameLibrary library)
    {
        var squares = ship.Elements("e")
            .SelectMany(e => e.Elements("l").Append(e).Select(part => (Position: ShipReader.Position(part), Type: e.Int("m"), Flags: part.Int("sh"))))
            .ToLookup(s => s.Position);
        if (!squares.Any(s => s.Any(p => library.IsGround(p.Type)))) return new Dictionary<Tile, Ground>();

        var ground = new Dictionary<Tile, Ground>();
        foreach (var square in squares)
        {
            var flags = square.Aggregate(0, (all, part) => all | part.Flags);
            var isClaimed = (flags & Unclaimed) == 0;
            var deposit = square.Select(p => library.Deposit(p.Type)).FirstOrDefault(d => d is not null);

            if (deposit is not null) ground[square.Key] = deposit with { IsClaimed = isClaimed };
            else if (square.Any(p => p.Type != ShipReader.BoundaryType && !library.IsGround(p.Type))) continue; // Something is built here.
            else if (square.Any(p => library.IsRock(p.Type))) ground[square.Key] = new Ground(GroundKind.Rock, "Rock", isClaimed);
            else if (!isClaimed) ground[square.Key] = new Ground(GroundKind.Unclaimed, "Unclaimed area", false);
            else if (square.All(p => p.Type == ShipReader.BoundaryType)) continue; // The rim of the area, out in space.
            else if ((flags & Restricted) != 0) ground[square.Key] = new Ground(GroundKind.Blocked, "Blocked", true);
            else ground[square.Key] = new Ground(GroundKind.Open, "Open ground", true);
        }
        return ground;
    }
}

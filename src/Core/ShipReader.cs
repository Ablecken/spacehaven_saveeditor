using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

internal static class ShipReader
{
    /// <summary>Marks the edge of the buildable area, not a part of the ship.</summary>
    internal const int BoundaryType = -2;

    private sealed record Found(string Name, Tile Position, List<Tile> Footprint, List<Container> Containers);

    public static Ship Read(XElement ship, GameLibrary library, BuildArea? area)
    {
        var tiles = new Dictionary<Tile, TileKind>();
        var found = new List<Found>();

        foreach (var element in ship.Elements("e"))
        {
            var type = element.Int("m");
            if (type == BoundaryType) continue;

            var footprint = element.Elements("l").Select(Position).Append(Position(element)).Distinct().ToList();
            var kind = Classify(library.PartType(type), library.DeviceName(type));
            foreach (var tile in footprint)
                tiles[tile] = (TileKind)Math.Max((int)kind, (int)tiles.GetValueOrDefault(tile));

            foreach (var host in element.DescendantsAndSelf().Where(IsHost))
            {
                var containers = ReadContainers(host, library).Where(c => c.Stocks.Count > 0 || c.CanAddItems).ToList();
                if (containers.Count == 0) continue;
                var isMounted = host != element;
                found.Add(new Found(
                    library.DeviceName(host.Int("m")) ?? "Unnamed device",
                    Position(host),
                    isMounted ? [Position(host)] : footprint,
                    containers));
            }
        }

        var devices = found.GroupBy(f => f.Name).SelectMany(group => group
            .OrderBy(f => f.Position.X).ThenBy(f => f.Position.Y)
            .Select((f, i) => new Device
            {
                Name = f.Name,
                Position = f.Position,
                Footprint = f.Footprint,
                Containers = f.Containers,
                Number = group.Count() > 1 ? i + 1 : null,
            }));

        return new Ship
        {
            Id = ship.Int("sid"),
            Name = (string?)ship.Attribute("sname") ?? "Unnamed ship",
            Owner = (string?)ship.Element("settings")?.Attribute("owner") ?? "Unknown",
            Tiles = tiles,
            Ground = GroundReader.Read(ship, library),
            Area = area,
            Devices = devices.OrderByDescending(d => d.IsStorage).ThenBy(d => d.Name).ThenBy(d => d.Number).ToList(),
        };
    }

    /// <summary>A device is an "e", or an upgrade mounted on a wall "e" that carries its own type.</summary>
    private static bool IsHost(XElement element) =>
        element.Name == "e" || (element.Attribute("m") is not null && element.Parent?.Name == "wm");

    private static IEnumerable<Container> ReadContainers(XElement host, GameLibrary library)
    {
        foreach (var inventory in host.Descendants("inv"))
        {
            if (inventory.Ancestors().First(IsHost) != host) continue;

            // Turrets wrap their list in a second "inv"; the outer one is the holder, not a list.
            if (inventory.Element("inv") is not null) continue;

            var holder = inventory.Parent!;
            var isStorage = holder.Attribute("eatAllowed") is not null;
            yield return new Container(holder, inventory, isStorage ? ContainerKind.Storage : ContainerKind.InUse,
                isStorage ? library.Capacity(host.Int("m")) : null, library);
        }
    }

    internal static Tile Position(XElement element) => new(element.Int("x"), element.Int("y"));

    private static TileKind Classify(string? partType, string? name) => (partType, name) switch
    {
        (_, not null) when name.Contains("Door") || name.Contains("Airlock") => TileKind.Door,
        ("Hull" or "Wall", _) => TileKind.Wall,
        (_, null) => TileKind.Floor,
        _ when name.Contains("Wall") || name.Contains("Hull Window") => TileKind.Wall,
        _ when name.Contains("In-floor") => TileKind.Floor,
        _ => TileKind.Device,
    };
}

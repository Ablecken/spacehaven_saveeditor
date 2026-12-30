using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>The size in tiles of the area a ship can be built in. The game sells it in squares of 28 by 28.</summary>
public readonly record struct AreaSize(int X, int Y)
{
    public const int Square = 28;

    public int SquaresX => (X + Square - 1) / Square;
    public int SquaresY => (Y + Square - 1) / Square;
    public int Squares => SquaresX * SquaresY;

    public override string ToString() => $"{SquaresX} x {SquaresY}";
}

/// <param name="Problem">Why this size can't be picked, or null when it can.</param>
public sealed record AreaOption(AreaSize Size, string? Problem);

/// <summary>The buildable area of one of the player's ships. It only grows, so nothing already built can fall outside.</summary>
public sealed class BuildArea
{
    private readonly XElement _ship;
    private readonly Sector _sector;

    internal BuildArea(XElement ship, Sector sector)
    {
        _ship = ship;
        _sector = sector;
        SavedSize = Size = new AreaSize(ship.Int("sx"), ship.Int("sy"));
        // The save has the corner as a point on screen, where a tile is 64 wide and 32 high.
        double across = ship.Int("ox") / 64.0, up = ship.Int("oy") / 32.0;
        Corner = new Tile((int)Math.Floor(up + across), (int)Math.Floor(up - across));
    }

    /// <summary>Where the ship's tile 0, 0 is in the sector. The area grows away from it.</summary>
    internal Tile Corner { get; }

    public AreaSize SavedSize { get; }
    public AreaSize Size { get; private set; }
    public bool IsChanged => Size != SavedSize;

    /// <summary>The current size and every bigger one the game has, including those there is no room for.</summary>
    public IReadOnlyList<AreaOption> Options() =>
        (from y in Enumerable.Range(1, Sector.LongestSide)
         from x in Enumerable.Range(1, Sector.LongestSide)
         let size = new AreaSize(x * AreaSize.Square, y * AreaSize.Square)
         where size.X >= SavedSize.X && size.Y >= SavedSize.Y
         select size)
        .Prepend(SavedSize).Distinct().OrderBy(s => s.Squares).ThenBy(s => s.X)
        .Select(s => new AreaOption(s, s == SavedSize ? null : _sector.FindProblem(this, s))).ToList();

    public void Resize(AreaSize size)
    {
        var option = Options().FirstOrDefault(o => o.Size == size)
            ?? throw new ArgumentOutOfRangeException(nameof(size), $"{size} isn't a size this ship can have.");
        if (option.Problem is { } problem) throw new InvalidOperationException(problem);
        Size = size;
    }

    /// <summary>The game fits the roof and the edge of the area to the new size when it loads the save.</summary>
    internal void Apply()
    {
        _ship.SetAttributeValue("sx", Size.X);
        _ship.SetAttributeValue("sy", Size.Y);
    }
}

/// <summary>Everything that limits how far a ship's buildable area can grow.</summary>
internal sealed class Sector
{
    /// <summary>The jump screen has no room for a longer ship, and the game gives all of the player's ships this many squares together.</summary>
    public const int LongestSide = 3, SharedSquares = 9;

    private readonly Dictionary<XElement, BuildArea> _areas = [];
    private readonly List<(string Name, BuildArea Area)> _everything = [];
    private readonly List<Tile> _asteroids;
    private readonly AreaSize _size;

    public Sector(XElement game)
    {
        var space = game.Element("space");
        _size = space is null ? default : new AreaSize(space.Int("sx"), space.Int("sy"));
        _asteroids = (space?.Elements("e") ?? []).Where(e => e.Int("m") > 0).Select(e => new Tile(e.Int("x"), e.Int("y"))).ToList();
        foreach (var ship in game.Element("ships")!.Elements("ship"))
        {
            var area = new BuildArea(ship, this);
            _everything.Add(((string?)ship.Attribute("sname") ?? "another ship", area));
            // Stations have their own rules for size.
            if ((string?)ship.Element("settings")?.Attribute("owner") == "Player" && ship.Int("sta") != 1) _areas[ship] = area;
        }
    }

    public BuildArea? AreaOf(XElement ship) => _areas.GetValueOrDefault(ship);

    public string? FindProblem(BuildArea area, AreaSize size)
    {
        var squares = size.Squares + _areas.Values.Where(a => a != area).Sum(a => a.Size.Squares);
        if (squares > SharedSquares) return $"Your ships can only have {SharedSquares} squares together";

        var (left, bottom) = area.Corner;
        if (_size != default && (left + size.X > _size.X || bottom + size.Y > _size.Y)) return "Too close to the edge of the sector";
        if (_asteroids.Any(t => t.X >= left && t.X < left + size.X && t.Y >= bottom && t.Y < bottom + size.Y)) return "Asteroids are in the way";

        foreach (var (name, other) in _everything.Where(o => o.Area != area))
            if (left < other.Corner.X + other.Size.X && other.Corner.X < left + size.X
                && bottom < other.Corner.Y + other.Size.Y && other.Corner.Y < bottom + size.Y)
                return $"{name} is in the way";
        return null;
    }
}

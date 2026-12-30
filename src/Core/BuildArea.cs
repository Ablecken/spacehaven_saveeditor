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

/// <summary>The buildable area of one of the player's ships or bases. It only grows, so nothing already built can fall outside.</summary>
public sealed class BuildArea
{
    private readonly XElement _ship;
    private readonly Sector _sector;

    internal BuildArea(XElement ship, Sector sector, int longestSide)
    {
        LongestSide = longestSide;
        IsBase = ship.Int("sta") == 1;
        _ship = ship;
        _sector = sector;
        SavedSize = Size = new AreaSize(ship.Int("sx"), ship.Int("sy"));
        // The save has the corner as a point on screen, where a tile is 64 wide and 32 high.
        double across = ship.Int("ox") / 64.0, up = ship.Int("oy") / 32.0;
        Corner = new Tile((int)Math.Floor(up + across), (int)Math.Floor(up - across));
    }

    /// <summary>Where the ship's tile 0, 0 is in the sector. The area grows away from it.</summary>
    internal Tile Corner { get; }

    /// <summary>A station or asteroid base, which never flies anywhere.</summary>
    public bool IsBase { get; }

    /// <summary>The most squares it can have in either direction.</summary>
    public int LongestSide { get; }

    public AreaSize SavedSize { get; }
    public AreaSize Size { get; private set; }
    public bool IsChanged => Size != SavedSize;

    /// <summary>The current size and every bigger one the game has, including those there is no room for.</summary>
    public IReadOnlyList<AreaOption> Options() =>
        (from y in Enumerable.Range(1, LongestSide)
         from x in Enumerable.Range(1, LongestSide)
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

        // An asteroid base keeps a map of its rock, which has to be as big as the base. The new part has no rock.
        if (_ship.Element("station") is not { } station || station.Attribute("sx") is null) return;
        station.SetAttributeValue("sx", Size.X);
        station.SetAttributeValue("sy", Size.Y);
    }
}

/// <summary>Everything that limits how far a ship's buildable area can grow.</summary>
internal sealed class Sector
{
    /// <summary>The jump screen has no room for a longer ship, and the game gives all of the player's ships this many squares together.</summary>
    private const int LongestShip = 3, SharedSquares = 9;

    /// <summary>A base in a station game stays where it is, so the jump screen doesn't limit it. This is the biggest that was tried in the game.</summary>
    private const int LongestHomeBase = 4;

    /// <summary>The save's number for a game that is played from a base.</summary>
    private const int StationGame = 2;

    private readonly Dictionary<XElement, BuildArea> _areas = [];
    private readonly List<(string Name, BuildArea Area)> _everything = [];
    private readonly List<Tile> _asteroids;
    private readonly AreaSize _size;

    public Sector(XElement game)
    {
        var space = game.Element("space");
        _size = space is null ? default : new AreaSize(space.Int("sx"), space.Int("sy"));
        _asteroids = (space?.Elements("e") ?? []).Where(e => e.Int("m") > 0).Select(e => new Tile(e.Int("x"), e.Int("y"))).ToList();
        var longestBase = game.Element("settings")?.Int("gm") == StationGame ? LongestHomeBase : LongestShip;
        foreach (var ship in game.Element("ships")!.Elements("ship"))
        {
            var area = new BuildArea(ship, this, ship.Int("sta") == 1 ? longestBase : LongestShip);
            _everything.Add(((string?)ship.Attribute("sname") ?? "another ship", area));
            if ((string?)ship.Element("settings")?.Attribute("owner") == "Player") _areas[ship] = area;
        }
    }

    public BuildArea? AreaOf(XElement ship) => _areas.GetValueOrDefault(ship);

    public string? FindProblem(BuildArea area, AreaSize size)
    {
        // Like the game, this leaves bases out of the count.
        var squares = size.Squares + _areas.Values.Where(a => a != area && !a.IsBase).Sum(a => a.Size.Squares);
        if (!area.IsBase && squares > SharedSquares) return $"Your ships can only have {SharedSquares} squares together";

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

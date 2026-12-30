using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

public readonly record struct Tile(int X, int Y);

public enum TileKind { Floor, Wall, Door, Device }

public sealed class Ship
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string Owner { get; init; }
    public required IReadOnlyDictionary<Tile, TileKind> Tiles { get; init; }
    public required IReadOnlyList<Device> Devices { get; init; }

    /// <summary>The squares of an asteroid base with nothing built on them. Empty for anything that isn't on an asteroid.</summary>
    public required IReadOnlyDictionary<Tile, Ground> Ground { get; init; }

    /// <summary>Null for ships that aren't the player's.</summary>
    public BuildArea? Area { get; init; }

    public bool IsPlayers => Owner == "Player";

    /// <summary>Storages that take any item, without cabinets, turrets and such.</summary>
    public IEnumerable<Container> GeneralStorages => Devices.SelectMany(d => d.Containers).Where(c => c.CanAddItems);

    public int CountInStorages(int itemId) => GeneralStorages.SelectMany(c => c.Stocks).Where(s => s.ItemId == itemId).Sum(s => s.Count);

    /// <summary>Adds what is missing to have this many in the general storages, first where most of it already is. Never overfills one.</summary>
    /// <returns>How many were added, and how many didn't fit.</returns>
    public (int Added, int NoRoom) TopUp(ItemInfo item, int amount)
    {
        var missing = Math.Max(0, amount - CountInStorages(item.Id));
        var added = 0;
        foreach (var storage in GeneralStorages.OrderByDescending(c => c.Stocks.Where(s => s.ItemId == item.Id).Sum(s => s.Count)).ThenByDescending(c => c.Room).ToList())
        {
            var fits = Math.Min(missing - added, storage.Room);
            if (fits <= 0) continue;
            storage.Add(item, fits);
            added += fits;
        }
        return (added, missing - added);
    }
}

/// <summary>Something on a ship that can hold items.</summary>
public sealed class Device
{
    public required string Name { get; init; }
    public required Tile Position { get; init; }
    public required IReadOnlyList<Tile> Footprint { get; init; }
    public required IReadOnlyList<Container> Containers { get; init; }

    /// <summary>1, 2, 3... when the ship has several devices with this name, otherwise null.</summary>
    public int? Number { get; init; }

    public string Label => Number is { } n ? $"{Name} #{n}" : Name;
    public bool IsStorage => Containers.Any(c => c.CanAddItems);
    public int ItemCount => Containers.Sum(c => c.Total);
}

public enum ContainerKind { Storage, InUse }

/// <summary>One stock list. A device can have a real storage as well as stock its machinery is using.</summary>
public sealed class Container
{
    /// <summary>Turrets, cabinets and other special storages are smaller than this and only accept certain items.</summary>
    private const int SmallestGeneralStorage = 50;

    private readonly List<Stock> _stocks;

    internal Container(XElement holder, XElement inventory, ContainerKind kind, int? capacity, GameLibrary library)
    {
        Holder = holder;
        Inventory = inventory;
        Kind = kind;
        Capacity = capacity;
        _stocks = inventory.Elements("s").Where(s => s.Attribute("elementaryId") is not null)
            .Select(s => new Stock(s, library.ItemName(s.Int("elementaryId")), holder)).ToList();
    }

    internal XElement Holder { get; }
    internal XElement Inventory { get; }

    public ContainerKind Kind { get; }
    public int? Capacity { get; }
    public IReadOnlyList<Stock> Stocks => _stocks;
    public bool CanAddItems => Kind == ContainerKind.Storage && Capacity >= SmallestGeneralStorage;

    /// <summary>What the game compares with the capacity: stored items plus deliveries on their way.</summary>
    public int Total => _stocks.Sum(s => s.Count + s.OnTheWayIn);

    /// <summary>How many more items fit, and 0 when it is full or has no capacity of its own.</summary>
    public int Room => Math.Max(0, (Capacity ?? 0) - Total);

    /// <summary>Adds to the existing stock of an item, or starts a new one.</summary>
    public Stock Add(ItemInfo item, int count)
    {
        if (!CanAddItems) throw new InvalidOperationException("Items can only be added to a general storage.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        var stock = StockOf(item);
        stock.Count = checked(stock.Count + count);
        return stock;
    }

    /// <summary>Moves items to a general storage. Worn and part-used ones stay that way, and pristine ones go first.</summary>
    public void Move(Stock stock, int count, Container target)
    {
        if (!target.CanAddItems || target == this) throw new InvalidOperationException("Items can only be moved to another general storage.");
        if (!_stocks.Contains(stock)) throw new ArgumentException("That stock is in another container.", nameof(stock));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, stock.Movable);

        target.StockOf(new ItemInfo(stock.ItemId, stock.Name)).Receive(count, stock.Release(count));
    }

    private Stock StockOf(ItemInfo item)
    {
        var stock = _stocks.FirstOrDefault(s => s.ItemId == item.Id);
        if (stock is null) _stocks.Add(stock = new Stock(item));
        return stock;
    }
}

public sealed class Stock
{
    /// <summary>
    /// Lists beside the inventory where worn and part-used items also have a record each. Records are optional: an item
    /// without one is as good as new.
    /// </summary>
    internal static readonly string[] RecordLists = ["storedItemWears", "storedItemTypes"];

    private readonly XElement[][] _savedRecords = [[], []];
    private XElement[][] _records;
    private int _count;

    internal Stock(XElement element, string name, XElement holder)
    {
        Element = element;
        ItemId = element.Int("elementaryId");
        Name = name;
        SavedCount = _count = element.Int("inStorage");
        OnTheWayIn = element.Int("onTheWayIn");
        Reserved = element.Int("onTheWayOut");
        _savedRecords = RecordLists.Select(list => FindRecords(holder, list, ItemId)?.Elements("i").ToArray() ?? []).ToArray();
        _records = _savedRecords;
    }

    internal Stock(ItemInfo item)
    {
        (ItemId, Name) = (item.Id, item.Name);
        _records = _savedRecords;
    }

    /// <summary>Null while the save has no entry for this item.</summary>
    internal XElement? Element { get; set; }

    public int ItemId { get; }
    public string Name { get; }
    public int SavedCount { get; }
    public int OnTheWayIn { get; }

    /// <summary>Items a crew member is already coming to collect. The count can't go below this.</summary>
    public int Reserved { get; }

    /// <summary>How many can be moved away without taking what the crew is coming for.</summary>
    public int Movable => Math.Max(0, Count - Math.Max(0, Reserved));

    public bool IsChanged => Count != SavedCount || _records.Zip(_savedRecords).Any(r => !r.First.SequenceEqual(r.Second));

    public int Count
    {
        get => _count;
        set => _count = value >= Math.Max(0, Reserved)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), $"{Name} can't go below {Math.Max(0, Reserved)}.");
    }

    /// <summary>The records this stock should have in one of <see cref="RecordLists"/>, never more than there are items.</summary>
    internal IReadOnlyList<XElement> RecordsIn(int list) => _records[list].Take(Count).ToList();

    /// <summary>Takes items out, along with the records that no longer fit what is left.</summary>
    internal XElement[][] Release(int count)
    {
        var left = Count - count;
        var released = _records.Select(r => r.Take(Count).Skip(left).ToArray()).ToArray();
        Count = left;
        _records = _records.Select(r => r.Take(left).ToArray()).ToArray();
        return released;
    }

    internal void Receive(int count, XElement[][] records)
    {
        _records = _records.Zip(records, (own, arriving) => own.Take(Count).Concat(arriving).ToArray()).ToArray();
        Count = checked(Count + count);
    }

    internal static XElement? FindRecords(XElement holder, string list, int itemId) =>
        holder.Element(list)?.Elements("arr").FirstOrDefault(a => a.Int("key") == itemId);
}

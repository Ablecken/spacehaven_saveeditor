using System.Text;
using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>A save's "game" file, and the file with the crew on an away mission when there is one.</summary>
public sealed class SaveFile
{
    /// <summary>The game counts credits in 32 bits. This leaves it plenty of room to add more.</summary>
    private const int MostCredits = 999_999_999;

    private readonly GameDocument _main;
    private readonly GameDocument? _away;
    private readonly GameLibrary _library;
    private readonly List<CrewMember> _crew;
    private readonly XElement? _masterData;

    private SaveFile(GameDocument main, GameDocument? away, GameLibrary library, IReadOnlyList<Ship> ships, List<CrewMember> crew, IReadOnlyList<AlienReport> aliens, ParasiteRemoval parasites, SandboxSwitch? sandbox, Rating? credits)
    {
        _main = main;
        _away = away;
        _library = library;
        _masterData = main.Root.Element("masterData");
        Ships = ships;
        _crew = crew;
        Aliens = aliens;
        Parasites = parasites;
        Sandbox = sandbox;
        Credits = credits;
    }

    public string Path => _main.Path;

    private IEnumerable<GameDocument> Files => _away is null ? [_main] : [_main, _away];
    public IReadOnlyList<Ship> Ships { get; }

    /// <summary>The player's own crew, on whichever ship or shuttle they are, or on an away mission.</summary>
    public IReadOnlyList<CrewMember> Crew => _crew;

    /// <summary>The player's own ships and bases that have aliens on them.</summary>
    public IReadOnlyList<AlienReport> Aliens { get; }

    public ParasiteRemoval Parasites { get; }

    /// <summary>Null when the save has no setting for it.</summary>
    public SandboxSwitch? Sandbox { get; }

    /// <summary>The player's money. Null when the save has no bank for it.</summary>
    public Rating? Credits { get; }

    private IEnumerable<BuildArea> ChangedAreas => Ships.Select(s => s.Area).OfType<BuildArea>().Where(a => a.IsChanged);

    private IEnumerable<Container> Containers => Ships.SelectMany(s => s.Devices).SelectMany(d => d.Containers);

    public bool HasChanges => Containers.Any(c => c.Stocks.Any(s => s.IsChanged)) || Crew.Any(c => c.IsChanged)
        || Sandbox is { IsChanged: true } || Credits is { IsChanged: true } || ChangedAreas.Any() || Parasites.IsChanged;

    public static SaveFile Load(string path, GameLibrary library)
    {
        var main = GameDocument.Load(path);
        var game = main.Root;
        if (game.Element("ships") is not { } shipList)
            throw new InvalidDataException("This doesn't look like a Space Haven save: it has no ships.");
        var away = GameDocument.LoadAwayMission(path);
        var sector = new Sector(game);
        var ships = shipList.Elements("ship").Select(s => ShipReader.Read(s, library, sector.AreaOf(s))).ToList();
        var places = CrewReader.Places(game).Concat(CrewReader.Places(away?.Root)).Select(p => new ParasiteFinder(p)).ToList();
        var aliens = places.Where(p => p.IsPlayers).Select(p => AlienReader.Read(p, library)).OfType<AlienReport>().ToList();
        var credits = game.Element("playerBank") is { } bank ? new Rating("Credits", bank, "ca", 0, MostCredits) : null;
        var crew = CrewReader.Read(game, library, isAway: false).Concat(CrewReader.Read(away?.Root, library, isAway: true)).ToList();
        return new SaveFile(main, away, library, ships, crew, aliens, new ParasiteRemoval(places), SandboxSwitch.Find(game), credits);
    }

    /// <summary>
    /// Adds someone with the traits, attributes, skills, augmentations and gear of someone else. They get a name of their own,
    /// and stand next to that person or, when that person isn't on board a ship, next to someone who is.
    /// </summary>
    /// <returns>Null when nobody is on board one of the player's ships, or when this person can't be copied.</returns>
    public CrewMember? AddCrew(CrewMember basedOn)
    {
        if (!basedOn.CanBeCopied || _masterData is null) return null;
        var host = _crew.Where(c => c.Spot is not null)
            .OrderByDescending(c => c == basedOn).ThenByDescending(c => c.Place.Int("sid") == basedOn.HomeShipId).FirstOrDefault();
        if (host?.Spot is not { } spot) return null;

        // The game hands out ids by counting up, for people and items alike.
        var id = Math.Max(_masterData.Int("idCounter"), _crew.Max(c => c.EntityId)) + 1;
        var added = new CrewMember(basedOn.CopyFor(id, host.Place, spot), host.Place, _library, basedOn);
        (added.FirstName, added.LastName) = NewCrew.PickName(_crew.Select(c => c.FirstName));
        _crew.Add(added);
        return added;
    }

    /// <summary>Takes back someone who hasn't been saved yet.</summary>
    public void RemoveNewCrew(CrewMember member)
    {
        if (!member.IsNew) throw new ArgumentException("Only someone new can be removed.", nameof(member));
        _crew.Remove(member);
    }

    /// <summary>Backs up the save folder, then replaces it. Load the file again afterwards to keep editing.</summary>
    /// <returns>The backup.</returns>
    public Backup Save(BackupStore backups)
    {
        if (Files.Any(f => f.ChangedOnDisk))
            throw new IOException("The save changed on disk after it was opened, so nothing was written. Reload it and redo the edit.");

        var backup = backups.Create(BackupReason.Edit);

        foreach (var container in Containers)
            foreach (var stock in container.Stocks.Where(s => s.IsChanged))
                StockWriter.Apply(container, stock);
        foreach (var member in Crew.Where(c => c.IsChanged)) member.Apply();
        if (Crew.Where(c => c.IsNew).Select(c => c.EntityId).DefaultIfEmpty().Max() is > 0 and var newest) _masterData!.SetAttributeValue("idCounter", newest);
        if (Parasites.IsChanged) Parasites.Apply();
        if (Sandbox is { IsChanged: true }) Sandbox.Apply();
        foreach (var area in ChangedAreas) area.Apply();
        Credits?.Apply();

        // Write and check every file first, so that a problem with one leaves them all as they were.
        var written = Files.Select(f => (File: f, Temporary: f.Path + ".editing")).ToList();
        try
        {
            foreach (var (file, temporary) in written)
            {
                File.WriteAllText(temporary, file.ToText(), new UTF8Encoding(false));
                GameXml.Check(temporary);
            }
            foreach (var (file, temporary) in written) File.Move(temporary, file.Path, overwrite: true);
        }
        finally
        {
            foreach (var (_, temporary) in written) File.Delete(temporary);
        }
        return backup;
    }

    public string ToText() => _main.ToText();

    /// <summary>Null when nobody is on an away mission.</summary>
    public string? AwayMissionToText() => _away?.ToText();
}

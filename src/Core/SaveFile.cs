using System.Text;
using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>A save's "game" file. Only what was edited is changed; the rest is written back as it was.</summary>
public sealed class SaveFile
{
    /// <summary>The game counts credits in 32 bits. This leaves it plenty of room to add more.</summary>
    private const int MostCredits = 999_999_999;

    private readonly XDocument _document;
    private readonly string _newLine;
    private readonly bool _spacedTags;
    private readonly (DateTime Modified, long Length) _stamp;

    private SaveFile(string path, XDocument document, string originalText, (DateTime, long) stamp, IReadOnlyList<Ship> ships, IReadOnlyList<CrewMember> crew, IReadOnlyList<AlienReport> aliens, ParasiteRemoval parasites, SandboxSwitch? sandbox, Rating? credits)
    {
        Path = path;
        _document = document;
        _newLine = originalText.Contains("\r\n") ? "\r\n" : "\n";
        _spacedTags = originalText.Contains(" />");
        _stamp = stamp;
        Ships = ships;
        Crew = crew;
        Aliens = aliens;
        Parasites = parasites;
        Sandbox = sandbox;
        Credits = credits;
    }

    public string Path { get; }
    public IReadOnlyList<Ship> Ships { get; }

    /// <summary>The player's own crew, on whichever ship or shuttle they are.</summary>
    public IReadOnlyList<CrewMember> Crew { get; }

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
        var stamp = Stamp(path);
        var text = File.ReadAllText(path);
        var document = GameXml.Parse(text);
        if (document.Root is not { } game || game.Element("ships") is not { } shipList)
            throw new InvalidDataException("This doesn't look like a Space Haven save: it has no ships.");
        var sector = new Sector(game);
        var ships = shipList.Elements("ship").Select(s => ShipReader.Read(s, library, sector.AreaOf(s))).ToList();
        var places = shipList.Elements("ship").Concat(game.Element("crafts")?.Elements("c") ?? []).Select(ParasiteFinder.Find).OfType<ParasiteFinder>().ToList();
        var aliens = places.Select(p => AlienReader.Read(p, library)).OfType<AlienReport>().ToList();
        var credits = game.Element("playerBank") is { } bank ? new Rating("Credits", bank, "ca", 0, MostCredits) : null;
        return new SaveFile(path, document, text, stamp, ships, CrewReader.Read(game, library), aliens, new ParasiteRemoval(places), SandboxSwitch.Find(game), credits);
    }

    /// <summary>Backs up the save folder, then replaces it. Load the file again afterwards to keep editing.</summary>
    /// <returns>The backup.</returns>
    public Backup Save(BackupStore backups)
    {
        if (Stamp(Path) != _stamp)
            throw new IOException("The save changed on disk after it was opened, so nothing was written. Reload it and redo the edit.");

        var backup = backups.Create(BackupReason.Edit);

        foreach (var container in Containers)
            foreach (var stock in container.Stocks.Where(s => s.IsChanged))
                StockWriter.Apply(container, stock);
        foreach (var member in Crew.Where(c => c.IsChanged)) member.Apply();
        if (Parasites.IsChanged) Parasites.Apply();
        if (Sandbox is { IsChanged: true }) Sandbox.Apply();
        foreach (var area in ChangedAreas) area.Apply();
        Credits?.Apply();

        var temporary = Path + ".editing";
        try
        {
            File.WriteAllText(temporary, ToText(), new UTF8Encoding(false));
            GameXml.Check(temporary);
            File.Move(temporary, Path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
        return backup;
    }

    public string ToText() => GameXml.ToText(_document, _newLine, _spacedTags);

    private static (DateTime, long) Stamp(string path)
    {
        var info = new FileInfo(path);
        return (info.LastWriteTimeUtc, info.Length);
    }
}

using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>One of a save's files while it is open. Only what was edited is changed; the rest is written back as it was.</summary>
internal sealed class GameDocument
{
    private readonly XDocument _document;
    private readonly string _newLine;
    private readonly bool _spacedTags;
    private readonly (DateTime Modified, long Length) _stamp;

    private GameDocument(string path, string text, (DateTime, long) stamp)
    {
        Path = path;
        _stamp = stamp;
        _document = GameXml.Parse(text);
        _newLine = text.Contains("\r\n") ? "\r\n" : "\n";
        _spacedTags = text.Contains(" />");
    }

    public string Path { get; }
    public XElement Root => _document.Root!;
    public bool ChangedOnDisk => Stamp(Path) != _stamp;

    public static GameDocument Load(string path)
    {
        var stamp = Stamp(path);
        return new GameDocument(path, File.ReadAllText(path), stamp);
    }

    /// <summary>The crew on an away mission aren't in the "game" file. The game keeps them, and the place they went to, in a file beside it.</summary>
    /// <returns>Null when nobody is away. A file can be left from an earlier mission, and the game doesn't read that either.</returns>
    public static GameDocument? LoadAwayMission(string gamePath)
    {
        var folder = System.IO.Path.GetDirectoryName(gamePath)!;
        var (info, away) = (System.IO.Path.Combine(folder, "info"), System.IO.Path.Combine(folder, "away_game"));
        return File.Exists(info) && File.Exists(away) && GameXml.Parse(File.ReadAllText(info)).Root!.Int("away") == 1 ? Load(away) : null;
    }

    public string ToText() => GameXml.ToText(_document, _newLine, _spacedTags);

    private static (DateTime, long) Stamp(string path)
    {
        var info = new FileInfo(path);
        return info.Exists ? (info.LastWriteTimeUtc, info.Length) : default;
    }
}

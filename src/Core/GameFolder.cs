using System.Text.RegularExpressions;

namespace SpaceHavenEditor.Core;

public sealed record SaveSlot(string Name, string GameFile, DateTime Modified);

public sealed partial class GameFolder(string path)
{
    private const string RelativePath = "steamapps/common/SpaceHaven";

    public string Path { get; } = path;
    public string Jar => System.IO.Path.Combine(Path, "spacehaven.jar");
    public bool IsValid => File.Exists(Jar);

    /// <summary>Every manual save and autosave, newest first.</summary>
    public IReadOnlyList<SaveSlot> FindSaves()
    {
        var root = new DirectoryInfo(System.IO.Path.Combine(Path, "savegames"));
        if (!root.Exists) return [];
        return root.EnumerateDirectories()
            .Where(game => game.Name != "_temp")
            .SelectMany(game => game.EnumerateDirectories(), (game, slot) => (game, slot, file: new FileInfo(System.IO.Path.Combine(slot.FullName, "game"))))
            .Where(s => s.file.Exists)
            .Select(s => new SaveSlot($"{s.game.Name} / {s.slot.Name}", s.file.FullName, s.file.LastWriteTime))
            .OrderByDescending(s => s.Modified)
            .ToList();
    }

    public static GameFolder? FindInstalled()
    {
        var steam = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        var libraryList = System.IO.Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        var others = File.Exists(libraryList) ? ParseLibraries(File.ReadAllText(libraryList)) : [];
        return others.Prepend(steam).Select(l => new GameFolder(System.IO.Path.GetFullPath(System.IO.Path.Combine(l, RelativePath)))).FirstOrDefault(g => g.IsValid);
    }

    public static IEnumerable<string> ParseLibraries(string vdf) =>
        LibraryPath().Matches(vdf).Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex LibraryPath();
}

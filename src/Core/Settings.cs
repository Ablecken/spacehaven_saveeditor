using System.Text.Encodings.Web;
using System.Text.Json;

namespace SpaceHavenEditor.Core;

/// <summary>An item to keep at least this many of.</summary>
public sealed record Basic(int ItemId, int Amount);

/// <summary>The editor's settings, kept in settings.json. The file always exists, so that there is something to look at and edit.</summary>
public sealed class Settings
{
    private const string FileName = "settings.json", UnreadableName = "settings.unreadable.json";

    /// <summary>One file per setting, from before there was a settings.json.</summary>
    private const string OldBasicsName = "basics.json", OldGameFolderName = "game-folder.txt";

    /// <summary>Infrablock, Hull Block, Energy block, Energium and Fertilizer.</summary>
    private static readonly Basic[] DefaultBasics = [new(162, 30), new(1759, 30), new(1919, 30), new(158, 30), new(2475, 30)];

    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _folder;

    private Settings(string folder, Content content)
    {
        _folder = folder;
        GameFolder = string.IsNullOrWhiteSpace(content.GameFolder) ? null : content.GameFolder.Trim();
        Basics = content.Basics?.Where(b => b is { Amount: > 0 }).DistinctBy(b => b.ItemId).ToList() ?? [.. DefaultBasics];
    }

    /// <summary>Null means: find the Steam install.</summary>
    public string? GameFolder { get; set; }

    /// <summary>What "Top up basics" fills up to.</summary>
    public IReadOnlyList<Basic> Basics { get; set; }

    /// <summary>Reads the settings in this folder. Whatever is missing gets its default and is written to the file.</summary>
    /// <param name="problem">What went wrong, if anything. There are always settings to work with.</param>
    public static Settings Load(string folder, out string? problem)
    {
        problem = null;
        var file = Path.Combine(folder, FileName);
        var settings = new Settings(folder, new Content(null, null));
        try
        {
            if (File.Exists(file))
            {
                try
                {
                    settings = new Settings(folder, Parse<Content>(file) ?? new Content(null, null));
                }
                catch (JsonException e)
                {
                    File.Move(file, Path.Combine(folder, UnreadableName), overwrite: true);
                    problem = $"{FileName} couldn't be read, so the defaults are back. Your version is now {UnreadableName}. {e.Message}";
                }
                settings.Save();
            }
            else
            {
                settings = LoadOldFiles(folder);
                settings.Save();
                File.Delete(Path.Combine(folder, OldBasicsName));
                File.Delete(Path.Combine(folder, OldGameFolderName));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problem = $"{FileName} couldn't be used, so changes to your settings may not be kept: {e.Message}";
        }
        return settings;
    }

    public void Save()
    {
        var text = JsonSerializer.Serialize(new Content(GameFolder, Basics), Format);
        var file = Path.Combine(_folder, FileName);
        if (File.Exists(file) && File.ReadAllText(file) == text) return;
        File.WriteAllText(file + ".tmp", text);
        File.Move(file + ".tmp", file, overwrite: true);
    }

    private static Settings LoadOldFiles(string folder)
    {
        var (basics, gameFolder) = (Path.Combine(folder, OldBasicsName), Path.Combine(folder, OldGameFolderName));
        IReadOnlyList<Basic>? list = null;
        try
        {
            if (File.Exists(basics)) list = Parse<Basic[]>(basics);
        }
        catch (JsonException)
        {
            // The version that wrote it fell back to the defaults too.
        }
        return new Settings(folder, new Content(File.Exists(gameFolder) ? File.ReadAllText(gameFolder) : null, list));
    }

    private static T? Parse<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllText(file), Format);

    private sealed record Content(string? GameFolder, IReadOnlyList<Basic>? Basics);
}

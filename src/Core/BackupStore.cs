using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace SpaceHavenEditor.Core;

public enum BackupReason { Manual, Edit, Restore }

/// <param name="Path">The zip next to the save, or null when only the safe copy is left.</param>
/// <param name="SafePath">The copy outside the save folder, or null when there is none.</param>
public sealed record Backup(string? Path, string? SafePath, DateTime Created, BackupReason Reason, long Size);

/// <summary>
/// Backups of one save, kept next to its "game" file. Each holds the whole save folder, because the game splits a save
/// over many files that belong together. They are zips because the game leaves those out of what it sends to Steam Cloud.
/// The game empties an autosave's folder when it reuses it, and replaces every save folder when Steam brings a newer copy,
/// so each backup also gets a copy in a safe folder of our own.
/// </summary>
public sealed partial class BackupStore
{
    private const string StampFormat = "yyyyMMdd-HHmmss-fff";
    private const string RestoreFolder = "restoring.tmp";

    private readonly string _folder;
    private readonly string _safeFolder;

    /// <param name="safeRoot">Holds the safe copies of every save, in a folder for each.</param>
    public BackupStore(string gameFile, string safeRoot)
    {
        _folder = Path.GetDirectoryName(Path.GetFullPath(gameFile))!;
        _safeFolder = Path.Combine(safeRoot, Path.GetFileName(Path.GetDirectoryName(_folder)) ?? "", Path.GetFileName(_folder));
    }

    public static string DefaultSafeRoot { get; } = AppFolder.File("Backups");

    /// <summary>Newest first. A backup and its safe copy count as one.</summary>
    public IReadOnlyList<Backup> List()
    {
        var safe = Zips(_safeFolder).ToDictionary(f => f.Name);
        var local = Zips(_folder).ToList();
        return local.Select(f => Parse(f, safe.GetValueOrDefault(f.Name)))
            .Concat(safe.Values.ExceptBy(local.Select(f => f.Name), f => f.Name).Select(f => Parse(null, f)))
            .OfType<Backup>().OrderByDescending(b => b.Created).ToList();
    }

    /// <summary>Makes a backup and its safe copy. When only the copy fails, the backup has no <see cref="Backup.SafePath"/>.</summary>
    public Backup Create(BackupReason reason)
    {
        var path = Path.Combine(_folder, $"backup-{DateTime.Now.ToString(StampFormat, CultureInfo.InvariantCulture)}-{reason.ToString().ToLowerInvariant()}.zip");
        var unfinished = path + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(unfinished, ZipArchiveMode.Create))
                foreach (var file in SaveFiles())
                    zip.CreateEntryFromFile(file, Path.GetRelativePath(_folder, file).Replace('\\', '/'));
            File.Move(unfinished, path);
        }
        finally
        {
            File.Delete(unfinished);
        }
        CopyToSafeFolder();
        var safe = new FileInfo(Path.Combine(_safeFolder, Path.GetFileName(path)));
        return Parse(new FileInfo(path), safe.Exists ? safe : null)!;
    }

    /// <summary>Also picks up backups that were made before there were safe copies.</summary>
    private void CopyToSafeFolder()
    {
        try
        {
            Directory.CreateDirectory(_safeFolder);
            foreach (var backup in Zips(_folder).Where(f => Parse(f, null) is not null))
            {
                var target = Path.Combine(_safeFolder, backup.Name);
                if (File.Exists(target)) continue;
                backup.CopyTo(target + ".tmp", overwrite: true);
                File.Move(target + ".tmp", target);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The backup next to the save is fine, so this shouldn't stop an edit. The caller can see that the copy is missing.
        }
    }

    /// <summary>Puts the save back to how it was, after backing up how it is now.</summary>
    /// <returns>The backup of the replaced save.</returns>
    public Backup Restore(Backup backup)
    {
        var temporary = Path.Combine(_folder, RestoreFolder);
        if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true);
        try
        {
            // Unpack and check first, so that a damaged backup changes nothing.
            ZipFile.ExtractToDirectory(backup.Path ?? backup.SafePath!, temporary);
            GameXml.Check(Path.Combine(temporary, "game"));

            var replaced = Create(BackupReason.Restore);
            foreach (var file in SaveFiles().ToList()) File.Delete(file);
            DeleteEmptyFolders(_folder);
            foreach (var file in Directory.EnumerateFiles(temporary, "*", SearchOption.AllDirectories).ToList())
            {
                var target = Path.Combine(_folder, Path.GetRelativePath(temporary, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(file, target);
            }
            return replaced;
        }
        finally
        {
            if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true);
        }
    }

    /// <summary>Deletes the backup and its safe copy.</summary>
    public void Delete(Backup backup)
    {
        if (backup.Path is not null) File.Delete(backup.Path);
        if (backup.SafePath is not null) File.Delete(backup.SafePath);
    }

    private static IEnumerable<FileInfo> Zips(string folder) =>
        Directory.Exists(folder) ? new DirectoryInfo(folder).EnumerateFiles("backup-*.zip") : [];

    /// <summary>Everything the game wrote: all files except zips and this editor's own temporary files.</summary>
    private IEnumerable<string> SaveFiles() =>
        Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Where(file =>
            Path.GetExtension(file).ToLowerInvariant() is not (".zip" or ".tmp" or ".editing")
            && !Path.GetRelativePath(_folder, file).StartsWith(RestoreFolder, StringComparison.Ordinal));

    private static void DeleteEmptyFolders(string folder)
    {
        foreach (var child in Directory.EnumerateDirectories(folder).ToList())
        {
            DeleteEmptyFolders(child);
            if (!Directory.EnumerateFileSystemEntries(child).Any()) Directory.Delete(child);
        }
    }

    private static Backup? Parse(FileInfo? local, FileInfo? safe)
    {
        var file = local ?? safe!;
        var match = FileName().Match(file.Name);
        return match.Success
            && DateTime.TryParseExact(match.Groups[1].Value, StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var created)
            && Enum.TryParse<BackupReason>(match.Groups[2].Value, ignoreCase: true, out var reason)
            ? new Backup(local?.FullName, safe?.FullName, created, reason, file.Length)
            : null;
    }

    [GeneratedRegex(@"^backup-(\d{8}-\d{6}-\d{3})-([a-z]+)\.zip$")]
    private static partial Regex FileName();
}

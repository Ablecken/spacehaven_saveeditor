namespace SpaceHavenEditor.Core;

/// <summary>Where the editor keeps its own files: next to the exe, so that the folder can be moved or copied as a whole.</summary>
public static class AppFolder
{
    public static string Path { get; } = AppContext.BaseDirectory;

    /// <summary>Where versions before this kept them.</summary>
    public static string OldPath { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceHavenEditor");

    public static string File(string name) => System.IO.Path.Combine(Path, name);

    /// <summary>
    /// Moves every file from one folder to another and removes the folders that end up empty. A file that is already there
    /// stays as it is, and so does the one that would have replaced it, unless they are the same.
    /// </summary>
    /// <returns>How many files were moved.</returns>
    public static int MoveFiles(string from, string to)
    {
        if (!Directory.Exists(from)) return 0;
        var moved = 0;
        foreach (var source in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories).ToList())
        {
            var target = System.IO.Path.Combine(to, System.IO.Path.GetRelativePath(from, source));
            if (System.IO.File.Exists(target))
            {
                if (HasSameContent(source, target)) System.IO.File.Delete(source);
                continue;
            }
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
            // The folders can be on different drives, where a move is a copy that can fail halfway.
            System.IO.File.Copy(source, target + ".tmp", overwrite: true);
            System.IO.File.Move(target + ".tmp", target);
            System.IO.File.Delete(source);
            moved++;
        }
        DeleteIfEmpty(from);
        return moved;
    }

    private static bool HasSameContent(string first, string second) =>
        new FileInfo(first).Length == new FileInfo(second).Length
        && System.IO.File.ReadAllBytes(first).AsSpan().SequenceEqual(System.IO.File.ReadAllBytes(second));

    private static void DeleteIfEmpty(string folder)
    {
        foreach (var child in Directory.EnumerateDirectories(folder).ToList()) DeleteIfEmpty(child);
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }
}

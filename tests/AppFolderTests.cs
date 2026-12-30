using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class AppFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("appfolder").FullName;
    private readonly string _old;
    private readonly string _new;

    public AppFolderTests() => (_old, _new) = (Path.Combine(_root, "old"), Path.Combine(_root, "new"));

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static void Write(string folder, string name, string text)
    {
        var path = Path.Combine(folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string Read(string folder, string name) => File.ReadAllText(Path.Combine(folder, name));

    [Fact]
    public void Moves_settings_and_backups_and_leaves_no_empty_folder()
    {
        Write(_old, "basics.json", "[]");
        Write(_old, "Backups/My game/save/backup.zip", "zip");
        Write(_new, "SpaceHavenEditor.exe", "exe");

        Assert.Equal(2, AppFolder.MoveFiles(_old, _new));

        Assert.Equal("[]", Read(_new, "basics.json"));
        Assert.Equal("zip", Read(_new, "Backups/My game/save/backup.zip"));
        Assert.Equal("exe", Read(_new, "SpaceHavenEditor.exe"));
        Assert.False(Directory.Exists(_old));
        Assert.Equal(0, AppFolder.MoveFiles(_old, _new));
    }

    [Fact]
    public void Keeps_both_files_when_they_differ()
    {
        Write(_old, "basics.json", "old");
        Write(_old, "same.txt", "same");
        Write(_new, "basics.json", "new");
        Write(_new, "same.txt", "same");

        Assert.Equal(0, AppFolder.MoveFiles(_old, _new));

        Assert.Equal("old", Read(_old, "basics.json"));
        Assert.Equal("new", Read(_new, "basics.json"));
        Assert.False(File.Exists(Path.Combine(_old, "same.txt")));
    }
}

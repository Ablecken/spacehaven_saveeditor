using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class BackupStoreTests : IDisposable
{
    private readonly Fixture _fixture = new();
    private readonly string _path;
    private readonly BackupStore _store;

    public BackupStoreTests()
    {
        _path = _fixture.Write();
        Directory.CreateDirectory(InSave("sector1"));
        File.WriteAllText(InSave("sector1/space"), "old sector");
        _store = _fixture.Backups;
    }

    public void Dispose() => _fixture.Dispose();

    private string InSave(string name) => Path.Combine(_fixture.Folder, name);

    [Fact]
    public void Sits_next_to_the_game_file_as_a_zip_and_never_contains_other_backups()
    {
        _store.Create(BackupReason.Manual);
        Thread.Sleep(5);
        var second = _store.Create(BackupReason.Edit);

        Assert.Equal(_fixture.Folder, Path.GetDirectoryName(second.Path));
        using var zip = System.IO.Compression.ZipFile.OpenRead(second.Path!);
        Assert.Equal(["game", "sector1/space"], zip.Entries.Select(e => e.FullName).Order());
        Assert.Equal([BackupReason.Edit, BackupReason.Manual], _store.List().Select(b => b.Reason));
    }

    [Fact]
    public void Restore_brings_back_the_whole_folder_and_can_itself_be_undone()
    {
        var original = File.ReadAllText(_path);
        var backup = _store.Create(BackupReason.Manual);
        File.WriteAllText(_path, "<game newer=\"1\" />");
        File.WriteAllText(InSave("sector1/space"), "new sector");
        Directory.CreateDirectory(InSave("sector2"));
        File.WriteAllText(InSave("sector2/space"), "written after the backup");

        var replaced = _store.Restore(backup);

        Assert.Equal(original, File.ReadAllText(_path));
        Assert.Equal("old sector", File.ReadAllText(InSave("sector1/space")));
        Assert.False(Directory.Exists(InSave("sector2")));
        Assert.Equal(2, _store.List().Count);

        _store.Restore(replaced);
        Assert.Equal("<game newer=\"1\" />", File.ReadAllText(_path));
        Assert.Equal("written after the backup", File.ReadAllText(InSave("sector2/space")));
        Assert.False(Directory.Exists(InSave("restoring.tmp")));
    }

    [Fact]
    public void Damaged_backup_changes_nothing()
    {
        var before = File.ReadAllText(_path);
        var backup = _store.Create(BackupReason.Manual);
        File.WriteAllText(backup.Path!, "not a zip");

        Assert.Throws<InvalidDataException>(() => _store.Restore(backup));
        Assert.Equal(before, File.ReadAllText(_path));
    }

    [Fact]
    public void Ignores_zips_it_did_not_make()
    {
        File.WriteAllText(InSave("backup-mine.zip"), "");
        Assert.Empty(_store.List());
    }

    [Fact]
    public void Safe_copy_outlives_the_save_folder_being_emptied()
    {
        var original = File.ReadAllText(_path);
        _store.Create(BackupReason.Manual);

        // What the game does before it reuses an autosave.
        Directory.Delete(_fixture.Folder, recursive: true);
        Directory.CreateDirectory(_fixture.Folder);
        File.WriteAllText(_path, "<game newer=\"1\" />");

        var backup = Assert.Single(_store.List());
        Assert.Null(backup.Path);
        _store.Restore(backup);
        Assert.Equal(original, File.ReadAllText(_path));
        Assert.Equal("old sector", File.ReadAllText(InSave("sector1/space")));
    }

    [Fact]
    public void Older_backups_get_a_safe_copy_with_the_next_one()
    {
        _store.Create(BackupReason.Manual);
        Directory.Delete(_fixture.SafeRoot, recursive: true);
        Assert.Null(_store.List().Single().SafePath);

        Thread.Sleep(5);
        _store.Create(BackupReason.Manual);
        Assert.All(_store.List(), b => Assert.True(File.Exists(b.SafePath)));
    }

    [Fact]
    public void Delete_removes_both_copies()
    {
        var backup = _store.Create(BackupReason.Manual);
        _store.Delete(backup);
        Assert.False(File.Exists(backup.Path));
        Assert.False(File.Exists(backup.SafePath));
        Assert.Empty(_store.List());
    }

    [Fact]
    public void Backup_still_works_when_the_safe_copy_cannot_be_made()
    {
        File.WriteAllText(_fixture.SafeRoot, "a file where the folder should be");
        var backup = _store.Create(BackupReason.Edit);
        Assert.True(File.Exists(backup.Path));
        Assert.Null(backup.SafePath);
    }
}

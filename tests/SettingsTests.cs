using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("settings").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string InFolder(string name) => Path.Combine(_folder, name);
    private void Write(string name, string text) => File.WriteAllText(InFolder(name), text);
    private string[] Files => Directory.EnumerateFiles(_folder).Select(f => Path.GetFileName(f)).Order().ToArray();

    private Settings Load()
    {
        var settings = Settings.Load(_folder, out var problem);
        Assert.Null(problem);
        return settings;
    }

    [Fact]
    public void Missing_file_is_written_with_the_defaults()
    {
        var settings = Load();
        Assert.Null(settings.GameFolder);
        Assert.Equal([162, 1759, 1919, 158, 2475], settings.Basics.Select(b => b.ItemId));
        Assert.All(settings.Basics, b => Assert.Equal(30, b.Amount));

        var text = File.ReadAllText(InFolder("settings.json"));
        Assert.Contains("\"GameFolder\": null", text);
        Assert.Contains("\"ItemId\": 1759", text);
        Assert.Equal(["settings.json"], Files);
    }

    [Fact]
    public void Missing_setting_is_added_and_the_others_are_kept()
    {
        Write("settings.json", """{ "GameFolder": "D:\\Games\\SpaceHaven" }""");
        Assert.Equal(@"D:\Games\SpaceHaven", Load().GameFolder);
        Assert.Contains("\"ItemId\": 1759", File.ReadAllText(InFolder("settings.json")));
    }

    [Fact]
    public void Changes_come_back()
    {
        var settings = Load();
        settings.GameFolder = "/Jeux été/SpaceHaven";
        settings.Basics = [new(1, 75)];
        settings.Save();

        settings = Load();
        Assert.Equal("/Jeux été/SpaceHaven", settings.GameFolder);
        Assert.Equal([new Basic(1, 75)], settings.Basics);
    }

    [Fact]
    public void Emptied_list_stays_empty()
    {
        var settings = Load();
        settings.Basics = [];
        settings.Save();
        Assert.Empty(Load().Basics);
    }

    [Fact]
    public void Unreadable_file_is_set_aside_and_replaced_by_the_defaults()
    {
        Write("settings.json", """{ "GameFolder": "D:\Games" """);
        var settings = Settings.Load(_folder, out var problem);
        Assert.NotNull(problem);
        Assert.Equal(5, settings.Basics.Count);
        Assert.Equal(["settings.json", "settings.unreadable.json"], Files);
        Assert.Equal("""{ "GameFolder": "D:\Games" """, File.ReadAllText(InFolder("settings.unreadable.json")));
    }

    [Fact]
    public void Settings_files_of_the_last_version_are_taken_over()
    {
        Write("basics.json", """[{"ItemId":7,"Amount":12}]""");
        Write("game-folder.txt", @"D:\Games\SpaceHaven");
        var settings = Load();
        Assert.Equal([new Basic(7, 12)], settings.Basics);
        Assert.Equal(@"D:\Games\SpaceHaven", settings.GameFolder);
        Assert.Equal(["settings.json"], Files);
    }

    [Fact]
    public void Folder_that_cannot_be_written_still_gives_the_defaults()
    {
        var settings = Settings.Load(InFolder("missing"), out var problem);
        Assert.NotNull(problem);
        Assert.Equal(5, settings.Basics.Count);
    }
}

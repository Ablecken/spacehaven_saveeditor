using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class SaveFileTests : IDisposable
{
    private readonly Fixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private SaveFile Load() => SaveFile.Load(Path.Combine(_fixture.Folder, "game"), Fixture.Library);

    private static Container Storage(SaveFile save, int number = 2) =>
        save.Ships[0].Devices.Single(d => d.Name == "Large Storage" && d.Number == number).Containers.Single();

    private static string ReadBackup(Backup backup)
    {
        using var zip = System.IO.Compression.ZipFile.OpenRead(backup.Path!);
        using var reader = new StreamReader(zip.GetEntry("game")!.Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public void Names_devices_and_numbers_the_duplicates()
    {
        _fixture.Write();
        var ship = Load().Ships.Single();

        Assert.True(ship.IsPlayers);
        Assert.Equal(["Large Storage #1", "Large Storage #2", "Autoturret", "Medical Cabinet"], ship.Devices.Select(d => d.Label));
        Assert.Equal(new Tile(5, 5), ship.Devices[1].Position);
        Assert.Contains(new Tile(5, 4), ship.Devices[1].Footprint);
        Assert.DoesNotContain(new Tile(0, 0), ship.Tiles.Keys);
    }

    [Fact]
    public void Wall_mounted_device_keeps_its_own_name_and_separate_lists()
    {
        _fixture.Write();
        var cabinet = Load().Ships[0].Devices.Single(d => d.Name == "Medical Cabinet");

        Assert.Equal([ContainerKind.InUse, ContainerKind.Storage], cabinet.Containers.Select(c => c.Kind));
        Assert.Equal([1, 2], cabinet.Containers.Select(c => c.Total));
        Assert.All(cabinet.Containers, c => Assert.False(c.CanAddItems));
    }

    [Theory]
    [InlineData("\n", "/>")]
    [InlineData("\r\n", " />")]
    public void Unedited_save_is_written_back_byte_for_byte(string newLine, string tagEnd)
    {
        var xml = Fixture.Xml.ReplaceLineEndings(newLine).Replace(" />", tagEnd);
        _fixture.Write(xml);
        Assert.Equal(xml, Load().ToText());
    }

    [Theory]
    [InlineData("Nuts & Bolts")]
    [InlineData("Nuts &amp; Bolts")]
    [InlineData("a < b > c")]
    [InlineData("two\nlines\tand\u001b")]
    public void Names_the_game_writes_unescaped_survive_an_edit_and_a_restore(string name)
    {
        var xml = Fixture.Xml.Replace("name=\"Ann\"", $"name=\"{name}\"");
        var path = _fixture.Write(xml);
        var save = Load();
        Assert.Equal(xml, save.ToText());
        Storage(save).Stocks[0].Count++;
        var backup = save.Save(_fixture.Backups);
        Assert.Contains($"name=\"{name}\"", File.ReadAllText(path));
        Load();

        _fixture.Backups.Restore(backup);
        Assert.Equal(xml, File.ReadAllText(path));
    }

    [Fact]
    public void Quotes_typed_in_a_name_cannot_break_the_save()
    {
        var path = _fixture.Write();
        var save = Load();
        save.Crew[0].FirstName = "Ann \"R&D\"";
        save.Save(_fixture.Backups);
        Assert.Contains("name=\"Ann 'R&D'\"", File.ReadAllText(path));
        Assert.Equal("Ann 'R&D'", Load().Crew[0].FirstName);
    }

    [Fact]
    public void Changing_a_count_changes_only_that_count_and_keeps_a_backup()
    {
        var path = _fixture.Write();
        var before = File.ReadAllText(path);
        var save = Load();
        Storage(save).Stocks[0].Count = 200;

        var backup = save.Save(_fixture.Backups);

        Assert.Equal(before.Replace("inStorage=\"20\"", "inStorage=\"200\""), File.ReadAllText(path));
        Assert.Equal(before, ReadBackup(backup));
        Assert.False(File.Exists(path + ".editing"));
    }

    [Fact]
    public void Adding_an_item_starts_a_new_stock_or_tops_up_the_existing_one()
    {
        _fixture.Write();
        var save = Load();
        Storage(save, 1).Add(new ItemInfo(1, "Carbon"), 15);
        Storage(save, 2).Add(new ItemInfo(1, "Carbon"), 5);
        save.Save(_fixture.Backups);

        var reloaded = Load();
        Assert.Equal(15, Storage(reloaded, 1).Stocks.Single().Count);
        Assert.Equal(25, Storage(reloaded, 2).Stocks[0].Count);
        Assert.Equal(3, Storage(reloaded, 2).Stocks.Count);
    }

    [Fact]
    public void Lowering_a_count_trims_worn_item_records()
    {
        var path = _fixture.Write();
        var save = Load();
        Storage(save).Stocks.Single(s => s.ItemId == 10).Count = 1;
        save.Save(_fixture.Backups);

        var text = File.ReadAllText(path);
        Assert.Contains("condition=\"90\"", text);
        Assert.DoesNotContain("condition=\"80\"", text);
        Assert.Contains("used=\"1\"", text);
    }

    [Fact]
    public void Zero_removes_the_stock_and_its_records()
    {
        var path = _fixture.Write();
        var save = Load();
        foreach (var stock in Storage(save).Stocks.Where(s => s.ItemId != 1)) stock.Count = 0;
        save.Save(_fixture.Backups);

        var text = File.ReadAllText(path);
        Assert.DoesNotContain("storedItemWears", text);
        Assert.DoesNotContain("storedItemTypes", text);
        Assert.Equal(["Carbon"], Storage(Load()).Stocks.Select(s => s.Name));
    }

    [Fact]
    public void Count_cannot_go_below_what_the_crew_has_reserved()
    {
        _fixture.Write();
        var carbon = Storage(Load()).Stocks[0];
        Assert.Throws<ArgumentOutOfRangeException>(() => carbon.Count = 1);
        Assert.Equal(20, carbon.Count);
    }

    [Fact]
    public void Refuses_to_overwrite_a_save_the_game_has_changed()
    {
        var path = _fixture.Write();
        var save = Load();
        Storage(save).Stocks[0].Count = 99;
        File.AppendAllText(path, "\n");
        var newer = File.ReadAllText(path);

        Assert.Throws<IOException>(() => save.Save(_fixture.Backups));
        Assert.Equal(newer, File.ReadAllText(path));
    }

    [Fact]
    public void Failed_save_leaves_the_file_alone_and_can_be_retried()
    {
        var path = _fixture.Write();
        var before = File.ReadAllText(path);
        var save = Load();
        Storage(save, 1).Add(new ItemInfo(1, "Carbon"), 15);
        var obstacle = Directory.CreateDirectory(path + ".editing");

        Assert.ThrowsAny<Exception>(() => save.Save(_fixture.Backups));
        Assert.Equal(before, File.ReadAllText(path));

        obstacle.Delete();
        save.Save(_fixture.Backups);
        Assert.Equal(15, Storage(Load(), 1).Stocks.Single().Count);
    }

    [Fact]
    public void Addable_items_leave_out_processes_and_corpses() =>
        Assert.Equal(["Carbon", "Painkillers", "Rifle & Scope", "Vest"], Fixture.Library.AddableItems.Select(i => i.Name));

    [Fact]
    public void Reads_steam_library_paths() =>
        Assert.Equal([@"D:\Games"], GameFolder.ParseLibraries("""  "path"    "D:\\Games"  """));
}

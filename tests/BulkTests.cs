using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class BulkTests : IDisposable
{
    private static readonly ItemInfo Carbon = new(1, "Carbon");

    private readonly Fixture _fixture = new();

    public BulkTests() => _fixture.Write();

    public void Dispose() => _fixture.Dispose();

    private SaveFile Load() => SaveFile.Load(Path.Combine(_fixture.Folder, "game"), Fixture.Library);

    /// <summary>Storage 1 is empty. Storage 2 has 20 Carbon (2 reserved, 3 coming), 3 worn rifles and 4 Painkillers (1 part-used).</summary>
    private static (Container Empty, Container Full) Storages(SaveFile save)
    {
        var storages = save.Ships[0].GeneralStorages.ToList();
        return (storages[0], storages[1]);
    }

    private static Stock Find(Container container, int id) => container.Stocks.Single(s => s.ItemId == id);

    [Fact]
    public void Credits_change_only_the_balance()
    {
        var save = Load();
        var before = File.ReadAllText(save.Path);
        Assert.Equal(5797, save.Credits!.Value);
        save.Credits.Value = 1_000_000;
        Assert.True(save.HasChanges);
        save.Save(_fixture.Backups);
        Assert.Equal(before.Replace("ca=\"5797\"", "ca=\"1000000\""), File.ReadAllText(save.Path));
    }

    [Fact]
    public void Worn_items_stay_worn_when_they_move()
    {
        var save = Load();
        var (empty, full) = Storages(save);
        full.Move(Find(full, 10), 2, empty);
        full.Move(Find(full, 11), 4, empty);
        save.Save(_fixture.Backups);

        (empty, full) = Storages(Load());
        Assert.Equal(["80", "70"], empty.Holder.Element("storedItemWears")!.Descendants("i").Select(i => (string?)i.Attribute("condition")));
        Assert.Equal(["90"], full.Holder.Element("storedItemWears")!.Descendants("i").Select(i => (string?)i.Attribute("condition")));
        Assert.Equal("1", (string?)empty.Holder.Element("storedItemTypes")!.Descendants("u").Single().Attribute("used"));
        Assert.Null(full.Holder.Element("storedItemTypes"));
        Assert.Equal([2, 4], empty.Stocks.Select(s => s.Count));
        Assert.Equal([1, 10], full.Stocks.Select(s => s.ItemId));
    }

    [Fact]
    public void Pristine_items_move_before_part_used_ones()
    {
        var save = Load();
        var (empty, full) = Storages(save);
        full.Move(Find(full, 11), 3, empty);
        save.Save(_fixture.Backups);
        Assert.Null(Storages(Load()).Empty.Holder.Element("storedItemTypes"));
    }

    [Fact]
    public void Moving_back_leaves_nothing_to_save()
    {
        var save = Load();
        var (empty, full) = Storages(save);
        full.Move(Find(full, 10), 2, empty);
        Assert.True(save.HasChanges);
        empty.Move(Find(empty, 10), 2, full);
        Assert.False(save.HasChanges);
    }

    [Fact]
    public void Typing_the_old_count_after_a_move_gives_new_items_not_copies_of_the_worn_ones()
    {
        var save = Load();
        var (empty, full) = Storages(save);
        full.Move(Find(full, 10), 3, empty);
        Find(full, 10).Count = 3;
        Assert.True(Find(full, 10).IsChanged);
        save.Save(_fixture.Backups);
        Assert.Null(Storages(Load()).Full.Holder.Element("storedItemWears"));
    }

    [Fact]
    public void Items_reserved_by_the_crew_stay()
    {
        var (empty, full) = Storages(Load());
        Assert.Equal(18, Find(full, 1).Movable);
        Assert.Throws<ArgumentOutOfRangeException>(() => full.Move(Find(full, 1), 19, empty));
        Assert.Throws<InvalidOperationException>(() => full.Move(Find(full, 1), 1, full));
        Assert.Empty(empty.Stocks);
    }

    [Fact]
    public void Top_up_adds_only_what_is_missing_where_the_item_already_is()
    {
        var save = Load();
        var ship = save.Ships[0];
        Assert.Equal((30, 0), ship.TopUp(Carbon, 50));
        Assert.Equal(50, Find(Storages(save).Full, 1).Count);
        Assert.Equal((0, 0), ship.TopUp(Carbon, 50));
        Assert.Equal((0, 0), ship.TopUp(Carbon, 10));
    }

    [Fact]
    public void Top_up_spills_over_and_never_overfills()
    {
        var save = Load();
        var (empty, full) = Storages(save);
        // Both hold 250, and 30 places are taken: 20 + 3 + 4 items and 3 on their way.
        Assert.Equal((470, 510), save.Ships[0].TopUp(Carbon, 1000));
        Assert.Equal(250, empty.Total);
        Assert.Equal(250, full.Total);
    }
}

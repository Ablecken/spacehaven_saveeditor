using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

/// <summary>Reads (never writes) a real install when SPACEHAVEN_DIR points at one.</summary>
public sealed class InstalledGameTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void Every_save_round_trips_and_every_item_has_a_name()
    {
        if (Environment.GetEnvironmentVariable("SPACEHAVEN_DIR") is not { } folder) return;

        var game = new GameFolder(folder);
        var library = GameLibrary.Load(game.Jar);
        var saves = game.FindSaves();
        Assert.NotEmpty(saves);
        foreach (var slot in saves)
        {
            var save = SaveFile.Load(slot.GameFile, library);
            Assert.Equal(File.ReadAllText(slot.GameFile), save.ToText());
            if (save.AwayMissionToText() is { } away) Assert.Equal(File.ReadAllText(Path.Combine(Path.GetDirectoryName(slot.GameFile)!, "away_game")), away);
            var stocks = save.Ships.SelectMany(s => s.Devices).SelectMany(d => d.Containers).SelectMany(c => c.Stocks).ToList();
            Assert.DoesNotContain(stocks, s => s.Name.StartsWith("Unknown item"));
            Assert.False(save.HasChanges);
            foreach (var person in save.Crew)
            {
                Assert.DoesNotContain(person.Gear, g => g.ItemId is { } id && library.ItemName(id).StartsWith("Unknown item"));
                output.WriteLine($"{person.FullName} ({person.ShipName}{(person.IsAway ? ", away" : "")}): {string.Join(", ", person.Gear.Select(g => g.ItemId is { } id ? library.ItemName(id) : "-"))}; {string.Join(", ", person.Injuries)}; {string.Join(", ", person.BadMoods)}");
            }
            foreach (var a in save.Aliens) output.WriteLine($"{slot.Name}: {a.Ship}: {a.Summary}. {string.Join(" ", a.Details)}");
            output.WriteLine($"{slot.Name}: {save.Ships.Count} ships, {stocks.Count} stocks");
        }
        foreach (var d in SaveFile.Load(saves[0].GameFile, library).Ships.First(s => s.IsPlayers).Devices)
            output.WriteLine($"{d.Label} {d.Position}: {string.Join("; ", d.Containers.Select(c => $"{c.Kind} {c.Total}/{c.Capacity} add={c.CanAddItems}"))}");
        foreach (var slot in Enum.GetValues<GearSlot>()) output.WriteLine($"{slot}: {string.Join(", ", library.Gear(slot).Select(g => g.Name))}");
        foreach (var a in library.Augmentations) output.WriteLine($"{a.Id} {a.Name}: {a.Effect}");
        output.WriteLine($"{library.AddableItems.Count}: {string.Join(", ", library.AddableItems)}");
    }
}

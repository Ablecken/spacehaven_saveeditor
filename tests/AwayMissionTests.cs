using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class AwayMissionTests : IDisposable
{
    private readonly Fixture _fixture = new();
    private readonly string _path;
    private readonly string _awayPath;

    public AwayMissionTests()
    {
        _path = _fixture.Write();
        _awayPath = Path.Combine(_fixture.Folder, "away_game");
        WriteAway(Fixture.Xml);
        WriteInfo("away=\"1\"");
    }

    public void Dispose() => _fixture.Dispose();

    private SaveFile Load() => SaveFile.Load(_path, Fixture.Library);

    /// <summary>Flo, on a derelict she doesn't own.</summary>
    private void WriteAway(string xml) => File.WriteAllText(_awayPath, xml.ReplaceLineEndings("\n")
        .Replace("entId=\"44\"", "entId=\"46\"").Replace("name=\"Ann\"", "name=\"Flo\"").Replace("TESTER", "WRECK").Replace("owner=\"Player\"", "owner=\"Pirate\""));

    private void WriteInfo(string away) => File.WriteAllText(Path.Combine(_fixture.Folder, "info"), $"<info version=\"21\" {away}/>\n");

    [Fact]
    public void Crew_on_an_away_mission_are_listed_with_where_they_are()
    {
        var save = Load();
        Assert.Equal([("Ann Bell", "TESTER", false), ("Flo Bell", "WRECK", true)], save.Crew.Select(c => (c.FullName, c.ShipName, c.IsAway)));
        Assert.Equal(["TESTER"], save.Ships.Select(s => s.Name));
        Assert.False(save.HasChanges);
    }

    [Theory]
    [InlineData("")]
    [InlineData("away=\"0\"")]
    public void A_file_left_from_an_earlier_mission_is_ignored(string away)
    {
        WriteInfo(away);
        Assert.Equal(["Ann Bell"], Load().Crew.Select(c => c.FullName));
    }

    [Fact]
    public void Healing_someone_away_changes_only_them()
    {
        var (game, away) = (File.ReadAllText(_path), File.ReadAllLines(_awayPath));
        var save = Load();
        save.Crew[1].HealInjuries = true;
        Assert.True(save.HasChanges);
        var backup = save.Save(_fixture.Backups);

        Assert.Empty(Load().Crew[1].Injuries);
        Assert.Equal(game, File.ReadAllText(_path));
        Assert.Equal(away.Where(l => !l.Contains("<c id=\"80\"")), File.ReadAllLines(_awayPath));

        _fixture.Backups.Restore(backup);
        Assert.Equal(away, File.ReadAllLines(_awayPath));
    }

    [Fact]
    public void Nothing_is_written_when_the_mission_changed_on_disk()
    {
        var save = Load();
        save.Crew[0].HealInjuries = true;
        var game = File.ReadAllText(_path);
        File.AppendAllText(_awayPath, "\n");
        Assert.Throws<IOException>(() => save.Save(_fixture.Backups));
        Assert.Equal(game, File.ReadAllText(_path));
    }

    [Fact]
    public void Someone_new_based_on_them_stays_at_home()
    {
        var save = Load();
        Assert.Equal("TESTER", save.AddCrew(save.Crew[1])!.ShipName);
    }

    [Fact]
    public void Their_parasites_go_but_those_of_the_wreck_stay()
    {
        const string mood = "<c id=\"83\" level=\"1\" />";
        WriteAway(Fixture.Xml.Replace(mood, mood + "<c id=\"3118\" level=\"1\" /><c id=\"4079\" level=\"1\" />")
            .Replace("<settings owner", "<parasites><p attachedTo=\"46\" /><p attachedTo=\"0\" sleepTime=\"9\" /></parasites><settings owner"));
        var save = Load();
        Assert.Empty(save.Aliens);
        Assert.Equal((1, "Flo Bell"), (save.Parasites.Loose, Assert.Single(save.Parasites.Infected)));
        save.Parasites.IsOn = true;
        save.Save(_fixture.Backups);

        Assert.False(Load().Parasites.HasAny);
        Assert.Contains("<parasites><p attachedTo=\"0\" sleepTime=\"9\" /></parasites>", File.ReadAllText(_awayPath));
    }
}

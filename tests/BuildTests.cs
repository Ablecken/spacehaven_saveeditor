using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class BuildTests : IDisposable
{
    /// <summary>TESTER is at tile 100, 100 with room to its upper right, and an asteroid past its upper left side.</summary>
    private const string Xml = """
        <game>
          <settings gm="1">
            <diff id="1" sandbox="false" />
          </settings>
          <space sx="382" sy="382">
            <e x="110" y="160" m="36" />
          </space>
          <ships>
            <ship sid="1" sx="28" sy="28" ox="0" oy="3200" sname="TESTER">
              <e x="5" y="5" m="60" />
              <settings owner="Player" />
            </ship>
          </ships>
        </game>
        """;

    private readonly Fixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private SaveFile Load(string xml) => SaveFile.Load(_fixture.Write(xml), Fixture.Library);

    private SaveFile LoadWithShip(string attributes, string owner = "Player") => Load(Xml.Replace("  </ships>",
        $"""    <ship sid="2" {attributes} sname="OTHER"><settings owner="{owner}" /></ship>{"\n"}  </ships>"""));

    private static AreaSize Squares(int x, int y) => new(x * 28, y * 28);

    private static string? Problem(SaveFile save, int x, int y) =>
        save.Ships[0].Area!.Options().Single(o => o.Size == Squares(x, y)).Problem;

    [Fact]
    public void Sandbox_and_area_change_only_their_own_settings()
    {
        var save = Load(Xml);
        Assert.False(save.HasChanges);
        save.Sandbox!.IsOn = true;
        save.Ships[0].Area!.Resize(Squares(3, 2));
        Assert.True(save.HasChanges);
        save.Save(_fixture.Backups);

        Assert.Equal(Xml.Replace("sandbox=\"false\"", "sandbox=\"true\"").Replace("sx=\"28\" sy=\"28\"", "sx=\"84\" sy=\"56\""), File.ReadAllText(save.Path));
    }

    [Fact]
    public void Sandbox_can_be_turned_off_again()
    {
        var save = Load(Xml.Replace("sandbox=\"false\"", "sandbox=\"true\""));
        Assert.True(save.Sandbox!.IsOn);
        save.Sandbox.IsOn = false;
        save.Save(_fixture.Backups);
        Assert.Equal(Xml, File.ReadAllText(save.Path));
    }

    [Fact]
    public void Save_without_difficulty_settings_has_no_sandbox_switch()
    {
        _fixture.Write();
        Assert.Null(SaveFile.Load(Path.Combine(_fixture.Folder, "game"), Fixture.Library).Sandbox);
    }

    [Fact]
    public void Area_cannot_grow_over_asteroids()
    {
        var save = Load(Xml);
        Assert.Null(Problem(save, 3, 2));
        Assert.Equal("Asteroids are in the way", Problem(save, 1, 3));
        Assert.Throws<InvalidOperationException>(() => save.Ships[0].Area!.Resize(Squares(1, 3)));
        Assert.False(save.HasChanges);
    }

    [Fact]
    public void Area_cannot_grow_over_another_ship()
    {
        // Tile 140, 100.
        var save = LoadWithShip("sx=\"28\" sy=\"28\" ox=\"1280\" oy=\"3840\"", "Merchant");
        Assert.Equal("OTHER is in the way", Problem(save, 2, 1));
        Assert.Null(Problem(save, 1, 2));
        Assert.Null(save.Ships[1].Area);
    }

    [Fact]
    public void Area_cannot_grow_past_the_edge_of_the_sector()
    {
        // Tile 340, 100.
        var save = Load(Xml.Replace("ox=\"0\" oy=\"3200\"", "ox=\"7680\" oy=\"7040\""));
        Assert.Equal("Too close to the edge of the sector", Problem(save, 2, 1));
        Assert.Null(Problem(save, 1, 2));
    }

    [Fact]
    public void Players_ships_share_nine_squares()
    {
        var save = LoadWithShip("sx=\"56\" sy=\"84\" ox=\"0\" oy=\"9600\"");
        Assert.Null(Problem(save, 3, 1));
        Assert.Equal("Your ships can only have 9 squares together", Problem(save, 2, 2));
    }

    [Fact]
    public void Area_never_shrinks_and_odd_sizes_are_kept()
    {
        var sizes = Load(Xml.Replace("sx=\"28\" sy=\"28\"", "sx=\"34\" sy=\"30\"")).Ships[0].Area!.Options().Select(o => o.Size);
        Assert.Equal([new(34, 30), Squares(2, 2), Squares(2, 3), Squares(3, 2), Squares(3, 3)], sizes);
    }

    [Fact]
    public void Stations_have_no_area_to_change() =>
        Assert.Null(Load(Xml.Replace("sid=\"1\"", "sid=\"1\" sta=\"1\"")).Ships[0].Area);
}

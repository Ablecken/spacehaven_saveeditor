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

    /// <summary>TESTER as an asteroid base of 3 x 3 in a station game, away from the asteroid.</summary>
    private static readonly string BaseXml = Xml.Replace("gm=\"1\"", "gm=\"2\"").Replace("x=\"110\" y=\"160\"", "x=\"10\" y=\"10\"")
        .Replace("sid=\"1\" sx=\"28\" sy=\"28\"", "sid=\"1\" sta=\"1\" sx=\"84\" sy=\"84\"")
        .Replace("<settings owner=", "<station type=\"Asteroid\" sx=\"84\" sy=\"84\" />\n      <settings owner=");

    [Fact]
    public void Base_grows_together_with_its_map_of_the_rock()
    {
        var save = Load(BaseXml);
        save.Ships[0].Area!.Resize(Squares(4, 4));
        save.Save(_fixture.Backups);
        Assert.Equal(BaseXml.Replace("sx=\"84\" sy=\"84\"", "sx=\"112\" sy=\"112\""), File.ReadAllText(save.Path));
    }

    [Fact]
    public void Only_a_base_in_a_station_game_can_be_four_squares_long()
    {
        Assert.Equal([Squares(3, 3), Squares(3, 4), Squares(4, 3), Squares(4, 4)], Load(BaseXml).Ships[0].Area!.Options().Select(o => o.Size));
        Assert.Equal([Squares(3, 3)], Load(BaseXml.Replace("gm=\"2\"", "gm=\"1\"")).Ships[0].Area!.Options().Select(o => o.Size));
        Assert.Equal(9, Load(Xml.Replace("gm=\"1\"", "gm=\"2\"")).Ships[0].Area!.Options().Count);
    }

    [Fact]
    public void Bases_and_ships_do_not_share_squares()
    {
        // The ship is at tile 10, 200.
        var ship = "    <ship sid=\"2\" sx=\"28\" sy=\"28\" ox=\"-6080\" oy=\"3360\" sname=\"OTHER\"><settings owner=\"Player\" /></ship>\n  </ships>";
        var save = Load(BaseXml.Replace("  </ships>", ship));
        Assert.Null(Problem(save, 4, 4));
        Assert.Null(save.Ships[1].Area!.Options().Single(o => o.Size == Squares(3, 3)).Problem);
    }

    [Fact]
    public void Station_without_a_map_of_rock_does_not_get_one()
    {
        var xml = Xml.Replace("sid=\"1\"", "sid=\"1\" sta=\"1\"").Replace("<settings owner=", "<station type=\"Normal\" />\n      <settings owner=");
        var save = Load(xml);
        save.Ships[0].Area!.Resize(Squares(2, 1));
        save.Save(_fixture.Backups);
        Assert.Equal(xml.Replace("sx=\"28\"", "sx=\"56\""), File.ReadAllText(save.Path));
    }

    [Fact]
    public void Ground_of_a_base_tells_open_squares_from_rock_and_minerals()
    {
        // 64 is restricted, 256 unclaimed, and 4096 counts the devices that need the square clear.
        var save = Load(BaseXml.Replace("<e x=\"5\" y=\"5\" m=\"60\" />", """
            <e x="5" y="5" m="100" /><e x="5" y="5" m="60" />
            <e x="1" y="1" m="100" />
            <e x="2" y="1" m="101" sh="64" />
            <e x="3" y="1" m="102" />
            <e x="4" y="1" m="103" />
            <e x="1" y="2" m="100" sh="64" /><e x="1" y="2" m="104" sh="64" />
            <e x="2" y="2" m="100" sh="320" /><e x="3" y="2" m="100" sh="320" />
            <e x="2" y="2" m="105" sh="320"><l x="3" y="2" sh="320" /></e>
            <e x="4" y="2" m="101" sh="320" />
            <e x="1" y="3" m="100" sh="320" />
            <e x="2" y="3" m="-2" sh="320" />
            <e x="3" y="3" m="100" sh="4160" />
            <e x="0" y="0" m="-2" sh="61504" />
            """));
        var salvage = new Ground(GroundKind.Salvage, "Salvage", false);
        var unclaimed = new Ground(GroundKind.Unclaimed, "Unclaimed area", false);
        var open = new Ground(GroundKind.Open, "Open ground", true);
        Assert.Equal(new Dictionary<Tile, Ground>
        {
            [new(1, 1)] = open,
            [new(2, 1)] = new(GroundKind.Rock, "Rock", true),
            [new(3, 1)] = open,
            [new(4, 1)] = open,
            [new(1, 2)] = new(GroundKind.Energium, "Energium", true),
            [new(2, 2)] = salvage,
            [new(3, 2)] = salvage,
            [new(4, 2)] = new(GroundKind.Rock, "Rock", false),
            [new(1, 3)] = unclaimed,
            [new(2, 3)] = unclaimed,
            [new(3, 3)] = new(GroundKind.Blocked, "Blocked", true),
        }, save.Ships[0].Ground);
        Assert.False(save.HasChanges);
    }

    [Fact]
    public void Ship_in_space_has_no_ground() => Assert.Empty(Load(Xml.Replace("m=\"60\"", "m=\"-2\" sh=\"320\"")).Ships[0].Ground);
}

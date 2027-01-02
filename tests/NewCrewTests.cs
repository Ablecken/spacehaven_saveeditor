using System.Xml.Linq;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class NewCrewTests : IDisposable
{
    private readonly Fixture _fixture = new();
    private readonly string _path;

    public NewCrewTests() => _path = _fixture.Write();

    public void Dispose() => _fixture.Dispose();

    private SaveFile Load() => SaveFile.Load(_path, Fixture.Library);

    private static List<XElement> People(SaveFile save) =>
        XDocument.Parse(save.ToText()).Descendants("characters").Elements("c").ToList();

    /// <summary>Adds someone based on the first person, saves, and returns the new one as the game will read them.</summary>
    private XElement AddAndSave(Action<CrewMember>? edit = null)
    {
        var save = Load();
        var added = save.AddCrew(save.Crew[0])!;
        edit?.Invoke(added);
        save.Save(_fixture.Backups);
        return People(Load()).Single(p => (int)p.Attribute("entId")! == added.EntityId);
    }

    [Fact]
    public void Someone_new_has_the_abilities_and_gear_but_not_the_name()
    {
        var save = Load();
        var added = save.AddCrew(save.Crew[0])!;
        (added.FirstName, added.LastName) = ("Zed", "");
        Assert.True(save.HasChanges);
        save.Save(_fixture.Backups);

        var crew = Load().Crew;
        Assert.Equal(["Ann Bell", "Zed"], crew.Select(c => c.FullName));
        var (ann, zed) = (crew[0], crew[1]);
        Assert.Equal(ann.Traits, zed.Traits);
        Assert.Equal(ann.Attributes.Select(a => a.Value), zed.Attributes.Select(a => a.Value));
        Assert.Equal(ann.Skills.Select(s => (s.Level.Value, s.Limit.Value)), zed.Skills.Select(s => (s.Level.Value, s.Limit.Value)));
        Assert.Equal(ann.Gear.Select(g => g.ItemId), zed.Gear.Select(g => g.ItemId));
        Assert.Equal(ann.ShipName, zed.ShipName);
        Assert.False(zed.IsNew);
        Assert.Equal((true, false), (ann.HasCondition, zed.HasCondition));
    }

    [Fact]
    public void Nothing_of_what_the_other_person_went_through_comes_along()
    {
        var added = AddAndSave();
        Assert.Equal(["pers", "inv", "loadout", "ai"], added.Elements().Select(e => e.Name.LocalName));
        Assert.Equal(["attr", "traits", "skills", "sociality"], added.Element("pers")!.Elements().Select(e => e.Name.LocalName));
        Assert.Empty(added.Descendants("l"));
        Assert.Equal(["bsid"], added.Element("pers")!.Attributes().Select(a => a.Name.LocalName));
        Assert.Null(added.Element("ai")!.Attribute("hobid"));
        Assert.Equal("42", (string?)added.Element("ai")!.Attribute("hsid"));
        Assert.Equal("0", (string?)added.Element("inv")!.Element("b")!.Attribute("itid"));
    }

    [Fact]
    public void Everyone_gets_an_id_of_their_own_and_the_game_counts_on_from_there()
    {
        var save = Load();
        var first = save.AddCrew(save.Crew[0])!;
        var second = save.AddCrew(first)!;
        save.Save(_fixture.Backups);

        Assert.Equal((501, 502), (first.EntityId, second.EntityId));
        Assert.Equal(["44", "45", "501", "502"], People(Load()).Select(p => (string?)p.Attribute("entId")));
        Assert.Contains("<masterData idCounter=\"502\" />", File.ReadAllText(_path));
    }

    [Fact]
    public void Only_the_new_person_and_the_counter_differ_in_the_file()
    {
        var before = File.ReadAllLines(_path);
        AddAndSave();
        var after = File.ReadAllLines(_path);
        Assert.Equal(["  <masterData idCounter=\"500\" />"], before.Except(after));
        Assert.True(after.Length > before.Length);
    }

    [Fact]
    public void The_game_picks_the_looks_unless_they_should_stay()
    {
        var added = AddAndSave();
        Assert.All(["bb", "bs", "bh", "bp", "orgColor", "colorSet"], look => Assert.Null(added.Attribute(look)));

        added = AddAndSave(a => a.KeepLooks = true);
        Assert.Equal(("f", "2", "744"), ((string?)added.Attribute("bb"), (string?)added.Attribute("bp"), (string?)added.Element("colors")!.Attribute("skinSet")));
    }

    [Fact]
    public void They_stand_next_to_someone_who_sits_not_in_the_chair()
    {
        var added = AddAndSave();
        Assert.Equal(("5.0", "7.0", "Walk"), ((string?)added.Attribute("x"), (string?)added.Attribute("y"), (string?)added.Attribute("task")));
    }

    [Fact]
    public void Edits_that_are_not_saved_yet_are_copied_too_and_then_go_their_own_way()
    {
        var save = Load();
        var ann = save.Crew[0];
        ann.AddTrait(70);
        ann.Skills[0].SetLevel(9);
        ann.Augmentations.First = 90;
        ann.Gear[(int)GearSlot.Armor].ItemId = 14;
        var added = save.AddCrew(ann)!;
        added.Skills[0].SetLevel(10);
        ann.RemoveTrait(70);
        save.Save(_fixture.Backups);

        var crew = Load().Crew;
        Assert.Equal((9, 10), (crew[0].Skills[0].Level.Value, crew[1].Skills[0].Level.Value));
        Assert.Equal([72], crew[0].Traits);
        Assert.Equal([72, 70], crew[1].Traits);
        Assert.Equal(90, crew[1].Augmentations.First);
        Assert.Equal(14, crew[1].Gear[(int)GearSlot.Armor].ItemId);
    }

    [Fact]
    public void Someone_new_can_be_taken_back_but_nobody_else()
    {
        var save = Load();
        var added = save.AddCrew(save.Crew[0])!;
        save.RemoveNewCrew(added);
        Assert.False(save.HasChanges);
        Assert.Throws<ArgumentException>(() => save.RemoveNewCrew(save.Crew[0]));
    }

    [Fact]
    public void A_pilot_in_a_shuttle_gets_company_on_a_ship_instead()
    {
        var xml = Fixture.Xml;
        var start = xml.IndexOf("<c cid=\"89\"", StringComparison.Ordinal);
        var end = xml.IndexOf("<c entId=\"45\"", StringComparison.Ordinal);
        var pilot = xml[start..end].Replace("entId=\"44\"", "entId=\"46\"").Replace("\"Ann\"", "\"Pia\"");
        _fixture.Write(xml.Replace("</game>", $"<crafts><c cname=\"Moth\" side=\"Player\"><characters>{pilot}</characters></c></crafts></game>"));

        var save = Load();
        var added = save.AddCrew(save.Crew.Single(c => c.FirstName == "Pia"))!;
        Assert.Equal("TESTER", added.ShipName);
    }

    [Theory]
    [InlineData("fac=\"461\"", "fac=\"461\" otsde=\"1\"")]
    [InlineData("hsid=\"42\"", "hsid=\"42\" prf=\"1\"")]
    [InlineData("<settings owner=\"Player\" />", "<settings owner=\"Merchant\" />")]
    public void Nobody_is_added_out_in_space_from_a_prisoner_or_on_someone_elses_ship(string from, string to)
    {
        _fixture.Write(Fixture.Xml.Replace(from, to));
        var save = Load();
        Assert.Null(save.AddCrew(save.Crew[0]));
        Assert.False(save.HasChanges);
    }
}

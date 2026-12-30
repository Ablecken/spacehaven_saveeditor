using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class CrewTests : IDisposable
{
    private readonly Fixture _fixture = new();
    private readonly string _path;

    public CrewTests() => _path = _fixture.Write();

    public void Dispose() => _fixture.Dispose();

    private SaveFile Load() => SaveFile.Load(_path, Fixture.Library);

    [Fact]
    public void Someone_flying_a_shuttle_is_still_listed()
    {
        var start = Fixture.Xml.IndexOf("<characters>", StringComparison.Ordinal);
        var end = Fixture.Xml.IndexOf("</characters>", StringComparison.Ordinal) + "</characters>".Length;
        var flying = Fixture.Xml.Remove(start, end - start)
            .Replace("</game>", $"<crafts><c cname=\"Nuts & Bolts\">{Fixture.Xml[start..end]}</c></crafts></game>");
        _fixture.Write(flying);

        var pilot = Load().Crew.Single();
        Assert.Equal(("Ann Bell", "Nuts & Bolts"), (pilot.FullName, pilot.ShipName));
    }

    [Fact]
    public void Reads_only_the_players_crew_with_the_games_names()
    {
        var ann = Load().Crew.Single();

        Assert.Equal(("Ann Bell", "TESTER", 74), (ann.FullName, ann.ShipName, ann.Health));
        Assert.Equal([72], ann.Traits);
        Assert.Equal(["Zest"], ann.Attributes.Select(a => a.Name));
        Assert.Equal(["Mining"], ann.Skills.Select(s => s.Name));
        Assert.Equal(["Wound"], ann.Injuries);
        Assert.Equal(["Hero", "Wimp"], Fixture.Library.Traits.Select(t => t.Name));
    }

    [Fact]
    public void Edits_survive_a_save_and_touch_nothing_else()
    {
        var before = File.ReadAllLines(_path);
        var save = Load();
        var ann = save.Crew.Single();
        (ann.FirstName, ann.LastName) = ("Zoë", "O'Neil & \"Co\"");
        ann.RemoveTrait(72);
        ann.AddTrait(70);
        ann.Attributes[0].Value = 5;
        ann.RestFully = true;
        Assert.True(save.HasChanges);
        save.Save(_fixture.Backups);

        var reloaded = Load();
        var zoe = reloaded.Crew.Single();
        Assert.Equal(("Zoë O'Neil & 'Co'", 5), (zoe.FullName, zoe.Attributes[0].Value));
        Assert.Equal([70], zoe.Traits);
        Assert.False(reloaded.HasChanges);
        Assert.Equal(5, before.Zip(File.ReadAllLines(_path)).Count(l => l.First != l.Second));
    }

    [Fact]
    public void Healing_removes_injuries_but_not_moods()
    {
        var save = Load();
        save.Crew.Single().HealInjuries = true;
        save.Save(_fixture.Backups);

        Assert.Empty(Load().Crew.Single().Injuries);
        Assert.Contains("<c id=\"81\" level=\"1\" />", File.ReadAllText(_path));
    }

    [Fact]
    public void Raising_a_skill_past_its_limit_raises_the_limit_and_keeps_the_total_legal()
    {
        var save = Load();
        save.Crew.Single().Skills[0].SetLevel(8);
        save.Save(_fixture.Backups);

        Assert.Contains("<s sk=\"2\" level=\"8\" pot=\"2\" mxp=\"2\" mxn=\"8\" exp=\"0\" expd=\"0\" />", File.ReadAllText(_path));
    }

    [Fact]
    public void Lowering_a_limit_lowers_the_level()
    {
        var skill = Load().Crew.Single().Skills[0];
        skill.SetLimit(0);
        Assert.Equal(0, skill.Level.Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => skill.SetLevel(11));
    }

    [Fact]
    public void A_skill_at_the_very_top_has_no_room_for_bonus_levels()
    {
        var ann = Edit(ann => ann.Skills[0].SetLevel(10));
        Assert.Equal((10, 10, 0), (ann.Skills[0].Level.Value, ann.Skills[0].Limit.Value, ann.Skills[0].BonusLevels));
    }

    [Fact]
    public void Traits_can_be_added_and_all_removed()
    {
        Assert.Equal([72, 70], Edit(ann => { ann.AddTrait(70); ann.AddTrait(70); }).Traits);
        Assert.Empty(Edit(ann => { ann.RemoveTrait(70); ann.RemoveTrait(72); }).Traits);
        Assert.Equal([70], Edit(ann => ann.AddTrait(70)).Traits);
    }

    [Fact]
    public void Undoing_a_trait_or_implant_is_no_change()
    {
        var ann = Load().Crew.Single();
        ann.AddTrait(70);
        ann.Augmentations.First = 90;
        Assert.True(ann.IsChanged);
        ann.RemoveTrait(70);
        ann.Augmentations.First = null;
        Assert.False(ann.IsChanged);
    }

    [Fact]
    public void Library_lists_real_implants_with_their_effect()
    {
        Assert.Equal([("Halo", "Working speed +15%", false), ("Mining +1", "Can train this skill one level higher", true)],
            Fixture.Library.Augmentations.Select(a => (a.Name, a.Effect, a.IsSkillChip)));
    }

    [Fact]
    public void Implants_are_installed_and_chosen_so_nobody_goes_to_surgery()
    {
        var ann = Edit(ann => (ann.Augmentations.First, ann.Augmentations.Second) = (90, 92));
        Assert.Equal((90, 92), (ann.Augmentations.First, ann.Augmentations.Second));
        Assert.Contains("<aug primary=\"90\" secondary=\"92\"><installed><d id=\"90\" /><d id=\"92\" /></installed></aug>", File.ReadAllText(_path));

        ann = Edit(ann => ann.Augmentations.First = null);
        Assert.Equal((null, 92), (ann.Augmentations.First, ann.Augmentations.Second));

        ann = Edit(ann => ann.Augmentations.Second = null);
        Assert.Contains("<aug primary=\"0\" secondary=\"0\"", File.ReadAllText(_path));
        Assert.DoesNotContain("<installed>", File.ReadAllText(_path));
    }

    [Fact]
    public void The_same_implant_moves_instead_of_doubling()
    {
        var implants = Load().Crew.Single().Augmentations;
        implants.First = 90;
        implants.Second = 90;
        Assert.Equal((null, 90), (implants.First, implants.Second));
    }

    [Fact]
    public void Clearing_bad_moods_leaves_good_ones_injuries_and_needs()
    {
        Assert.Equal(["My friend died"], Load().Crew.Single().BadMoods);
        var ann = Edit(ann => ann.ClearBadMoods = true);
        Assert.Empty(ann.BadMoods);
        Assert.Equal(["Wound"], ann.Injuries);
        var text = File.ReadAllText(_path);
        Assert.Contains("<c id=\"81\" level=\"1\" />", text);
        Assert.Contains("<c id=\"83\" level=\"1\" />", text);
    }

    [Fact]
    public void Filling_food_never_takes_any_away()
    {
        Edit(ann => ann.FillFood = true);
        var text = File.ReadAllText(_path);
        Assert.Contains("<stored protein=\"15.0\" carbs=\"10.0\" fat=\"16.6\" vitamins=\"40.0\" toxins=\"0.0\" />", text);
        Assert.Contains("<belly protein=\"15.0\" carbs=\"30.0\" fat=\"10.0\" vitamins=\"10.0\" toxins=\"0.0\" />", text);
    }

    [Fact]
    public void Library_sorts_gear_into_slots()
    {
        Assert.Equal([new GearInfo(10, "Rifle & Scope", 3)], Fixture.Library.Gear(GearSlot.Primary));
        Assert.Equal(["Vest"], Fixture.Library.Gear(GearSlot.Armor).Select(g => g.Name));
        Assert.Equal(["Painkillers"], Fixture.Library.Gear(GearSlot.Secondary).Select(g => g.Name));
        Assert.Equal(["Painkillers"], Fixture.Library.Gear(GearSlot.Pocket2).Select(g => g.Name));
        Assert.Equal("Rifle & Scope (badly worn)", Fixture.Library.ItemName(13));
    }

    [Fact]
    public void Gear_changes_what_they_hold_and_what_they_are_told_to_carry()
    {
        var ann = Edit(ann =>
        {
            ann.Gear[(int)GearSlot.Primary].ItemId = 10;
            ann.Gear[(int)GearSlot.Armor].ItemId = 14;
        });
        Assert.Equal([10, null, 14, null, null, null], ann.Gear.Select(g => g.ItemId));
        var text = File.ReadAllText(_path);
        Assert.Contains("<b eid=\"10\" x=\"0.0\" y=\"0.0\" id=\"10\" grndTime=\"0\" itid=\"0\" />", text);
        Assert.Contains("<loadout armor=\"14\" primary=\"10\" secondary=\"0\"", text);

        Edit(ann => ann.Gear[(int)GearSlot.Primary].ItemId = null);
        text = File.ReadAllText(_path);
        Assert.DoesNotContain("<b eid", text);
        Assert.Contains("<loadout armor=\"14\" primary=\"0\"", text);
    }

    private CrewMember Edit(Action<CrewMember> edit)
    {
        var save = Load();
        edit(save.Crew.Single());
        save.Save(_fixture.Backups);
        return Load().Crew.Single();
    }
}

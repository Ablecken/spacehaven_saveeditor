using System.Globalization;
using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>A number in the save that can be changed within limits.</summary>
public sealed class Rating
{
    private readonly XElement _element;
    private readonly string _attribute;
    private int _value;

    internal Rating(string name, XElement element, string attribute, int minimum, int maximum)
    {
        (Name, _element, _attribute) = (name, element, attribute);
        SavedValue = _value = element.Int(attribute);
        // Keep whatever is already there valid, in case a mod went past the usual limits.
        Minimum = Math.Min(minimum, SavedValue);
        Maximum = Math.Max(maximum, SavedValue);
    }

    public string Name { get; }
    public int SavedValue { get; }
    public int Minimum { get; }
    public int Maximum { get; }
    public bool IsChanged => Value != SavedValue;

    public int Value
    {
        get => _value;
        set => _value = value >= Minimum && value <= Maximum
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), $"{Name} must be between {Minimum} and {Maximum}.");
    }

    internal void Apply()
    {
        if (IsChanged) _element.SetAttributeValue(_attribute, Value);
    }
}

public sealed class Skill
{
    /// <summary>
    /// The game's limit for a level including the bonus "potential" levels. People can only train the ordinary level to 8,
    /// but the game accepts one up to this limit from a save.
    /// </summary>
    private const int HighestLevel = 10;

    private readonly XElement _element;

    internal Skill(string name, XElement element)
    {
        _element = element;
        Name = name;
        Level = new Rating(name, element, "level", 0, HighestLevel);
        Limit = new Rating($"{name} limit", element, "mxn", 0, HighestLevel);
    }

    public string Name { get; }

    /// <summary>The current level, without bonus levels.</summary>
    public Rating Level { get; }

    /// <summary>How far this person can learn the skill.</summary>
    public Rating Limit { get; }

    public int BonusLevels => _element.Int("pot");
    public bool IsChanged => Level.IsChanged || Limit.IsChanged;

    /// <summary>Raises the limit too when the level would pass it, as the game does.</summary>
    public void SetLevel(int level)
    {
        Level.Value = level;
        if (Limit.Value < level) Limit.Value = level;
    }

    /// <summary>Lowers the level too when it would be past the limit.</summary>
    public void SetLimit(int limit)
    {
        Limit.Value = limit;
        if (Level.Value > limit) Level.Value = limit;
    }

    internal void Apply()
    {
        // Experience counts towards the next level, so it means nothing after a jump.
        if (Level.IsChanged) _element.SetAttributeValue("exp", 0);
        Level.Apply();
        Limit.Apply();

        var room = Math.Max(0, HighestLevel - Limit.Value);
        foreach (var bonus in (string[])["mxp", "pot"])
            if (Limit.IsChanged && _element.Int(bonus) > room) _element.SetAttributeValue(bonus, room);
    }
}

public sealed class CrewMember
{
    private readonly XElement _element;
    private readonly XElement _personality;
    private readonly List<(XElement Element, string Name)> _injuries;
    private readonly string _savedFirstName;
    private readonly string _savedLastName;
    private readonly List<(XElement Element, string Name)> _badMoods;
    private readonly int[] _savedTraits;
    private readonly List<int> _traits;

    internal CrewMember(XElement element, string shipName, GameLibrary library)
    {
        _element = element;
        _personality = element.Element("pers")!;
        ShipName = shipName;
        FirstName = _savedFirstName = (string?)element.Attribute("name") ?? "";
        LastName = _savedLastName = (string?)element.Attribute("lname") ?? "";
        _savedTraits = _personality.Element("traits")?.Elements("t").Select(t => t.Int("id")).ToArray() ?? [];
        _traits = [.. _savedTraits];
        Attributes = (_personality.Element("attr")?.Elements("a") ?? [])
            .Select(a => new Rating(library.Text(a.Int("id")) ?? $"Attribute {a.Int("id")}", a, "points", 1, 5)).ToList();
        Skills = CrewReader.ReadSkills(_personality, library);
        _injuries = Conditions(library.InjuryName);
        _badMoods = Conditions(library.BadMoodName);
        Augmentations = new Augmentations(element, library);
        Gear = Enum.GetValues<GearSlot>().Select(slot => new Gear(slot, element)).ToList();
    }

    public string ShipName { get; }

    /// <summary>The id is stable between loads, unlike the name.</summary>
    public int EntityId => _element.Int("entId");

    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string FullName => $"{FirstName} {LastName}".Trim();
    public IReadOnlyList<int> Traits => _traits;
    public IReadOnlyList<Rating> Attributes { get; }
    public IReadOnlyList<Skill> Skills { get; }
    public Augmentations Augmentations { get; }
    public IReadOnlyList<Gear> Gear { get; }
    public int Health => Property("Health");
    public int Rest => Property("Rest");
    public IEnumerable<string> Injuries => _injuries.Select(i => i.Name);
    public IEnumerable<string> BadMoods => _badMoods.Select(m => m.Name);

    /// <summary>Remove every injury and illness. The game works out health from what is left.</summary>
    public bool HealInjuries { get; set; }

    /// <summary>Clear the tiredness built up from being awake and working. The game works out rest from it.</summary>
    public bool RestFully { get; set; }

    /// <summary>Remove everything that lowers their mood for a while. What the game works out from their needs stays.</summary>
    public bool ClearBadMoods { get; set; }

    /// <summary>Fill their stomach and their reserves of every nutrient. The game works out food from those.</summary>
    public bool FillFood { get; set; }

    public bool TraitsAreChanged => !_traits.SequenceEqual(_savedTraits);

    public bool IsChanged =>
        FirstName != _savedFirstName || LastName != _savedLastName || HealInjuries || RestFully || ClearBadMoods || FillFood
        || TraitsAreChanged || Augmentations.IsChanged
        || Attributes.Any(a => a.IsChanged) || Skills.Any(s => s.IsChanged) || Gear.Any(g => g.IsChanged);

    public void AddTrait(int id)
    {
        if (!_traits.Contains(id)) _traits.Add(id);
    }

    public void RemoveTrait(int id) => _traits.RemoveAll(t => t == id);

    internal void Apply()
    {
        if (FirstName != _savedFirstName) _element.SetAttributeValue("name", FirstName);
        if (LastName != _savedLastName) _element.SetAttributeValue("lname", LastName);
        foreach (var attribute in Attributes) attribute.Apply();
        foreach (var skill in Skills) skill.Apply();
        foreach (var gear in Gear) gear.Apply();
        Augmentations.Apply();
        if (TraitsAreChanged) ApplyTraits();
        if (HealInjuries) Remove(_injuries);
        if (ClearBadMoods) Remove(_badMoods);
        if (FillFood) ApplyFood();

        if (RestFully && _element.Element("props")?.Element("Rest") is { } rest)
            foreach (var tiredness in rest.Elements().Where(e => e.Name == "awl" || e.Name == "wol"))
                tiredness.SetAttributeValue("change", 0);
    }

    private void ApplyTraits()
    {
        var traits = _personality.Element("traits");
        if (traits is null) _personality.AddWithIndent(traits = new XElement("traits"));
        var saved = traits.Elements("t").ToList();
        foreach (var (trait, id) in saved.Zip(_traits)) trait.SetAttributeValue("id", id);
        foreach (var trait in saved.Skip(_traits.Count)) trait.RemoveWithIndent();
        foreach (var id in _traits.Skip(saved.Count)) traits.AddWithIndent(new XElement("t", new XAttribute("id", id)));
    }

    /// <summary>
    /// The stomach gets what a new crew member starts with, which is exactly 100 food. The reserves get the most the game keeps.
    /// </summary>
    private void ApplyFood()
    {
        var food = _element.Element("props")?.Element("Food");
        Fill(food?.Element("belly"), protein: 15, carbs: 20, fat: 10, vitamins: 10);
        Fill(food?.Element("stored"), protein: 15, carbs: 10, fat: 16.6, vitamins: 40);

        static void Fill(XElement? store, double protein, double carbs, double fat, double vitamins)
        {
            if (store is null) return;
            foreach (var (nutrient, amount) in new[] { ("protein", protein), ("carbs", carbs), ("fat", fat), ("vitamins", vitamins) })
                if (store.Number(nutrient) < amount) store.SetAttributeValue(nutrient, amount.ToString("0.0", CultureInfo.InvariantCulture));
            store.SetAttributeValue("toxins", "0.0");
        }
    }

    private List<(XElement, string)> Conditions(Func<int, string?> nameOf) =>
        (_personality.Element("conditions")?.Elements("c") ?? [])
            .Select(c => (Element: c, Name: nameOf(c.Int("id")))).Where(c => c.Name is not null).Select(c => (c.Element, c.Name!)).ToList();

    private static void Remove(List<(XElement Element, string Name)> conditions)
    {
        foreach (var (condition, _) in conditions.Where(c => c.Element.Parent is not null)) condition.RemoveWithIndent();
    }

    private int Property(string name) => _element.Element("props")?.Element(name)?.Int("v") ?? 0;
}

internal static class CrewReader
{
    /// <summary>The game's skill numbers and the texts that name them, in the order its crew screen uses.</summary>
    private static readonly (int Skill, int Text)[] SkillNames =
    [
        (2, 1414), (4, 1416), (5, 1417), (3, 1415), (6, 1420), (16, 3851), (10, 1427),
        (14, 1423), (7, 1422), (8, 1424), (9, 1425), (22, 1413),
    ];

    /// <summary>Anyone flying a shuttle is saved with the craft instead of the ship.</summary>
    public static List<CrewMember> Read(XElement game, GameLibrary library) =>
        (from place in (game.Element("ships")?.Elements("ship") ?? []).Concat(game.Element("crafts")?.Elements("c") ?? [])
         from person in place.Element("characters")?.Elements("c") ?? []
         where (string?)person.Attribute("side") == "Player" && person.Element("pers")?.Element("skills") is not null
         select new CrewMember(person, PlaceName(place), library)).ToList();

    private static string PlaceName(XElement place) =>
        (string?)place.Attribute("sname") ?? (string?)place.Attribute("cname") ?? "Unnamed ship";

    public static List<Skill> ReadSkills(XElement personality, GameLibrary library)
    {
        var saved = personality.Element("skills")!.Elements("s").ToLookup(s => s.Int("sk"));
        return SkillNames.Where(s => saved.Contains(s.Skill))
            .Select(s => new Skill(library.Text(s.Text) ?? $"Skill {s.Skill}", saved[s.Skill].First())).ToList();
    }
}

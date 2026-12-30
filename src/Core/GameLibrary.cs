using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

public sealed record ItemInfo(int Id, string Name);

public sealed record TraitInfo(int Id, string Name, string Description);

/// <summary>Names and storage sizes, read from the player's own spacehaven.jar so they match their game version.</summary>
public sealed partial class GameLibrary
{
    private readonly Dictionary<int, string> _items = [];
    private readonly Dictionary<int, string> _devices = [];
    private readonly Dictionary<int, int> _capacities = [];
    private readonly Dictionary<int, string?> _partTypes = [];
    private readonly Dictionary<int, string> _injuries = [];
    private readonly Dictionary<int, string> _badMoods = [];
    private readonly Dictionary<GearSlot, IReadOnlyList<GearInfo>> _gear;
    private readonly IReadOnlyDictionary<int, string> _texts;

    /// <summary>Items that make sense to add to a general storage, sorted by name.</summary>
    public IReadOnlyList<ItemInfo> AddableItems { get; }

    /// <summary>Every personality trait a crew member can have, sorted by name.</summary>
    public IReadOnlyList<TraitInfo> Traits { get; }

    /// <summary>Every implant, sorted by name with the skill chips last.</summary>
    public IReadOnlyList<AugmentationInfo> Augmentations { get; }

    public GameLibrary(XElement haven, IReadOnlyDictionary<int, string> texts)
    {
        _texts = texts;
        var addable = new Dictionary<int, string>();

        foreach (var product in Section(haven, "Product"))
        {
            if (Name(product, texts) is not { } name) continue;
            var id = product.Int("eid");
            _items[id] = name;
            if ((string?)product.Attribute("type") == "Elementary" && product.Int("item") != 0)
                addable[id] = name;
        }

        foreach (var item in Section(haven, "Item"))
        {
            if (Name(item, texts) is not { } name || name == "Placeholder name") continue;
            var id = item.Int("mid");
            _items[id] = name;
            var isGear = item.Element("fabricateable") ?? item.Element("attachment") ?? item.Element("itemType");
            if (isGear is not null && item.Element("corpse") is null && item.Element("nonItem") is null)
                addable[id] = name;
        }

        // Gear that wears out turns into a copy of the item without a name of its own.
        foreach (var item in Section(haven, "Item"))
            if (item.Element("duplicate") is { } worn && _items.TryGetValue(worn.Int("refrenceItem"), out var original))
                _items[item.Int("mid")] = $"{original} ({((string?)worn.Attribute("quality") == "Poor" ? "badly worn" : "worn")})";

        _gear = Enum.GetValues<GearSlot>().ToDictionary(slot => slot, slot => GearFor(slot, haven));

        var elements = Section(haven, "Element").ToDictionary(e => e.Int("mid"));
        foreach (var (id, element) in elements)
        {
            if (Name(element.Element("objectInfo"), texts) is { } name) _devices[id] = name;

            _partTypes[id] = (string?)element.Element("data")?.Element("l")?.Attribute("type");

            // The storage definition usually sits on one of the parts a device is built from.
            var parts = element.Element("linked")?.Elements("l").Select(l => elements.GetValueOrDefault(l.Int("id"))) ?? [];
            var stores = parts.Prepend(element).Select(e => e?.Descendants("stores").FirstOrDefault()).FirstOrDefault(s => s is not null);
            if (stores is not null) _capacities[id] = stores.Int("capacity");
        }

        // A condition that takes health away and heals with time is an injury or illness; the rest are moods and states.
        foreach (var condition in Section(haven, "CharacterCondition"))
        {
            if (Name(condition, texts) is not { } name) continue;
            var effects = condition.Element("moodAffects")?.Elements("l").ToLookup(l => (string?)l.Attribute("type"), l => l.Int("change"));
            if (effects?.Contains("Health") == true && condition.Element("recoverability") is not null)
                _injuries[condition.Int("id")] = name;
            // Hunger, tiredness and the like come straight from the person's needs, so the game puts those right back.
            else if (effects?["Mood"].Sum() < 0 && condition.Descendants().All(d => (string?)d.Attribute("type") != "MoodLevel"))
                _badMoods[condition.Int("id")] = name;
        }

        Traits = Section(haven, "CharacterTrait")
            .Where(t => Name(t, texts) is not null)
            .Select(t => new TraitInfo(t.Int("id"), Name(t, texts)!, Text(t.Element("desc")?.Int("tid") ?? 0) ?? ""))
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Augmentations = Section(haven, "Augmentation")
            .Where(a => a.Element("subItems") is null && Name(a, texts) is not null) // That one only groups the skill chips.
            .Select(a => new AugmentationInfo(a.Int("id"), Name(a, texts)!, EffectOf(a), Text(a.Element("desc")?.Int("tid") ?? 0) ?? "", a.Element("skillBoosts") is not null))
            .OrderBy(a => a.IsSkillChip).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        AddableItems = addable.Select(p => new ItemInfo(p.Key, p.Value)).OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static GameLibrary Load(string jarPath)
    {
        using var jar = ZipFile.OpenRead(jarPath);
        XElement haven;
        using (var stream = Entry(jar, "library/haven").Open()) haven = XElement.Load(stream);
        using var reader = new StreamReader(Entry(jar, "library/texts").Open());
        return new GameLibrary(haven, ParseTexts(reader.ReadToEnd()));
    }

    /// <summary>The game's text file contains raw ampersands, so an XML parser rejects it.</summary>
    public static Dictionary<int, string> ParseTexts(string raw)
    {
        var texts = new Dictionary<int, string>();
        foreach (Match entry in TextEntry().Matches(raw))
            if (EnglishText().Match(entry.Groups[2].Value) is { Success: true } english)
                texts[int.Parse(entry.Groups[1].Value, CultureInfo.InvariantCulture)] = WebUtility.HtmlDecode(english.Groups[1].Value).Trim();
        return texts;
    }

    public string ItemName(int id) => _items.GetValueOrDefault(id) ?? $"Unknown item {id}";

    public string? Text(int id) => _texts.GetValueOrDefault(id);

    /// <summary>The name of an injury or illness, or null for any other condition.</summary>
    public string? InjuryName(int conditionId) => _injuries.GetValueOrDefault(conditionId);

    /// <summary>The name of something that lowers a crew member's mood for a while, or null for any other condition.</summary>
    public string? BadMoodName(int conditionId) => _badMoods.GetValueOrDefault(conditionId);

    /// <summary>What the game's own loadout screen offers for a slot, sorted by name.</summary>
    public IReadOnlyList<GearInfo> Gear(GearSlot slot) => _gear[slot];

    public string? DeviceName(int id) => _devices.GetValueOrDefault(id);

    /// <summary>The game's own category for a single-part element, such as Hull, Wall, Floor or Object.</summary>
    public string? PartType(int deviceId) => _partTypes.GetValueOrDefault(deviceId);

    public int? Capacity(int deviceId) => _capacities.TryGetValue(deviceId, out var capacity) ? capacity : null;

    private IReadOnlyList<GearInfo> GearFor(GearSlot slot, XElement haven) =>
        Section(haven, "Item").Where(i => _items.ContainsKey(i.Int("mid")) && Fits(i, slot))
            .Select(i => new GearInfo(i.Int("mid"), _items[i.Int("mid")], i.Element("weapon")?.Int("weaponSkillLevel") ?? 0))
            .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();

    private static bool Fits(XElement item, GearSlot slot)
    {
        var isPocketItem = item.Element("backPackItem") is null && (string?)item.Element("itemType")?.Attribute("type") is "Bandage" or "Medicine" or "Drug" or "Explosive";
        var isMade = item.Element("fabricateable") is not null;
        var isWeapon = isMade && item.Element("weapon") is not null;
        var isOneHanded = (string?)item.Attribute("handness") == "SingleHand";
        return slot switch
        {
            GearSlot.Primary => isWeapon && item.Element("backPackItem") is not null,
            GearSlot.Secondary => isPocketItem || (isWeapon && isOneHanded && item.Element("backPackItem") is null),
            GearSlot.Armor => isMade && item.Element("armor") is not null,
            _ => isPocketItem || (isMade && (string?)item.Element("itemType")?.Attribute("type") == "OxygenContainer"),
        };
    }

    private static string EffectOf(XElement augmentation)
    {
        var effects = new List<string>();
        foreach (var change in augmentation.Elements().Where(e => e.Name == "rateAffects" || e.Name == "moodAffects").Elements("l"))
            effects.Add((string?)change.Attribute("type") switch
            {
                "Accuracy" => $"Accuracy {change.Int("change"):+0;-0}%",
                "WorkSpeed" => $"Working speed {change.Int("change"):+0;-0}%",
                "LearningRate" => $"Learning {change.Int("change"):+0;-0}%",
                "RecoverRate" => $"Recovery {change.Int("change"):+0;-0}%",
                "AccidentRate" => $"Accidents {change.Int("change"):+0;-0}%",
                "Rest" => $"Energy {change.Int("change"):+0;-0}",
                var other => $"{other} {change.Int("change"):+0;-0}",
            });
        foreach (var ability in augmentation.Element("abilities")?.Elements("l") ?? [])
            if ((string?)ability.Attribute("ability") == "CarryAbility") effects.Add($"Carry capacity {ability.Int("change"):+0;-0}");
        if (augmentation.Element("oxygen") is { } oxygen) effects.Add($"Uses {oxygen.Number("consumtion"):0%} of the usual oxygen");
        if (augmentation.Element("immunities") is not null) effects.Add("Immune to bad food");
        if (augmentation.Element("skillBoosts") is not null) effects.Add("Can train this skill one level higher");
        return string.Join(", ", effects);
    }

    private static ZipArchiveEntry Entry(ZipArchive jar, string name) =>
        jar.GetEntry(name) ?? throw new InvalidDataException($"{name} is missing from spacehaven.jar.");

    private static IEnumerable<XElement> Section(XElement haven, string name) => haven.Element(name)?.Elements() ?? [];

    private static string? Name(XElement? owner, IReadOnlyDictionary<int, string> texts) =>
        owner?.Element("name") is { } name ? texts.GetValueOrDefault(name.Int("tid")) : null;

    [GeneratedRegex("""<t id="(\d+)"[^>]*>(.*?)</t>""", RegexOptions.Singleline)]
    private static partial Regex TextEntry();

    [GeneratedRegex("<EN>(.*?)</EN>", RegexOptions.Singleline)]
    private static partial Regex EnglishText();
}

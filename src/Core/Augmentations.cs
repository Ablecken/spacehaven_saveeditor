using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <param name="Effect">What it changes, in numbers.</param>
/// <param name="IsSkillChip">One of the chips that raise a single skill. The game only offers those in the second slot.</param>
public sealed record AugmentationInfo(int Id, string Name, string Effect, string Description, bool IsSkillChip);

/// <summary>A crew member's implants.</summary>
public sealed class Augmentations
{
    private readonly XElement _person;
    private readonly int[] _saved;
    private readonly (int?, int?) _savedSlots;
    private int? _first;
    private int? _second;

    internal Augmentations(XElement person, GameLibrary library)
    {
        _person = person;
        // What is chosen for surgery is saved apart from what is really in there.
        _saved = person.Element("aug")?.Element("installed")?.Elements("d").Select(d => d.Int("id")).Where(id => id != 0).ToArray() ?? [];
        var slots = _saved.OrderBy(id => library.Augmentations.Any(a => a.Id == id && a.IsSkillChip)).Take(2).ToArray();
        _first = slots.Length > 0 ? slots[0] : null;
        _second = slots.Length > 1 ? slots[1] : null;
        // A lone skill chip belongs in the slot that offers it.
        if (_second is null && library.Augmentations.Any(a => a.Id == _first && a.IsSkillChip)) (_first, _second) = (null, _first);
        _savedSlots = (_first, _second);
    }

    /// <summary>Choosing what the other slot has moves it here.</summary>
    public int? First
    {
        get => _first;
        set
        {
            _first = value;
            if (value is not null && _second == value) _second = null;
        }
    }

    /// <inheritdoc cref="First"/>
    public int? Second
    {
        get => _second;
        set
        {
            _second = value;
            if (value is not null && _first == value) _first = null;
        }
    }

    public bool IsChanged => (_first, _second) != _savedSlots;

    internal void Apply()
    {
        if (!IsChanged) return;
        var aug = _person.Element("aug");
        if (aug is null) _person.AddWithIndent(aug = new XElement("aug"));

        // The game books surgery for anyone whose implants differ from the chosen ones, so both have to say the same.
        aug.SetAttributeValue("primary", _first ?? 0);
        aug.SetAttributeValue("secondary", _second ?? 0);
        aug.Element("installed")?.RemoveWithIndent();
        var installed = new[] { _first, _second }.OfType<int>().Select(id => new XElement("d", new XAttribute("id", id))).ToList();
        if (installed.Count > 0) aug.AddWithIndent(new XElement("installed", installed));
    }
}

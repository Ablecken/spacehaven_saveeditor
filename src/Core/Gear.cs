using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

public enum GearSlot { Primary, Secondary, Armor, Pocket1, Pocket2, Pocket3 }

/// <param name="WeaponsSkill">The Weapons level someone needs to pick this up in the game, or 0.</param>
public sealed record GearInfo(int Id, string Name, int WeaponsSkill);

/// <summary>What a crew member has in one of their inventory slots.</summary>
public sealed class Gear
{
    /// <summary>What the game calls each slot in the inventory and in the loadout, in the order of <see cref="GearSlot"/>.</summary>
    private static readonly (string Item, string Loadout)[] Names =
        [("b", "primary"), ("s", "secondary"), ("armor", "armor"), ("p", "pocket1"), ("p2", "pocket2"), ("p3", "pocket3")];

    private readonly XElement _person;
    private readonly int? _savedId;

    internal Gear(GearSlot slot, XElement person)
    {
        Slot = slot;
        _person = person;
        ItemId = _savedId = Element?.Int("id") is { } id and not 0 ? id : null;
    }

    public GearSlot Slot { get; }

    /// <summary>Null when the slot is empty. A new item is in perfect condition, and takes the place of the old one.</summary>
    public int? ItemId { get; set; }

    public bool IsChanged => ItemId != _savedId;

    private XElement? Element => _person.Element("inv")?.Element(Names[(int)Slot].Item);

    internal void Apply()
    {
        if (!IsChanged) return;
        Element?.RemoveWithIndent();
        if (ItemId is { } id)
        {
            var inventory = _person.Element("inv");
            if (inventory is null) _person.AddWithIndent(inventory = new XElement("inv"));
            // The game gives the item an id of its own when it loads one that has 0.
            inventory.AddWithIndent(new XElement(Names[(int)Slot].Item,
                new XAttribute("eid", id), new XAttribute("x", "0.0"), new XAttribute("y", "0.0"),
                new XAttribute("id", id), new XAttribute("grndTime", 0), new XAttribute("itid", 0)));
        }
        // Otherwise they would go and swap it for what they are supposed to carry.
        _person.Element("loadout")?.SetAttributeValue(Names[(int)Slot].Loadout, ItemId ?? 0);
    }
}

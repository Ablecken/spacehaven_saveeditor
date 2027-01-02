using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>Makes people out of the ones that are already there.</summary>
internal static class NewCrew
{
    /// <summary>The body, the head and the set their clothes come from. The game picks all of them for someone who has none.</summary>
    private static readonly string[] Looks = ["bb", "bs", "bh", "bp", "orgColor", "colorSet"];

    /// <summary>What makes someone who they are. Everything else is about what they were doing, and would be wrong for someone else.</summary>
    private static readonly string[] KeptAttributes =
        ["cid", "side", "leftH", "fac", "name", "lname", .. Looks];

    private static readonly string[] KeptElements = ["pers", "colors", "inv", "loadout", "aug"];

    /// <summary>Their wounds and moods, their friends and how they have been feeling. The game starts these again for someone who has none.</summary>
    private static readonly string[] PastElements = ["conditions", "sociality", "needs", "memory"];

    /// <summary>Being told to stay in bed, or to do something else than the schedule says for a while.</summary>
    private static readonly string[] PastAttributes = ["fmpm", "ovt", "ovth"];

    /// <summary>The first names suit anyone, because the game picks the body when it loads the save.</summary>
    private static readonly string[] FirstNames =
    [
        "Alex", "Ari", "Ash", "Avery", "Billie", "Blake", "Casey", "Charlie", "Corey", "Dakota", "Drew", "Eden", "Ellis", "Frankie", "Harley", "Jamie",
        "Jess", "Jordan", "Kai", "Kelly", "Kim", "Lee", "Max", "Morgan", "Pat", "Quinn", "Remy", "Riley", "Robin", "Rowan", "Sam", "Sasha", "Sky", "Terry", "Val",
    ];

    private static readonly string[] LastNames =
    [
        "Adler", "Barlow", "Castillo", "Dunn", "Eriksen", "Falk", "Grant", "Holt", "Ivanov", "Jarvis", "Kowalski", "Lund", "Mercer", "Novak", "Okafor",
        "Price", "Quill", "Reyes", "Sato", "Tanaka", "Usman", "Vance", "Webb", "Yates", "Zhang",
    ];

    /// <summary>A copy of someone, fit and well and with nothing to do yet. It isn't part of the save.</summary>
    public static XElement Copy(XElement person, int id, XElement ship, (int X, int Y) spot)
    {
        var copy = new XElement(person);
        copy.Attributes().Where(a => !KeptAttributes.Contains(a.Name.LocalName)).Remove();
        copy.SetAttributeValue("entId", id);
        copy.SetAttributeValue("task", "Walk");
        copy.SetAttributeValue("dir", "D1");
        copy.SetAttributeValue("x", $"{spot.X}.0");
        copy.SetAttributeValue("y", $"{spot.Y}.0");

        foreach (var other in copy.Elements().Where(e => !KeptElements.Contains(e.Name.LocalName)).ToList()) other.RemoveWithIndent();
        var personality = copy.Element("pers")!;
        personality.Attributes().Where(a => PastAttributes.Contains(a.Name.LocalName)).Remove();
        foreach (var past in personality.Elements().Where(e => PastElements.Contains(e.Name.LocalName)).ToList()) past.RemoveWithIndent();
        // The game can do without the rest, but it crashes when this isn't there at all.
        personality.AddWithIndent(new XElement("sociality", new XElement("relationships")));

        // The game gives an item an id of its own when it loads one that has 0.
        foreach (var item in copy.Elements("inv").Elements())
        {
            item.SetAttributeValue("itid", 0);
            item.SetAttributeValue("a", null);
        }

        copy.AddWithIndent(new XElement("ai",
            new XAttribute("bts", 100), new XAttribute("suitOn", 0), new XAttribute("bstx", -1), new XAttribute("bsty", -1),
            new XAttribute("bstsh", 0), new XAttribute("hsid", ship.Int("sid"))));
        return copy;
    }

    public static void RemoveLooks(XElement person)
    {
        person.Attributes().Where(a => Looks.Contains(a.Name.LocalName)).Remove();
        person.Element("colors")?.RemoveWithIndent();
    }

    /// <summary>Free to do what the player says, unlike a prisoner or a refugee.</summary>
    public static bool IsFree(XElement person) => person.Int("dead") != 1 && person.Element("ai")?.Int("prf") is null or 0;

    /// <summary>The square someone stands on, or gets up to when they sit or sleep.</summary>
    /// <returns>Null when they aren't on board one of the player's ships.</returns>
    public static (int X, int Y)? SpotOf(XElement person, XElement place)
    {
        if (place.Name != "ship" || (string?)place.Element("settings")?.Attribute("owner") != "Player") return null;
        if (new[] { "dead", "is", "eh", "otsde", "outside", "docking", "ibst", "bci" }.Any(state => person.Int(state) == 1)) return null;

        var task = (string?)person.Attribute("task") ?? "";
        var isOnFurniture = task.StartsWith("Sit") || task is "BedSleep" or "MedicalSleep";
        return isOnFurniture && person.Attribute("insx") is not null && person.Attribute("insy") is not null
            ? (person.Int("insx"), person.Int("insy"))
            : ((int)Math.Round(person.Number("x")), (int)Math.Round(person.Number("y")));
    }

    public static (string First, string Last) PickName(IEnumerable<string> takenFirstNames)
    {
        var free = FirstNames.Except(takenFirstNames).ToArray();
        return (Random.Shared.GetItems(free.Length > 0 ? free : FirstNames, 1)[0], Random.Shared.GetItems(LastNames, 1)[0]);
    }
}

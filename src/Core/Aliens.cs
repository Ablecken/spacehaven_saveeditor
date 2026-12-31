using System.Globalization;
using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>What is alive, or about to be, on one of the player's ships.</summary>
/// <param name="Summary">A short count, such as "2 parasites, 1 corpse about to hatch".</param>
/// <param name="Details">A line for each thing worth explaining.</param>
public sealed record AlienReport(string Ship, string Summary, IReadOnlyList<string> Details);

internal static class AlienReader
{
    /// <summary>The game counts a parasite's sleep in seconds at normal speed, and a day takes 1440 of them.</summary>
    private const double SecondsPerDay = 1440;

    /// <returns>Null when there are no aliens on the ship.</returns>
    public static AlienReport? Read(ParasiteFinder parasites, GameLibrary library)
    {
        var ship = parasites.Place;
        var counts = new List<string>();
        var details = new List<string>();

        void Add(int count, string one, string many)
        {
            if (count > 0) counts.Add($"{count} {(count == 1 ? one : many)}");
        }

        // The game's own screens don't show these at all once the message about them is gone.
        Add(parasites.Loose.Count, "parasite", "parasites");
        details.AddRange(parasites.Loose.Select(Describe));

        Add(parasites.InBodies.Count, "corpse with a parasite in it", "corpses with a parasite in them");
        details.AddRange(parasites.InBodies.Select(p => $"The corpse of {NameOf(p.Parent!.Parent!, library)} has a parasite in it, which hatches unless the room is colder than 8 °C."));

        Add(parasites.Infections.Count, "person with a spore infection", "people with a spore infection");
        details.AddRange(parasites.Infections.Select(i => $"{PersonName.Of(ParasiteFinder.PersonWith(i)) ?? "Someone"} has a spore infection, which can spread to anyone nearby when it bursts."));

        Add(ship.Elements("e").Count(e => library.IsAlienCore(e.Int("m"))), "evolving core", "evolving cores");
        Add(ship.Elements("mcaves").Elements("cave").Count(c => (string?)c.Attribute("done") != "true"), "alien cave", "alien caves");

        var monsters = ship.Elements("monsters").Elements("m").Where(m => (string?)m.Attribute("dead") != "1")
            .Select(m => library.MonsterName(m.Int("cid"))).OfType<string>();
        foreach (var group in monsters.GroupBy(name => name).OrderBy(g => g.Key))
            Add(group.Count(), group.Key, group.Key + "s");

        if (counts.Count == 0) return null;
        return new AlienReport((string?)ship.Attribute("sname") ?? (string?)ship.Attribute("cname") ?? "Unnamed ship", string.Join(", ", counts), details);
    }

    private static string Describe(XElement parasite)
    {
        if (parasite.Int("attachedTo") != 0) return "A parasite is on someone's face right now.";
        var sleep = parasite.Int("sleepTime");
        if (sleep <= 0) return "A parasite is awake and looking for someone who is asleep.";
        var days = Math.Max(0.1, sleep / SecondsPerDay).ToString("0.#", CultureInfo.InvariantCulture);
        return $"A parasite is hiding and wakes up in about {days} {(days == "1" ? "day" : "days")}.";
    }

    private static string NameOf(XElement body, GameLibrary library)
    {
        if (PersonName.Of(body) is { } name) return name;
        return library.MonsterName(body.Int("cid")) is { } monster ? $"a {monster}" : "someone";
    }
}

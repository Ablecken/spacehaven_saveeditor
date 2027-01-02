using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>
/// Every parasite on one of the player's ships, bases or shuttles, whatever stage it is in. Anywhere else, only what is wrong
/// with the player's own crew there.
/// </summary>
internal sealed class ParasiteFinder
{
    /// <summary>The conditions of someone with a parasite on their face, and of someone who will burst into spores.</summary>
    private const int OnFace = 4079, Spores = 3118;

    public ParasiteFinder(XElement place)
    {
        Place = place;
        IsPlayers = (string?)(place.Element("settings")?.Attribute("owner") ?? place.Attribute("side")) == "Player";
        var people = place.Elements("characters").Elements("c").Where(c => IsPlayers || (string?)c.Attribute("side") == "Player").ToList();
        var ids = people.Select(p => p.Int("entId")).ToHashSet();
        Loose = place.Elements("parasites").Elements("p")
            .Where(p => (string?)p.Attribute("done") != "true" && (IsPlayers || ids.Contains(p.Int("attachedTo")))).ToList();
        // The game keeps the parasite inside the body until it hatches, and an empty cdata after that.
        InBodies = !IsPlayers ? [] : place.Descendants("cdata").Elements("parasite").ToList();
        Infections = ConditionsOf(people, Spores);
        OnFaces = ConditionsOf(people, OnFace);
    }

    public XElement Place { get; }

    /// <summary>Whether the ship, base or shuttle is the player's.</summary>
    public bool IsPlayers { get; }

    public IReadOnlyList<XElement> Loose { get; }
    public IReadOnlyList<XElement> InBodies { get; }

    /// <summary>The spore infection of each person who has one. The game keeps it hidden until a scan.</summary>
    public IReadOnlyList<XElement> Infections { get; }

    /// <summary>What a parasite on someone's face does to them. The parasite itself is one of the loose ones.</summary>
    public IReadOnlyList<XElement> OnFaces { get; }

    public static XElement PersonWith(XElement condition) => condition.Ancestors("c").First(c => c.Element("pers") is not null);

    private static List<XElement> ConditionsOf(IEnumerable<XElement> people, int id) =>
        people.Elements("pers").Elements("conditions").Elements("c").Where(c => c.Int("id") == id).ToList();
}

/// <summary>Takes every parasite off the player's ships, bases, shuttles and crew.</summary>
public sealed class ParasiteRemoval
{
    private readonly IReadOnlyList<ParasiteFinder> _places;

    internal ParasiteRemoval(IReadOnlyList<ParasiteFinder> places)
    {
        _places = places;
        Loose = places.Sum(p => p.Loose.Count);
        InBodies = places.Sum(p => p.InBodies.Count);
        Infected = places.SelectMany(p => p.Infections).Select(i => PersonName.Of(ParasiteFinder.PersonWith(i)) ?? "Someone").ToList();
    }

    /// <summary>How many are hiding, awake or on someone's face.</summary>
    public int Loose { get; }

    /// <summary>How many are still inside a corpse.</summary>
    public int InBodies { get; }

    /// <summary>The people with a spore infection.</summary>
    public IReadOnlyList<string> Infected { get; }

    public bool HasAny => _places.Any(p => p.Loose.Count + p.InBodies.Count + p.Infections.Count + p.OnFaces.Count > 0);

    public bool IsOn { get; set; }
    public bool IsChanged => IsOn && HasAny;

    internal void Apply()
    {
        foreach (var place in _places)
        {
            // Clearing someone's bad moods may already have taken out their infection.
            foreach (var found in place.Loose.Concat(place.InBodies).Concat(place.Infections).Concat(place.OnFaces).Where(e => e.Parent is not null))
                found.RemoveWithIndent();
            foreach (var list in place.Place.Elements("parasites").Where(l => !l.HasElements).ToList()) list.RemoveWithIndent();
        }
    }
}

internal static class PersonName
{
    public static string? Of(XElement person)
    {
        var name = $"{(string?)person.Attribute("name")} {(string?)person.Attribute("lname")}".Trim();
        return name.Length > 0 ? name : null;
    }
}

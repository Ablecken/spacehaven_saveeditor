using CommunityToolkit.Mvvm.ComponentModel;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

/// <summary>The part of the Crew tab that is about everyone at once.</summary>
public sealed class ParasitesViewModel(ParasiteRemoval removal, Action edited) : ObservableObject
{
    public bool HasAny => removal.HasAny;
    public bool IsChanged => removal.IsChanged;
    public string Found { get; } = Describe(removal);

    public bool IsOn
    {
        get => removal.IsOn;
        set
        {
            if (value == removal.IsOn) return;
            removal.IsOn = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsChanged));
            edited();
        }
    }

    private static string Describe(ParasiteRemoval removal)
    {
        if (!removal.HasAny) return "None on your ships or in your crew.";
        var found = new List<string>();
        if (removal.Loose > 0) found.Add($"{removal.Loose} loose or hiding");
        if (removal.InBodies > 0) found.Add($"{removal.InBodies} not hatched yet, in {(removal.InBodies == 1 ? "a corpse" : "corpses")}");
        if (removal.Infected.Count > 0) found.Add($"Spore infection: {string.Join(", ", removal.Infected)}");
        // Someone can be left with the effect of a parasite that is already gone.
        return found.Count > 0 ? string.Join("\n", found) : "Someone is still paralyzed by one.";
    }
}

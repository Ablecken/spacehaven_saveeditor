using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

public sealed partial class CrewViewModel : ObservableObject
{
    private readonly GameLibrary _library;
    private readonly Action _edited;

    public CrewViewModel(CrewMember member, GameLibrary library, Action edited)
    {
        Member = member;
        _library = library;
        _edited = edited;
        Attributes = member.Attributes.Select(a => new RatingViewModel(a, OnEdited)).ToList();
        Skills = member.Skills.Select(s => new SkillViewModel(s, OnEdited)).ToList();

        Gear = member.Gear.Select(g => new GearViewModel(g, library, OnEdited)).ToList();
        FirstAugmentation = new AugmentationViewModel("First", member.Augmentations.First, library.Augmentations.Where(a => !a.IsSkillChip), id => SetAugmentation(() => member.Augmentations.First = id));
        SecondAugmentation = new AugmentationViewModel("Second", member.Augmentations.Second, library.Augmentations, id => SetAugmentation(() => member.Augmentations.Second = id));
        ShowTraits();
    }

    public CrewMember Member { get; }
    public string ShipName => IsNew ? $"New on {Member.ShipName}" : Member.IsAway ? $"Away mission on {Member.ShipName}" : Member.ShipName;
    public bool IsNew => Member.IsNew;
    public string KeepLooksText => $"Look just like {Member.LooksFrom}";
    public bool CanBeCopied => Member.CanBeCopied;
    public string FullName => Member.FullName;
    public bool IsChanged => Member.IsChanged;
    public IReadOnlyList<RatingViewModel> Attributes { get; }
    public IReadOnlyList<SkillViewModel> Skills { get; }
    public IReadOnlyList<GearViewModel> Gear { get; }
    public AugmentationViewModel FirstAugmentation { get; }
    public AugmentationViewModel SecondAugmentation { get; }
    public ObservableCollection<TraitInfo> Traits { get; } = [];
    public ObservableCollection<TraitInfo> OtherTraits { get; } = [];
    public bool TraitsAreChanged => Member.TraitsAreChanged;
    public bool HasInjuries => Member.Injuries.Any();
    public bool HasBadMoods => Member.BadMoods.Any();
    public string BadMoods => HasBadMoods ? string.Join(", ", Member.BadMoods.GroupBy(m => m).Select(m => m.Count() > 1 ? $"{m.Key} x{m.Count()}" : m.Key)) : "None right now.";

    public string Condition => !Member.HasCondition
        ? "Fit and well. The game hasn't loaded them yet."
        : $"Health {Member.Health} and rest {Member.Rest} when the game last saved. " + (HasInjuries ? $"Has: {string.Join(", ", Member.Injuries)}." : "No injuries or illnesses.");

    public string FirstName
    {
        get => Member.FirstName;
        set
        {
            // The game shows people by first name, so it can't be empty.
            if (string.IsNullOrWhiteSpace(value) || value == Member.FirstName) return;
            Member.FirstName = value;
            OnEdited();
        }
    }

    public string LastName
    {
        get => Member.LastName;
        set
        {
            if (value is null || value == Member.LastName) return;
            Member.LastName = value;
            OnEdited();
        }
    }

    /// <summary>Always empty: picking a trait adds it and leaves the box ready for the next one.</summary>
    public TraitInfo? TraitToAdd
    {
        get => null;
        set
        {
            if (value is null) return;
            Member.AddTrait(value.Id);
            OnEdited();
            // The box is still busy with the click, so its list can't change yet.
            Dispatcher.UIThread.Post(ShowTraits);
        }
    }

    [RelayCommand]
    private void RemoveTrait(TraitInfo trait)
    {
        Member.RemoveTrait(trait.Id);
        ShowTraits();
        OnEdited();
    }

    private void ShowTraits()
    {
        Traits.Clear();
        OtherTraits.Clear();
        // A modded trait still has to show up as itself, or it would look like there is none.
        foreach (var id in Member.Traits) Traits.Add(_library.Traits.FirstOrDefault(t => t.Id == id) ?? new TraitInfo(id, $"Unknown trait {id}", ""));
        foreach (var trait in _library.Traits.Where(t => !Member.Traits.Contains(t.Id))) OtherTraits.Add(trait);
        OnPropertyChanged(nameof(TraitToAdd));
    }

    /// <summary>Someone can't have the same implant twice, so changing one can empty the other.</summary>
    private void SetAugmentation(Action set)
    {
        set();
        FirstAugmentation.Show(Member.Augmentations.First);
        SecondAugmentation.Show(Member.Augmentations.Second);
        OnEdited();
    }

    public bool HealInjuries
    {
        get => Member.HealInjuries;
        set
        {
            if (value == Member.HealInjuries) return;
            Member.HealInjuries = value;
            OnEdited();
        }
    }

    public bool RestFully
    {
        get => Member.RestFully;
        set
        {
            if (value == Member.RestFully) return;
            Member.RestFully = value;
            OnEdited();
        }
    }

    public bool ClearBadMoods
    {
        get => Member.ClearBadMoods;
        set
        {
            if (value == Member.ClearBadMoods) return;
            Member.ClearBadMoods = value;
            OnEdited();
        }
    }

    public bool FillFood
    {
        get => Member.FillFood;
        set
        {
            if (value == Member.FillFood) return;
            Member.FillFood = value;
            OnEdited();
        }
    }

    public bool KeepLooks
    {
        get => Member.KeepLooks;
        set
        {
            if (value == Member.KeepLooks) return;
            Member.KeepLooks = value;
            OnEdited();
        }
    }

    [RelayCommand]
    private void MaxSkills()
    {
        foreach (var skill in Skills) skill.Level = skill.Skill.Level.Maximum;
    }

    private void OnEdited()
    {
        OnPropertyChanged(nameof(FullName));
        OnPropertyChanged(nameof(TraitsAreChanged));
        OnPropertyChanged(nameof(IsChanged));
        _edited();
    }
}

public sealed class AugmentationViewModel : ObservableObject
{
    private static readonly AugmentationInfo None = new(0, "None", "", "", false);

    private readonly int? _saved;
    private readonly Action<int?> _set;
    private AugmentationInfo _selected;

    public AugmentationViewModel(string name, int? saved, IEnumerable<AugmentationInfo> choices, Action<int?> set)
    {
        (Name, _saved, _set) = (name, saved, set);
        Choices = [None, .. choices];
        if (saved is { } id && Choices.All(c => c.Id != id)) Choices.Add(new AugmentationInfo(id, $"Unknown augmentation {id}", "", "", false));
        _selected = Choices.First(c => c.Id == (saved ?? None.Id));
    }

    public string Name { get; }
    public List<AugmentationInfo> Choices { get; }
    public bool IsChanged => _selected.Id != (_saved ?? None.Id);

    public AugmentationInfo? Selected
    {
        get => _selected;
        set
        {
            if (value is null || value == _selected) return;
            _set(value == None ? null : value.Id);
        }
    }

    public void Show(int? id)
    {
        _selected = Choices.First(c => c.Id == (id ?? None.Id));
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(IsChanged));
    }
}

public sealed class GearViewModel : ObservableObject
{
    private static readonly GearInfo Empty = new(0, "Empty", 0);

    private readonly Gear _gear;
    private readonly Action _edited;

    public GearViewModel(Gear gear, GameLibrary library, Action edited)
    {
        (_gear, _edited) = (gear, edited);
        Choices = [Empty, .. library.Gear(gear.Slot)];
        // Worn gear, and things the game puts in a slot but doesn't offer for it.
        if (gear.ItemId is { } id && Choices.All(c => c.Id != id)) Choices.Insert(1, new GearInfo(id, library.ItemName(id), 0));
    }

    public string Name => _gear.Slot switch
    {
        GearSlot.Primary => "Primary weapon",
        GearSlot.Secondary => "Secondary",
        GearSlot.Armor => "Armor",
        GearSlot.Pocket1 => "Pocket 1",
        GearSlot.Pocket2 => "Pocket 2",
        _ => "Pocket 3",
    };

    public List<GearInfo> Choices { get; }
    public bool IsChanged => _gear.IsChanged;

    public GearInfo? Selected
    {
        get => Choices.First(c => c.Id == (_gear.ItemId ?? Empty.Id));
        set
        {
            if (value is null || value == Selected) return;
            _gear.ItemId = value == Empty ? null : value.Id;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsChanged));
            _edited();
        }
    }
}

public sealed class RatingViewModel(Rating rating, Action edited) : ObservableObject
{
    public string Name => rating.Name;
    public decimal Minimum => rating.Minimum;
    public decimal Maximum => rating.Maximum;
    public bool IsChanged => rating.IsChanged;

    public decimal? Value
    {
        get => rating.Value;
        set
        {
            // The box is briefly empty while someone retypes a number.
            if (value is not { } number || (int)number == rating.Value) return;
            rating.Value = (int)Math.Clamp(number, Minimum, Maximum);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsChanged));
            edited();
        }
    }
}

public sealed class SkillViewModel(Skill skill, Action edited) : ObservableObject
{
    public Skill Skill => skill;
    public string Name => skill.Name;
    public string? Bonus => skill.BonusLevels > 0 ? $"+{skill.BonusLevels} bonus" : null;
    public bool IsChanged => skill.IsChanged;

    public decimal? Level
    {
        get => skill.Level.Value;
        set => Set(value, skill.Level, skill.SetLevel);
    }

    public decimal? Limit
    {
        get => skill.Limit.Value;
        set => Set(value, skill.Limit, skill.SetLimit);
    }

    private void Set(decimal? value, Rating rating, Action<int> set)
    {
        if (value is not { } number || (int)number == rating.Value) return;
        set((int)Math.Clamp(number, rating.Minimum, rating.Maximum));
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(Limit));
        OnPropertyChanged(nameof(IsChanged));
        edited();
    }
}

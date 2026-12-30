using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

/// <summary>The Build tab: the sandbox switch, and the buildable area of each of the player's ships and bases.</summary>
public sealed partial class BuildViewModel : ObservableObject
{
    private readonly SandboxSwitch? _sandbox;
    private readonly Action _edited;

    public BuildViewModel(SaveFile save, int? shipId, Action edited)
    {
        _sandbox = save.Sandbox;
        _edited = edited;
        Ships = save.Ships.Where(s => s.Area is not null).ToList();
        SelectedShip = Ships.FirstOrDefault(s => s.Id == shipId) ?? Ships.FirstOrDefault();
    }

    public IReadOnlyList<Ship> Ships { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Sizes), nameof(SizeHint), nameof(AreaSize), nameof(IsAreaChanged), nameof(Legend), nameof(HasLegend))]
    public partial Ship? SelectedShip { get; set; }

    public bool HasShips => Ships.Count > 0;

    public string SizeHint => SelectedShip?.Area switch
    {
        null => "None of the ships or bases in this save are yours.",
        { IsBase: true } area => $"In squares of 28 by 28 tiles, {area.LongestSide} x {area.LongestSide} at most. The new part is empty space at the top right and top left of the map, "
            + "without any rock, and you can build hull out into it. If something is in the way, play on until it has drifted off. The area can't be made smaller again.",
        { } area => $"In squares of 28 by 28 tiles. {area.LongestSide} x {area.LongestSide} is the biggest the game can handle. The area grows to the top right and top left of the map, and can't be made smaller here.",
    };

    public bool HasSandbox => _sandbox is not null;
    public bool IsSandboxChanged => _sandbox is { IsChanged: true };
    public bool IsAreaChanged => SelectedShip?.Area is { IsChanged: true };
    public AreaSize? AreaSize => SelectedShip?.Area?.Size;

    public IReadOnlyList<AreaChoice> Sizes => SelectedShip?.Area is { } area
        ? area.Options().Select(o => new AreaChoice(o, area, OnAreaEdited)).ToList()
        : [];

    public bool IsSandboxOn
    {
        get => _sandbox is { IsOn: true };
        set
        {
            if (_sandbox is null || value == _sandbox.IsOn) return;
            _sandbox.IsOn = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSandboxChanged));
            _edited();
        }
    }

    /// <summary>What the colors on the map of an asteroid base mean, only for what is there.</summary>
    public IReadOnlyList<LegendEntry> Legend => SelectedShip?.Ground.Values.GroupBy(g => (g.Kind, g.Name)).OrderBy(g => g.Key.Kind)
        .Select(g => new LegendEntry(ShipMap.GroundBrushes[g.Key.Kind], GroundText.Describe(g.Key.Kind, g.Key.Name), g.Count())).ToList() ?? [];

    public bool HasLegend => Legend.Count > 0;

    private void OnAreaEdited()
    {
        OnPropertyChanged(nameof(AreaSize));
        OnPropertyChanged(nameof(IsAreaChanged));
        _edited();
    }
}

public sealed record LegendEntry(IBrush Color, string Text, int Squares);

internal static class GroundText
{
    public static string Describe(GroundKind kind, string name) => kind switch
    {
        GroundKind.Open => $"{name}, you can build here",
        GroundKind.Rock => $"{name}, drill it out first",
        GroundKind.Salvage => $"{name}, take it apart first",
        GroundKind.Unclaimed => $"{name}, claim it first",
        GroundKind.Blocked => $"{name} by the edge of the area or something next to it",
        _ => $"{name}, mine it first",
    };
}

public sealed class AreaChoice(AreaOption option, BuildArea area, Action edited)
{
    public string Label => option.Size == area.SavedSize ? $"{option.Size} (now)" : option.Size.ToString();
    public string? Problem => option.Problem;
    public bool IsPossible => option.Problem is null;

    public bool IsPicked
    {
        get => area.Size == option.Size;
        set
        {
            // The button that loses its mark reports that too, and only the new one matters.
            if (!value || IsPicked) return;
            area.Resize(option.Size);
            edited();
        }
    }
}

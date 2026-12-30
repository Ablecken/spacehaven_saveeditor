using CommunityToolkit.Mvvm.ComponentModel;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

/// <summary>The Build tab: the sandbox switch, and the buildable area of each of the player's ships.</summary>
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
    [NotifyPropertyChangedFor(nameof(Sizes), nameof(AreaSize), nameof(IsAreaChanged))]
    public partial Ship? SelectedShip { get; set; }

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

    private void OnAreaEdited()
    {
        OnPropertyChanged(nameof(AreaSize));
        OnPropertyChanged(nameof(IsAreaChanged));
        _edited();
    }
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

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

public sealed record MoveTarget(Container Container, string Name)
{
    public string Label => $"{Name} ({Container.Total} of {Container.Capacity})";
}

/// <summary>Picks how many of each item go from one storage to another.</summary>
public sealed partial class MoveViewModel : ObservableObject
{
    private readonly Container _from;
    private readonly string _fromName;
    private readonly Action<string> _moved;

    public MoveViewModel(Container from, string fromName, IReadOnlyList<MoveTarget> targets, Action<string> moved)
    {
        (_from, _fromName, _moved, Targets) = (from, fromName, moved, targets);
        Rows = from.Stocks.Where(s => s.Count > 0).Select(s => new MoveRow(s, OnAmountChanged)).ToList();
        Target = targets.FirstOrDefault();
    }

    /// <summary>Raised when the items have been moved.</summary>
    public event Action? Done;

    public string Title => $"Move items from {_fromName}";
    public IReadOnlyList<MoveTarget> Targets { get; }
    public IReadOnlyList<MoveRow> Rows { get; }
    public bool HasTargets => Targets.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Result), nameof(IsOverfull))]
    [NotifyCanExecuteChangedFor(nameof(MoveCommand))]
    public partial MoveTarget? Target { get; set; }

    private int Moving => Rows.Sum(r => r.Chosen);
    private int TotalAfter => (Target?.Container.Total ?? 0) + Moving;

    public bool IsOverfull => Moving > 0 && TotalAfter > Target?.Container.Capacity;

    public string Result => Target is null
        ? "There is no other general storage to move to."
        : $"Moving {Moving}. {Target.Name} will hold {TotalAfter} of {Target.Container.Capacity}.";

    private void OnAmountChanged()
    {
        OnPropertyChanged(nameof(Result));
        OnPropertyChanged(nameof(IsOverfull));
        MoveCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void ChooseAll()
    {
        foreach (var row in Rows) row.Amount = row.Maximum;
    }

    [RelayCommand]
    private void ChooseNone()
    {
        foreach (var row in Rows) row.Amount = 0;
    }

    private bool CanMove => Target is not null && Moving > 0;

    [RelayCommand(CanExecute = nameof(CanMove))]
    private void Move()
    {
        var count = Moving;
        foreach (var row in Rows.Where(r => r.Chosen > 0)) _from.Move(row.Stock, row.Chosen, Target!.Container);
        _moved($"Moved {count} items from {_fromName} to {Target!.Name}.");
        Done?.Invoke();
    }
}

public sealed class MoveRow(Stock stock, Action changed) : ObservableObject
{
    private int _chosen;

    public Stock Stock => stock;
    public string Name => stock.Name;
    public string Available => stock.Movable < stock.Count ? $"{stock.Movable} of {stock.Count}, the rest is reserved" : $"{stock.Count}";
    public decimal Maximum => stock.Movable;
    public bool CanMove => stock.Movable > 0;
    public int Chosen => _chosen;

    public decimal? Amount
    {
        get => _chosen;
        set
        {
            // The box is briefly empty while someone retypes a number.
            if (value is not { } amount || (int)amount == _chosen) return;
            _chosen = (int)Math.Clamp(amount, 0, Maximum);
            OnPropertyChanged();
            changed();
        }
    }
}

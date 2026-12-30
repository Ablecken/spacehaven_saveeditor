using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

/// <summary>The list of basics, and adding what a ship is short of.</summary>
public sealed partial class TopUpViewModel : ObservableObject
{
    private readonly Ship _ship;
    private readonly Settings _settings;
    private readonly Action<string> _toppedUp;

    public TopUpViewModel(Ship ship, GameLibrary library, Settings settings, Action<string> toppedUp)
    {
        (_ship, _settings, _toppedUp) = (ship, settings, toppedUp);
        AddableItems = library.AddableItems;
        Rows = new(settings.Basics.Select(b => new BasicRow(new ItemInfo(b.ItemId, library.ItemName(b.ItemId)), ship.CountInStorages(b.ItemId), b.Amount, Save)));
    }

    /// <summary>Raised when the items have been added.</summary>
    public event Action? Done;

    public string Title => $"Top up basics on {_ship.Name}";
    public ObservableCollection<BasicRow> Rows { get; }
    public IReadOnlyList<ItemInfo> AddableItems { get; }

    [ObservableProperty] public partial string? Problem { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial ItemInfo? NewItem { get; set; }

    [ObservableProperty] public partial string? NewItemText { get; set; }

    private bool CanAdd => NewItem is { } item && Rows.All(r => r.Item.Id != item.Id);

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        Rows.Add(new BasicRow(NewItem!, _ship.CountInStorages(NewItem!.Id), 30, Save));
        NewItem = null;
        NewItemText = "";
        Save();
    }

    [RelayCommand]
    private void Remove(BasicRow row)
    {
        Rows.Remove(row);
        Save();
    }

    private void Save()
    {
        _settings.Basics = Rows.Select(r => new Basic(r.Item.Id, r.Chosen)).ToList();
        try
        {
            _settings.Save();
            Problem = null;
        }
        catch (Exception e) when (MainViewModel.IsFileProblem(e))
        {
            Problem = $"The list couldn't be saved: {e.Message}";
        }
    }

    [RelayCommand]
    private void TopUp()
    {
        var (added, noRoom) = (0, 0);
        foreach (var row in Rows)
        {
            var result = _ship.TopUp(row.Item, row.Chosen);
            (added, noRoom) = (added + result.Added, noRoom + result.NoRoom);
        }
        _toppedUp((added > 0 ? $"Added {added} items to {_ship.Name}." : noRoom > 0 ? "Nothing was added." : $"{_ship.Name} already has all your basics.")
            + (noRoom > 0 ? $" There was no room for {noRoom} more." : ""));
        Done?.Invoke();
    }
}

public sealed class BasicRow(ItemInfo item, int have, int amount, Action changed)
{
    public ItemInfo Item => item;
    public string Name => item.Name;
    public string Have => $"has {have}";
    public int Chosen { get; private set; } = amount;

    public decimal? Amount
    {
        get => Chosen;
        set
        {
            // The box is briefly empty while someone retypes a number.
            if (value is not { } number || (int)number == Chosen) return;
            Chosen = (int)Math.Clamp(number, 1, StockViewModel.MaxCount);
            changed();
        }
    }
}

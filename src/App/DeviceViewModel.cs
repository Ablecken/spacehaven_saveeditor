using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

public sealed class DeviceViewModel : ObservableObject
{
    public DeviceViewModel(Device device, GameLibrary library, Action edited)
    {
        Device = device;
        Containers = device.Containers.Select(c => new ContainerViewModel(c, library, () =>
        {
            OnPropertyChanged(nameof(Summary));
            edited();
        })).ToList();
    }

    public Device Device { get; }
    public IReadOnlyList<ContainerViewModel> Containers { get; }
    /// <summary>Shows items that were moved or added elsewhere.</summary>
    public void Refresh()
    {
        foreach (var container in Containers) container.Refresh();
        OnPropertyChanged(nameof(Summary));
    }

    public string Label => Device.Label;
    public string Place => $"at {Device.Position.X}, {Device.Position.Y}";

    public string Summary => Device.Containers.FirstOrDefault(c => c.Capacity is not null) is { } storage
        ? $"{storage.Total} / {storage.Capacity}"
        : $"{Device.ItemCount}";

    public bool Matches(string filter) =>
        string.IsNullOrWhiteSpace(filter)
        || Label.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase)
        || Device.Containers.Any(c => c.Stocks.Any(s => s.Name.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase)));
}

public sealed partial class ContainerViewModel : ObservableObject
{
    private readonly Container _container;
    private readonly Action _edited;

    public ContainerViewModel(Container container, GameLibrary library, Action edited)
    {
        _container = container;
        _edited = edited;
        AddableItems = library.AddableItems;
        Stocks = new(container.Stocks.Select(s => new StockViewModel(s, OnEdited)));
    }

    public Container Container => _container;
    public bool IsStorage => _container.Kind == ContainerKind.Storage;

    public ObservableCollection<StockViewModel> Stocks { get; }
    public IReadOnlyList<ItemInfo> AddableItems { get; }
    public bool CanAdd => _container.CanAddItems;
    public string Title => _container.Kind == ContainerKind.Storage ? "Stored" : "Being used by the machine";
    public string Total => _container.Capacity is { } capacity ? $"{_container.Total} of {capacity}" : $"{_container.Total}";
    public bool IsOverfull => _container.Total > _container.Capacity;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial ItemInfo? NewItem { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial decimal? NewCount { get; set; } = 10;

    /// <summary>What is typed in the item box. Clearing the selected item alone would bring the search text back.</summary>
    [ObservableProperty] public partial string? NewItemText { get; set; }

    private bool CanAddNow => NewItem is not null && NewCount >= 1;

    [RelayCommand(CanExecute = nameof(CanAddNow))]
    private void Add()
    {
        _container.Add(NewItem!, (int)NewCount!.Value);
        NewItem = null;
        NewItemText = "";
        Refresh();
        _edited();
    }

    public void Refresh()
    {
        foreach (var row in Stocks) row.Refresh();
        foreach (var stock in _container.Stocks.Where(s => !Stocks.Any(row => row.IsFor(s)))) Stocks.Add(new StockViewModel(stock, OnEdited));
        RefreshTotal();
    }

    private void OnEdited()
    {
        RefreshTotal();
        _edited();
    }

    private void RefreshTotal()
    {
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(IsOverfull));
    }
}

public sealed class StockViewModel(Stock stock, Action edited) : ObservableObject
{
    public const decimal MaxCount = 9999;

    public string Name => stock.Name;
    public string Id => $"#{stock.ItemId}";
    public decimal Minimum => Math.Max(0, stock.Reserved);
    public decimal Maximum => Math.Max(MaxCount, stock.SavedCount);
    public bool IsChanged => stock.IsChanged;
    public string? Note => stock.Reserved > 0 ? $"{stock.Reserved} reserved by crew" : null;

    public decimal? Count
    {
        get => stock.Count;
        set
        {
            // The box is briefly empty while someone retypes a number.
            if (value is not { } count || (int)count == stock.Count) return;
            stock.Count = (int)Math.Clamp(count, Minimum, Maximum);
            Refresh();
            edited();
        }
    }

    public bool IsFor(Stock other) => ReferenceEquals(stock, other);

    public void Refresh()
    {
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(IsChanged));
    }
}

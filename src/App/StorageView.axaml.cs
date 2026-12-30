using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SpaceHavenEditor.App;

public sealed partial class StorageView : UserControl
{
    public StorageView()
    {
        InitializeComponent();
        Map.DeviceClicked += device => Main?.SelectDevice(device);
    }

    private MainViewModel? Main => DataContext as MainViewModel;

    private async void OnMove(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ContainerViewModel container } && Main?.CreateMove(container) is { } move) await ShowAsync(new MoveWindow { DataContext = move });
    }

    private async void OnTopUp(object? sender, RoutedEventArgs e)
    {
        if (Main?.CreateTopUp() is { } topUp) await ShowAsync(new TopUpWindow { DataContext = topUp });
    }

    private async Task ShowAsync(Window window)
    {
        if (TopLevel.GetTopLevel(this) is Window owner) await window.ShowDialog(owner);
    }
}

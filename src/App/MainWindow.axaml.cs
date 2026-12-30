using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

public sealed partial class MainWindow : Window
{
    private bool _mayClose;

    public MainWindow()
    {
        InitializeComponent();
    }

    private MainViewModel? Main => DataContext as MainViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (Main is { } main) main.ConfirmDiscardAsync = AskToDiscardAsync;
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_mayClose || Main is not { HasChanges: true }) return;
        e.Cancel = true;
        if (!await AskToDiscardAsync()) return;
        _mayClose = true;
        Close();
    }

    private async void OnPickFolder(object? sender, RoutedEventArgs e)
    {
        var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Pick the SpaceHaven folder" });
        if (picked is [var folder] && folder.TryGetLocalPath() is { } path && Main is { } main)
            await main.OpenFolderAsync(new GameFolder(path), remember: true);
    }

    private async void OnManageBackups(object? sender, RoutedEventArgs e)
    {
        if (Main?.CreateBackupManager() is { } backups) await new BackupWindow { DataContext = backups }.ShowDialog(this);
    }

    private Task<bool> AskToDiscardAsync() =>
        Dialogs.ConfirmAsync(this, "You have changes that aren't saved.", "Discard changes", "Keep editing");
}

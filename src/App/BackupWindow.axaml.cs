using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace SpaceHavenEditor.App;

public sealed partial class BackupWindow : Window
{
    public BackupWindow() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is BackupViewModel backups) backups.ConfirmAsync = (question, action) => Dialogs.ConfirmAsync(this, question, action, "Cancel");
    }

    private async void OnOpenFolder(object? sender, RoutedEventArgs e)
    {
        if (DataContext is BackupViewModel backups) await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(backups.Folder));
    }
}

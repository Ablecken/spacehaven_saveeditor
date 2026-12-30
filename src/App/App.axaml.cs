using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var main = new MainViewModel();
            main.LoadSettings();
            desktop.MainWindow = new MainWindow { DataContext = main };

            // A folder on the command line wins, then the one in the settings, then the detected Steam install.
            var folder = desktop.Args is [var path, ..] ? new GameFolder(path) : main.PickedFolder ?? GameFolder.FindInstalled();
            _ = main.OpenFolderAsync(folder);
        }
        base.OnFrameworkInitializationCompleted();
    }
}

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SpaceHavenEditor.App;

public sealed partial class MoveWindow : Window
{
    public MoveWindow() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is MoveViewModel model) model.Done += Close;
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}

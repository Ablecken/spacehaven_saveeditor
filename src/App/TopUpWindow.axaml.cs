using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SpaceHavenEditor.App;

public sealed partial class TopUpWindow : Window
{
    public TopUpWindow() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is TopUpViewModel model) model.Done += Close;
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}

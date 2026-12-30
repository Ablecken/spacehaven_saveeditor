using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace SpaceHavenEditor.App;

internal static class Dialogs
{
    /// <summary>Asks a yes or no question. Closing the dialog counts as no.</summary>
    public static Task<bool> ConfirmAsync(Window owner, string question, string yes, string no)
    {
        var dialog = new Window
        {
            Title = owner.Title, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var yesButton = new Button { Content = yes };
        var noButton = new Button { Content = no, IsDefault = true, IsCancel = true };
        yesButton.Click += (_, _) => dialog.Close(true);
        noButton.Click += (_, _) => dialog.Close(false);
        dialog.Content = new StackPanel
        {
            Margin = new(20), Spacing = 16, MaxWidth = 420,
            Children =
            {
                new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { yesButton, noButton } },
            },
        };
        return dialog.ShowDialog<bool>(owner);
    }
}

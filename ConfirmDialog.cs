using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace NettoyageWidget;

/// <summary>Demande de confirmation avant la suppression, avec l'aspect du widget. « Non » est le choix par défaut.</summary>
internal sealed class ConfirmDialog : Window
{
    private ConfirmDialog(string message)
    {
        Title = "Nettoyage";
        Width = 380;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Topmost = true;
        Background = new SolidColorBrush(Color.Parse("#0C0A0B"));

        var yes = new Button { Content = "Supprimer", MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center,
                               Background = new SolidColorBrush(Color.Parse("#B81C22")), Foreground = Brushes.White };
        var no = new Button { Content = "Annuler", MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = true, IsCancel = true };
        yes.Click += (_, _) => Close(true);
        no.Click += (_, _) => Close(false);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        buttons.Children.Add(yes);
        buttons.Children.Add(no);

        var panel = new StackPanel { Margin = new Thickness(18, 16) };
        panel.Children.Add(new TextBlock { Text = "NETTOYAGE", Foreground = new SolidColorBrush(Color.Parse("#E3242B")), FontWeight = FontWeight.SemiBold, FontSize = 14, LetterSpacing = 0.8, Margin = new Thickness(0, 0, 0, 10) });
        panel.Children.Add(new TextBlock { Text = message, Foreground = new SolidColorBrush(Color.Parse("#F3EDED")), FontSize = 13, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(buttons);
        Content = new Border { BorderBrush = new SolidColorBrush(Color.Parse("#99E3242B")), BorderThickness = new Thickness(1), Child = panel };
        Opened += (_, _) => no.Focus();
    }

    public static async Task<bool> Ask(Window owner, string message) =>
        await new ConfirmDialog(message).ShowDialog<bool?>(owner) == true;
}

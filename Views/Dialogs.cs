using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace IconLibraryManager.Views;

/// <summary>Finestre di dialogo riutilizzabili (in italiano).</summary>
public static class Dialogs
{
    private static Window? Owner => Application.Current?.MainWindow;

    public static bool Confirm(string message, string title = "Conferma")
        => MessageBox.Show(Owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static void Info(string message, string title = "Informazione")
        => MessageBox.Show(Owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Alert(string message, string title = "Attenzione")
        => MessageBox.Show(Owner, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <summary>Chiede un testo all'utente. Restituisce null se annullato.</summary>
    public static string? AskText(string title, string label, string initialValue = "")
    {
        var input = new TextBox
        {
            Text = initialValue,
            Margin = new Thickness(0, 8, 0, 14),
            Padding = new Thickness(6, 5, 6, 5),
            MinWidth = 360,
        };

        var ok = new Button
        {
            Content = "OK",
            IsDefault = true,
            Padding = new Thickness(16, 6, 16, 6),
            Margin = new Thickness(0, 0, 8, 0),
        };
        var cancel = new Button
        {
            Content = "Annulla",
            IsCancel = true,
            Padding = new Thickness(16, 6, 16, 6),
        };

        var window = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            MinWidth = 430,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = Application.Current?.TryFindResource("BgBrush") as Brush ?? Brushes.White,
            Owner = Owner,
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var stack = new StackPanel { Margin = new Thickness(18) };
        stack.Children.Add(new TextBlock { Text = label });
        stack.Children.Add(input);
        stack.Children.Add(buttons);
        window.Content = stack;

        ok.Click += (_, _) => window.DialogResult = true;

        return window.ShowDialog() == true ? input.Text : null;
    }
}

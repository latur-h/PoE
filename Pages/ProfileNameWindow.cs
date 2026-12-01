using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PoE.Pages;

public static class ProfileNameWindow
{
    public static string? Ask(Window? owner, string suggested, Func<string, string?> validate)
    {
        var error = new TextBlock
        {
            Foreground = Brush("OffBrush"),
            Margin = new Thickness(0, 8, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };
        var box = new TextBox { Text = suggested };
        var ok = new Button
        {
            Content = "OK",
            Width = 76,
            Style = (Style)Application.Current.FindResource("QuietButton"),
            IsDefault = true,
        };
        var cancel = new Button
        {
            Content = "Cancel",
            Width = 76,
            Margin = new Thickness(8, 0, 0, 0),
            Style = (Style)Application.Current.FindResource("QuietButton"),
            IsCancel = true,
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var body = new StackPanel { Margin = new Thickness(16) };
        body.Children.Add(new TextBlock
        {
            Text = "Profile name",
            Foreground = Brush("MutedBrush"),
            Margin = new Thickness(0, 0, 0, 6),
        });
        body.Children.Add(box);
        body.Children.Add(error);
        body.Children.Add(buttons);

        string? result = null;
        var window = new Window
        {
            Title = "New profile",
            Width = 380,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Owner = owner,
            ShowInTaskbar = false,
            Background = Brush("PanelBrush"),
            Foreground = Brush("TextBrush"),
            Content = body,
        };
        ok.Click += (_, _) =>
        {
            var name = box.Text.Trim();
            var message = validate(name);
            if (!string.IsNullOrEmpty(message))
            {
                error.Text = message;
                error.Visibility = Visibility.Visible;
                return;
            }

            result = name;
            window.DialogResult = true;
        };
        box.SelectAll();
        box.Focus();
        return window.ShowDialog() == true ? result : null;
    }

    private static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
}

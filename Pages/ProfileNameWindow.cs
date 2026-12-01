using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PoE.Controls;

namespace PoE.Pages;

public static class ProfileNameWindow
{
    public static string? Ask(Window? owner, string suggested, Func<string, string?> validate, string title = "New profile")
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
            Margin = new Thickness(0, 16, 0, 0),
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var body = new StackPanel { Margin = new Thickness(16) };
        body.Children.Add(new TextBlock
        {
            Text = "Profile name",
            Style = (Style)Application.Current.FindResource("FieldLabel"),
            Margin = new Thickness(0, 0, 0, 6),
        });
        body.Children.Add(box);
        body.Children.Add(error);
        body.Children.Add(buttons);

        var layout = new DockPanel();
        var bar = new AppTitleBar { ShowMinimize = false, ShowMaximize = false };
        DockPanel.SetDock(bar, Dock.Top);
        layout.Children.Add(bar);
        layout.Children.Add(body);

        string? result = null;
        var window = new Window
        {
            Title = title,
            Width = 380,
            SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Owner = owner,
            ShowInTaskbar = false,
            Background = Brush("BgBrush"),
            Foreground = Brush("TextBrush"),
            Content = new Border
            {
                BorderBrush = Brush("LineBrush"),
                BorderThickness = new Thickness(1),
                Child = layout,
            },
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
        window.Loaded += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };
        return window.ShowDialog() == true ? result : null;
    }

    private static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
}

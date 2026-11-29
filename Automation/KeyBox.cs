using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PoE.Pages;

namespace PoE.Automation;

public static class KeyBox
{
    public static readonly DependencyProperty IsCaptureProperty =
        DependencyProperty.RegisterAttached(
            "IsCapture",
            typeof(bool),
            typeof(KeyBox),
            new PropertyMetadata(false, OnIsCaptureChanged));

    public static readonly RoutedEvent KeyCapturedEvent =
        EventManager.RegisterRoutedEvent(
            "KeyCaptured",
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(KeyBox));

    public static bool GetIsCapture(DependencyObject element) => (bool)element.GetValue(IsCaptureProperty);

    public static void SetIsCapture(DependencyObject element, bool value) => element.SetValue(IsCaptureProperty, value);

    public static void AddKeyCapturedHandler(DependencyObject element, RoutedEventHandler handler) =>
        ((UIElement)element).AddHandler(KeyCapturedEvent, handler);

    public static void RemoveKeyCapturedHandler(DependencyObject element, RoutedEventHandler handler) =>
        ((UIElement)element).RemoveHandler(KeyCapturedEvent, handler);

    private static void OnIsCaptureChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox box || e.NewValue is not true)
            return;

        box.IsReadOnly = true;
        box.PreviewTextInput += (_, args) => args.Handled = true;
        box.PreviewKeyDown += OnPreviewKeyDown;
        box.Loaded += (_, _) => Refresh(box);
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box)
            return;
        if (e.Key is Key.Tab or Key.Escape)
            return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        e.Handled = true;
        if (!KeyBinding.TryFromWpf(key, out var send, out var display))
        {
            Paint(box, false);
            return;
        }

        if (box.DataContext is FlaskSlotView slot)
            slot.ApplyKey(send, display);
        else if (box.DataContext is MacroRowView row)
            row.ApplyTriggerKey(send, display);
        else
            box.Text = display;

        Paint(box, true);
        box.RaiseEvent(new RoutedEventArgs(KeyCapturedEvent, box));
    }

    private static void Refresh(TextBox box)
    {
        if (box.DataContext is FlaskSlotView slot)
        {
            Paint(box, slot.KeyValid);
            return;
        }

        if (box.DataContext is MacroRowView row)
        {
            Paint(box, row.TriggerKeyValid);
            return;
        }

        if (!KeyBinding.TryResolveStored(box.Text, out _, out var display))
        {
            Paint(box, false);
            return;
        }

        if (!string.Equals(box.Text, display, StringComparison.Ordinal))
            box.Text = display;
        Paint(box, true);
    }

    private static void Paint(TextBox box, bool valid)
    {
        var key = valid ? "TextBrush" : "OffBrush";
        box.Foreground = box.TryFindResource(key) as Brush ?? box.Foreground;
    }
}

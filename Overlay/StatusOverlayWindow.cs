using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using PoE.dlls.Settings.Macros;

namespace PoE.Overlay;

public sealed class StatusOverlayWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int ScreenMargin = 8;

    private readonly StackPanel _rows = new();

    public StatusOverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Manual;
        WindowStartupLocation = WindowStartupLocation.Manual;
        MaxWidth = 420;
        IsHitTestVisible = false;
        Content = _rows;
        FontFamily = new FontFamily("Segoe UI");
    }

    public void ShowRows(IReadOnlyList<OverlayLine> lines, MacroOverlayCorner corner)
    {
        _rows.Children.Clear();
        var firstSection = true;
        foreach (var line in lines)
        {
            if (line.IsSection && !firstSection)
                _rows.Children.Add(new Border { Height = 4 });
            if (line.IsSection)
                firstSection = false;

            var background = line.Kind switch
            {
                OverlayLineKind.Section => Color.FromArgb(210, 50, 50, 50),
                OverlayLineKind.On => Color.FromArgb(210, 46, 125, 50),
                OverlayLineKind.Warning => Color.FromArgb(210, 218, 145, 0),
                _ => Color.FromArgb(210, 198, 40, 40),
            };
            _rows.Children.Add(new Border
            {
                Background = new SolidColorBrush(background),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 0, 2),
                MinWidth = 140,
                Height = line.IsSection ? 20 : 22,
                Child = new TextBlock
                {
                    Text = line.Text,
                    Foreground = line.IsSection
                        ? new SolidColorBrush(Color.FromRgb(0xF2, 0xF3, 0xF5))
                        : Brushes.White,
                    FontWeight = FontWeights.Bold,
                    FontSize = line.IsSection ? 11 : 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
            });
        }

        _rows.Measure(new Size(MaxWidth, double.PositiveInfinity));
        var width = Math.Clamp(_rows.DesiredSize.Width, 140, MaxWidth);
        var height = Math.Max(22, _rows.DesiredSize.Height);
        Width = width;
        Height = height;
        Place(corner, width, height);

        if (!IsVisible)
            Show();

        UpdateLayout();
        if (ActualWidth > 0 && ActualHeight > 0
            && (Math.Abs(ActualWidth - width) > 1 || Math.Abs(ActualHeight - height) > 1))
            Place(corner, ActualWidth, ActualHeight);
    }

    private void Place(MacroOverlayCorner corner, double width, double height)
    {
        var area = SystemParameters.WorkArea;
        Left = corner is MacroOverlayCorner.TopRight or MacroOverlayCorner.BottomRight
            ? area.Right - width - ScreenMargin
            : area.Left + ScreenMargin;
        Top = corner is MacroOverlayCorner.BottomLeft or MacroOverlayCorner.BottomRight
            ? area.Bottom - height - ScreenMargin
            : area.Top + ScreenMargin;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        var extra = WsExTransparent | WsExToolWindow | WsExNoActivate;
        if (IntPtr.Size == 8)
        {
            var style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
            SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style | (long)extra));
        }
        else
        {
            var style = GetWindowLong(hwnd, GwlExStyle);
            SetWindowLong(hwnd, GwlExStyle, style | extra);
        }
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
}

public enum OverlayLineKind
{
    Section,
    On,
    Off,
    Warning,
}

public readonly record struct OverlayLine(OverlayLineKind Kind, string Text)
{
    public bool IsSection => Kind == OverlayLineKind.Section;
}

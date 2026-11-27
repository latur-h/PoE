using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using PoE.dlls.Gamble.Bulk;

namespace PoE.Overlay;

public sealed class BulkHighlightWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    private readonly Canvas _canvas = new();

    public BulkHighlightWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        IsHitTestVisible = false;
        Content = _canvas;
    }

    public void ShowHighlights(IReadOnlyList<BulkMapHighlightEntry> entries)
    {
        if (entries.Count == 0)
        {
            Hide();
            return;
        }

        var scale = 96.0 / Math.Max(96, GetDpiForSystem());
        var left = entries.Min(entry => entry.Bounds.Left);
        var top = entries.Min(entry => entry.Bounds.Top);
        var right = entries.Max(entry => entry.Bounds.Right);
        var bottom = entries.Max(entry => entry.Bounds.Bottom);
        Left = left * scale;
        Top = top * scale;
        Width = Math.Max(1, (right - left) * scale);
        Height = Math.Max(1, (bottom - top) * scale);

        _canvas.Children.Clear();
        foreach (var entry in entries)
        {
            var (fill, stroke) = entry.Color switch
            {
                BulkMapHighlightColor.Green => (Color.FromArgb(90, 46, 125, 50), Color.FromArgb(220, 70, 180, 90)),
                BulkMapHighlightColor.Orange => (Color.FromArgb(90, 220, 130, 40), Color.FromArgb(220, 255, 170, 70)),
                _ => (Color.FromArgb(90, 198, 40, 40), Color.FromArgb(220, 220, 70, 70)),
            };
            var mark = new Rectangle
            {
                Width = Math.Max(1, entry.Bounds.Width * scale),
                Height = Math.Max(1, entry.Bounds.Height * scale),
                Fill = new SolidColorBrush(fill),
                Stroke = new SolidColorBrush(stroke),
                StrokeThickness = 2,
            };
            Canvas.SetLeft(mark, (entry.Bounds.Left - left) * scale);
            Canvas.SetTop(mark, (entry.Bounds.Top - top) * scale);
            _canvas.Children.Add(mark);
        }

        if (!IsVisible)
            Show();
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

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
}

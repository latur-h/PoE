using System.Windows;
using System.Windows.Threading;
using PoE.Overlay;
using PoE.dlls.Automation;
using PoE.dlls.Gamble;
using PoE.dlls.Gamble.Bulk;
using PoE.dlls.Settings.Mods;

namespace PoE.Gamble;

internal sealed class WpfGambleHost : IGambleHost
{
    private readonly InputSimulatorHost _input;
    private ForegroundWindowMonitor? _foreground;
    private BulkHighlightWindow? _highlight;
    private IReadOnlyList<BulkMapHighlightEntry>? _entries;
    private GambleMapBulkSettings? _grid;

    public WpfGambleHost(InputSimulatorHost input)
    {
        _input = input;
    }

    public void WatchForeground()
    {
        if (_foreground != null)
            return;

        try
        {
            _foreground = new ForegroundWindowMonitor();
            _foreground.ForegroundChanged += () => OnUi(RefreshHighlight);
            _foreground.Start();
        }
        catch (InvalidOperationException)
        {
            _foreground = null;
        }
    }

    public string? ReadClipboard()
    {
        string? text = null;
        OnUi(() =>
        {
            try
            {
                text = Clipboard.GetText();
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                text = null;
            }
        });
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    public void ClearClipboard()
    {
        OnUi(() =>
        {
            try
            {
                Clipboard.Clear();
            }
            catch (System.Runtime.InteropServices.COMException)
            {
            }
        });
    }

    public void ApplyBulkMapHighlight(IReadOnlyList<BulkMapSlot> slots, GambleMapBulkSettings? grid)
    {
        if (grid is null || grid.BrokenMapDisposition != BulkMapBrokenDisposition.Highlight)
        {
            ClearBulkMapHighlight();
            return;
        }

        var entries = BulkMapHighlightBuilder.Build(slots, grid);
        OnUi(() =>
        {
            _entries = entries;
            _grid = grid;
            RefreshHighlight();
        });
    }

    public void ClearBulkMapHighlight()
    {
        OnUi(() =>
        {
            _entries = null;
            _grid = null;
            _highlight?.Hide();
        });
    }

    public void Close()
    {
        _foreground?.Dispose();
        _foreground = null;
        OnUi(() =>
        {
            _entries = null;
            _grid = null;
            if (_highlight == null)
                return;
            _highlight.Close();
            _highlight = null;
        });
    }

    private void RefreshHighlight()
    {
        if (_entries is not { Count: > 0 } || _grid is null || !_input.Simulator.IsActiveWindow())
        {
            _highlight?.Hide();
            return;
        }

        _highlight ??= new BulkHighlightWindow();
        _highlight.ShowHighlights(_entries, _grid);
    }

    private static void OnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null)
            return;
        if (dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action, DispatcherPriority.Normal);
    }
}

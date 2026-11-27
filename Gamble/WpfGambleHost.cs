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
    private BulkHighlightWindow? _highlight;

    public WpfGambleHost(InputSimulatorHost input)
    {
        _input = input;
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
        if (grid is null || grid.BrokenMapDisposition != BulkMapBrokenDisposition.Highlight || !_input.Simulator.IsActiveWindow())
        {
            ClearBulkMapHighlight();
            return;
        }

        var entries = BulkMapHighlightBuilder.Build(slots, grid);
        OnUi(() =>
        {
            _highlight ??= new BulkHighlightWindow();
            _highlight.ShowHighlights(entries);
        });
    }

    public void ClearBulkMapHighlight()
    {
        OnUi(() => _highlight?.Hide());
    }

    public void Close()
    {
        OnUi(() =>
        {
            if (_highlight == null)
                return;
            _highlight.Close();
            _highlight = null;
        });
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

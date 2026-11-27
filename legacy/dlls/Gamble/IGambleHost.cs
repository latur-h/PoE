using PoE.dlls.Gamble.Bulk;
using PoE.dlls.Settings.Mods;

namespace PoE.dlls.Gamble;

public interface IGambleHost
{
    string? ReadClipboard();

    void ClearClipboard();

    void ApplyBulkMapHighlight(IReadOnlyList<BulkMapSlot> slots, GambleMapBulkSettings? grid);

    void ClearBulkMapHighlight();
}

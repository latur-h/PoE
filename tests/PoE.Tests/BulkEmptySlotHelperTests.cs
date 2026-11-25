using PoE.dlls.Gamble.Bulk;
using PoE.dlls.InteropServices;
using PoE.dlls.Settings.Mods;
using Xunit;

namespace PoE.Tests;

public class BulkEmptySlotHelperTests
{
    [Fact]
    public void IsRegistrationValid_requires_matching_grid_and_signatures()
    {
        var bulk = PlayerInventory();
        bulk.EmptySlotSignatures = SignaturesFor(bulk);

        Assert.True(BulkEmptySlotHelper.IsRegistrationValid(bulk));
    }

    [Fact]
    public void IsRegistrationValid_false_when_cell_count_differs()
    {
        var bulk = PlayerInventory();
        bulk.EmptySlotSignatures =
        [
            new BulkEmptySlotSignature { X = 100, Y = 200, Color = "#112233" },
        ];

        Assert.False(BulkEmptySlotHelper.IsRegistrationValid(bulk));
    }

    [Fact]
    public void IsRegistered_requires_checkbox_and_valid_signatures()
    {
        var bulk = PlayerInventory();
        bulk.FastEmptyColorCheck = true;
        bulk.EmptySlotSignatures = SignaturesFor(bulk);

        Assert.True(BulkEmptySlotHelper.IsRegistered(bulk));
    }

    [Fact]
    public void ClearRegistrationIfStale_removes_mismatched_signatures()
    {
        var bulk = PlayerInventory();
        bulk.EmptySlotSignatures =
        [
            new BulkEmptySlotSignature { X = 999, Y = 150, Color = "#112233" },
        ];

        BulkEmptySlotHelper.ClearRegistrationIfStale(bulk);

        Assert.Empty(bulk.EmptySlotSignatures);
    }

    private static GambleMapBulkSettings PlayerInventory() => new()
    {
        CellAnchor = new Coordinates(100, 200),
        CellEnd = new Coordinates(100 + 11 * 40, 200 + 4 * 50),
    };

    private static List<BulkEmptySlotSignature> SignaturesFor(GambleMapBulkSettings bulk) =>
        GambleGridCalculator.BuildCellCenters(bulk)
            .Select(cell => new BulkEmptySlotSignature { X = cell.X, Y = cell.Y, Color = "#112233" })
            .ToList();
}

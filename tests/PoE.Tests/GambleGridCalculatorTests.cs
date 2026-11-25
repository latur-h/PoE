using PoE.dlls.Gamble.Bulk;
using PoE.dlls.InteropServices;
using PoE.dlls.Settings.Mods;
using Xunit;

namespace PoE.Tests;

public class GambleGridCalculatorTests
{
    [Fact]
    public void BuildCellCenters_returns_empty_when_last_cell_missing()
    {
        var grid = new GambleMapBulkSettings
        {
            CellAnchor = new Coordinates(120, 130),
        };

        Assert.Empty(GambleGridCalculator.BuildCellCenters(grid));
    }

    [Fact]
    public void BuildCellCenters_returns_empty_when_last_is_not_down_right_of_first()
    {
        var grid = new GambleMapBulkSettings
        {
            CellAnchor = new Coordinates(400, 400),
            CellEnd = new Coordinates(200, 500),
        };

        Assert.Empty(GambleGridCalculator.BuildCellCenters(grid));
    }

    [Fact]
    public void BuildCellCenters_splits_player_inventory_into_12_by_5()
    {
        var grid = new GambleMapBulkSettings
        {
            CellAnchor = new Coordinates(100, 200),
            CellEnd = new Coordinates(100 + 11 * 40, 200 + 4 * 50),
        };

        var cells = GambleGridCalculator.BuildCellCenters(grid);

        Assert.Equal(60, cells.Count);
        Assert.Equal(new Coordinates(100, 200), cells[0]);
        Assert.Equal(new Coordinates(100 + 3 * 40, 200 + 2 * 50), cells[2 * 12 + 3]);
        Assert.Equal(new Coordinates(100 + 11 * 40, 200 + 4 * 50), cells[^1]);
    }

    [Fact]
    public void BuildCellCenters_hits_both_samples_when_span_is_not_divisible()
    {
        var grid = new GambleMapBulkSettings
        {
            CellAnchor = new Coordinates(10, 20),
            CellEnd = new Coordinates(530, 210),
        };

        var cells = GambleGridCalculator.BuildCellCenters(grid);

        Assert.Equal(60, cells.Count);
        Assert.Equal(new Coordinates(10, 20), cells[0]);
        Assert.Equal(new Coordinates(530, 210), cells[^1]);
    }
}

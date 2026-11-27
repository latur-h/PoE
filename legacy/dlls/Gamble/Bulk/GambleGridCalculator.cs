using PoE.dlls.InteropServices;
using PoE.dlls.Settings.Mods;

namespace PoE.dlls.Gamble.Bulk
{
    public static class GambleGridCalculator
    {
        public const int InventoryColumns = 12;
        public const int InventoryRows = 5;

        public static IReadOnlyList<Coordinates> BuildCellCenters(GambleMapBulkSettings grid)
        {
            if (!grid.HasInventoryCorners)
                return [];

            int spanX = grid.CellEnd.X - grid.CellAnchor.X;
            int spanY = grid.CellEnd.Y - grid.CellAnchor.Y;
            int gapsX = InventoryColumns - 1;
            int gapsY = InventoryRows - 1;

            var cells = new List<Coordinates>(InventoryColumns * InventoryRows);
            for (int row = 0; row < InventoryRows; row++)
            {
                int y = grid.CellAnchor.Y + (row * spanY) / gapsY;
                for (int col = 0; col < InventoryColumns; col++)
                {
                    int x = grid.CellAnchor.X + (col * spanX) / gapsX;
                    cells.Add(new Coordinates(x, y));
                }
            }

            return cells;
        }

        public static bool TryGetCellStep(GambleMapBulkSettings grid, out int stepX, out int stepY)
        {
            stepX = 0;
            stepY = 0;
            if (!grid.HasInventoryCorners)
                return false;

            stepX = (grid.CellEnd.X - grid.CellAnchor.X) / (InventoryColumns - 1);
            stepY = (grid.CellEnd.Y - grid.CellAnchor.Y) / (InventoryRows - 1);
            return stepX > 0 && stepY > 0;
        }
    }
}

using System.Drawing;
using PoE.dlls.InteropServices;
using PoE.dlls.Settings.Mods;

namespace PoE.dlls.Gamble.Bulk
{
    public static class GambleGridCellBounds
    {
        private const int EdgeInset = 2;

        public static Rectangle GetCellRectangle(GambleMapBulkSettings grid, Coordinates center)
        {
            int halfW = 24;
            int halfH = 24;

            if (GambleGridCalculator.TryGetCellStep(grid, out int stepX, out int stepY))
            {
                halfW = Math.Max(4, stepX / 2 - EdgeInset);
                halfH = Math.Max(4, stepY / 2 - EdgeInset);
            }

            return new Rectangle(center.X - halfW, center.Y - halfH, halfW * 2, halfH * 2);
        }
    }
}

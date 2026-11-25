using PoE.dlls.InteropServices;

namespace PoE.dlls.Flasks
{
    internal readonly record struct HpPoints(int X, int EmptyY, int FullY);

    internal readonly record struct MpPoints(int X, int EmptyY, int FullY);

    internal readonly record struct UtilityPoints(int TopCenterX, int TopCenterY, int BottomCenterX, int BottomCenterY, int Offset);

    internal readonly record struct TincturePoints(int TopX, int TopY, int BottomX, int BottomY, int Offset);

    internal static class FlaskPoints
    {
        public static HpPoints Hp(ResolutionType resolution) => resolution switch
        {
            ResolutionType.UHD => new(0, 0, 0),
            ResolutionType.QHD => new(X: 150, EmptyY: 1400, FullY: 1175),
            ResolutionType.FullHD => new(HpMpEmptyColumns.Life.X, HpMpEmptyColumns.Life.EmptyY, HpMpEmptyColumns.Life.FullY),
            ResolutionType.HD => new(0, 0, 0),
            _ => throw new NotSupportedException("Unsupported resolution type."),
        };

        public static MpPoints Mp(ResolutionType resolution) => resolution switch
        {
            ResolutionType.UHD => new(0, 0, 0),
            ResolutionType.QHD => new(X: 2400, EmptyY: 1420, FullY: 1180),
            ResolutionType.FullHD => new(HpMpEmptyColumns.Mana.X, HpMpEmptyColumns.Mana.EmptyY, HpMpEmptyColumns.Mana.FullY),
            ResolutionType.HD => new(0, 0, 0),
            _ => throw new NotSupportedException("Unsupported resolution type."),
        };

        public static UtilityPoints Utility(ResolutionType resolution) => resolution switch
        {
            ResolutionType.UHD => new(0, 0, 0, 0, Offset: 61),
            ResolutionType.QHD => new(TopCenterX: 441, TopCenterY: 1344, BottomCenterX: 417, BottomCenterY: 1432, Offset: 61),
            ResolutionType.FullHD => new(TopCenterX: 329, TopCenterY: 980, BottomCenterX: 329, BottomCenterY: 1060, Offset: 46),
            ResolutionType.HD => new(0, 0, 0, 0, 0),
            _ => throw new NotSupportedException("Unsupported resolution type."),
        };

        public static TincturePoints Tincture(ResolutionType resolution) => resolution switch
        {
            ResolutionType.UHD => new(0, 0, 0, 0, Offset: 61),
            ResolutionType.QHD => new(TopX: 458, TopY: 1326, BottomX: 417, BottomY: 1432, Offset: 61),
            ResolutionType.FullHD => new(0, 0, 0, 0, 0),
            ResolutionType.HD => new(0, 0, 0, 0, 0),
            _ => throw new NotSupportedException("Unsupported resolution type."),
        };

        public static (int x, int y) HpAt(ResolutionType resolution, int percent)
        {
            HpPoints points = Hp(resolution);
            return (points.X, Between(points.EmptyY, points.FullY, percent));
        }

        public static (int x, int y) MpAt(ResolutionType resolution, int percent)
        {
            MpPoints points = Mp(resolution);
            return (points.X, Between(points.EmptyY, points.FullY, percent));
        }

        public const int UtilitySampleCount = 10;

        public static (int x, int y, int bottomX, int bottomY) UtilityAt(ResolutionType resolution, int number)
        {
            UtilityPoints points = Utility(resolution);
            int index = number - 1;
            return (
                points.TopCenterX + points.Offset * index,
                points.TopCenterY,
                points.BottomCenterX + points.Offset * index,
                points.BottomCenterY);
        }

        public static (int x, int y)[] UtilitySamples(ResolutionType resolution, int number)
        {
            UtilityPoints points = Utility(resolution);
            int index = number - 1;
            int x = points.TopCenterX + points.Offset * index;
            int step = (points.BottomCenterY - points.TopCenterY) / UtilitySampleCount;
            var samples = new (int x, int y)[UtilitySampleCount];
            for (int i = 0; i < UtilitySampleCount; i++)
                samples[i] = (x, points.TopCenterY + step * i);
            return samples;
        }

        public static (int x, int y, int bottomX, int bottomY) TinctureAt(ResolutionType resolution, int number)
        {
            TincturePoints points = Tincture(resolution);
            int index = number - 1;
            return (
                points.TopX + points.Offset * index,
                points.TopY,
                points.BottomX + points.Offset * index,
                points.BottomY);
        }

        private static int Between(int emptyY, int fullY, int percent) =>
            (int)(emptyY - ((emptyY - fullY) * ((float)percent / 100)));
    }
}

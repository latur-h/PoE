using System.Drawing;

namespace PoE.dlls.Flasks
{
    /// <summary>
    /// One vertical line through the center of an empty life or mana globe.
    /// Index 0 is the bottom (0%). Index 100 is the top (100%).
    /// </summary>
    internal readonly struct HpMpEmptyColumn
    {
        public const int ChannelTolerance = 16;

        public int X { get; }
        public int FullY { get; }
        public int EmptyY { get; }
        private readonly int[] _emptyRgb;

        public HpMpEmptyColumn(int x, int fullY, int emptyY, int[] emptyRgb)
        {
            X = x;
            FullY = fullY;
            EmptyY = emptyY;
            _emptyRgb = emptyRgb;
        }

        public int Y(int percent)
        {
            percent = Math.Clamp(percent, 0, 100);
            return (int)(EmptyY - ((EmptyY - FullY) * ((float)percent / 100)));
        }

        public int EmptyRgb(int percent)
        {
            percent = Math.Clamp(percent, 0, 100);
            return _emptyRgb[percent];
        }

        public Color EmptyColor(int percent)
        {
            int rgb = EmptyRgb(percent);
            return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        }

        public static bool Matches(Color live, int rgb)
        {
            int red = (rgb >> 16) & 255;
            int green = (rgb >> 8) & 255;
            int blue = rgb & 255;
            return Math.Abs(live.R - red) <= ChannelTolerance
                && Math.Abs(live.G - green) <= ChannelTolerance
                && Math.Abs(live.B - blue) <= ChannelTolerance;
        }
    }

    internal static class HpMpEmptyColumns
    {
        // docs/life.png is the FullHD bottom-left corner. Center of the globe is image x=114.
        // Inner glass runs image y=14 (100%) through y=194 (0%).
        private static readonly int[] LifeRgb =
        [
            0x32201F, 0x2E1F1F, 0x2C1E1C, 0x2C1D1B, 0x2D1E1B, 0x2C1D1C, 0x2F1D1B, 0x2F201D, 0x2D1E1E, 0x2C1B1B,
            0x281C18, 0x2A1B19, 0x291A19, 0x281919, 0x271A19, 0x271919, 0x261716, 0x251817, 0x261A18, 0x271C19,
            0x271A18, 0x291D1B, 0x2A1E1C, 0x291E1D, 0x281D1A, 0x2A201D, 0x281D1B, 0x261C1B, 0x271E1C, 0x261D19,
            0x241B19, 0x241B19, 0x251C1A, 0x251D1A, 0x251D1A, 0x251D1A, 0x251D1B, 0x261E1B, 0x251D1B, 0x241D1B,
            0x241D1C, 0x251E1C, 0x251F1C, 0x241D1C, 0x241D1A, 0x272220, 0x231C1A, 0x221C1A, 0x231D1B, 0x251F1C,
            0x251F1D, 0x241D1B, 0x231C1A, 0x231D1B, 0x251D1B, 0x261F1B, 0x27201D, 0x261E1B, 0x271E1B, 0x28201D,
            0x2A2422, 0x292320, 0x625F5F, 0x3F3D3C, 0x332E2E, 0x352E2D, 0x2F2928, 0x777676, 0x737272, 0x7C7B7B,
            0x787777, 0x3E3B3B, 0x868486, 0x3F3B3B, 0x5C5A5A, 0x201616, 0x211616, 0x221616, 0x221918, 0x221B1C,
            0x24191B, 0x241B1D, 0x241E21, 0x201617, 0x221E21, 0x231F23, 0x242125, 0x252025, 0x252127, 0x252227,
            0x242226, 0x232227, 0x232227, 0x232227, 0x232227, 0x232328, 0x24232A, 0x27201F, 0x29201F, 0x241D1C,
            0x211C1A,
        ];

        // docs/mp.png is the FullHD bottom-right corner. Center of the globe is image x=130,
        // which is screen x=1805. Inner glass runs image y=18 (100%) through y=210 (0%).
        private static readonly int[] ManaRgb =
        [
            0x1F1C23, 0x1C1C20, 0x191A1E, 0x1A1B21, 0x1B1C23, 0x1B1C23, 0x191B20, 0x1A1A21, 0x17191F, 0x17181E,
            0x17171D, 0x17191E, 0x16181E, 0x16171D, 0x16181C, 0x16161C, 0x16161B, 0x15161B, 0x14161A, 0x17191E,
            0x19191F, 0x17191C, 0x16181B, 0x17181B, 0x16171B, 0x17171B, 0x18161A, 0x171619, 0x171719, 0x19181B,
            0x1A191B, 0x191B1C, 0x191A1C, 0x191C1C, 0x1B1C1C, 0x191C1D, 0x1B1D1F, 0x1C1C1F, 0x1C1E1E, 0x1D201F,
            0x1C1D1D, 0x191D1D, 0x1B1C1D, 0x1B1C1D, 0x1C1D1D, 0x1D1D1D, 0x1D1D1D, 0x1E1E1F, 0x191C1D, 0x191B1D,
            0x181A1C, 0x191B1D, 0x191C1E, 0x191B1E, 0x191B1D, 0x1A1B1D, 0x1B1D1F, 0x1C1D1F, 0x1B1C1F, 0x191C1E,
            0x191C1F, 0x1B1D20, 0x181A1F, 0x202325, 0x323234, 0x6D6C6D, 0x888888, 0x7B7A7A, 0xAAAAAA, 0xA9AAAA,
            0xA7A7A7, 0x9C9B9B, 0xA6A6A6, 0x212326, 0x4B494B, 0x1E2024, 0x16181D, 0x14171C, 0x14161C, 0x14171C,
            0x17181D, 0x191B20, 0x1B1D22, 0x191B1F, 0x1C1D22, 0x1F232A, 0x1E2128, 0x1F232B, 0x1F232B, 0x1F242B,
            0x20242C, 0x1F232C, 0x1F232D, 0x20242D, 0x20242D, 0x232327, 0x222123, 0x1E1D20, 0x1E1D1F, 0x1C1C1D,
            0x1F1C1D,
        ];

        public static readonly HpMpEmptyColumn Life = new(114, 872, 1052, LifeRgb);
        public static readonly HpMpEmptyColumn Mana = new(1805, 871, 1063, ManaRgb);
    }
}

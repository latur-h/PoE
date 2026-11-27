using System.Drawing;

namespace PoE.dlls.Flasks
{
    internal static class FlaskDualPixelReadiness
    {
        /// <summary>Utility flask pixel when the effect border is active (effect on).</summary>
        internal static readonly Color UtilityEffectBottomColor = ColorTranslator.FromHtml("#F9D799");

        /// <summary>Tincture flask pixel when on cooldown (not ready to press).</summary>
        internal static readonly Color TinctureCooldownBottomColor = ColorTranslator.FromHtml("#F9D799");

        /// <summary>
        /// Utility: registered samples = full column in town (effect off). Fire when every sample still matches and the effect is off.
        /// </summary>
        public static bool UtilityIsReady(ReadOnlySpan<Color> currentSamples, Color currentBottom, ReadOnlySpan<Color> registeredSamples)
        {
            if (currentSamples.Length == 0 || currentSamples.Length != registeredSamples.Length)
                return false;

            for (int i = 0; i < currentSamples.Length; i++)
            {
                if (currentSamples[i] != registeredSamples[i])
                    return false;
            }

            return currentBottom.ToArgb() != UtilityEffectBottomColor.ToArgb();
        }

        /// <summary>
        /// Tincture: registered top = effect off in town. Fire when effect still off and not on cooldown.
        /// </summary>
        public static bool TinctureIsReady(Color currentTop, Color currentBottom, Color registeredTop) =>
            currentTop == registeredTop
            && currentBottom.ToArgb() != TinctureCooldownBottomColor.ToArgb();
    }
}

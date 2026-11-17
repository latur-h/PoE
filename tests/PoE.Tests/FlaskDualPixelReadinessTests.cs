using PoE.dlls.Flasks;
using PoE.dlls.InteropServices;
using System.Drawing;
using Xunit;

namespace PoE.Tests;

public class FlaskDualPixelReadinessTests
{
    [Fact]
    public void UtilityIsReady_when_full_and_effect_off()
    {
        Color[] samples = [Color.FromArgb(10, 20, 30), Color.FromArgb(11, 21, 31)];
        Color bottomReady = Color.FromArgb(40, 50, 60);

        Assert.True(FlaskDualPixelReadiness.UtilityIsReady(samples, bottomReady, samples));
    }

    [Fact]
    public void UtilityIsReady_false_when_effect_on()
    {
        Color[] samples = [Color.FromArgb(10, 20, 30), Color.FromArgb(11, 21, 31)];

        Assert.False(FlaskDualPixelReadiness.UtilityIsReady(
            samples,
            FlaskDualPixelReadiness.UtilityEffectBottomColor,
            samples));
    }

    [Fact]
    public void UtilityIsReady_false_when_not_full()
    {
        Color[] registered = [Color.FromArgb(10, 20, 30), Color.FromArgb(11, 21, 31)];
        Color[] current = [Color.FromArgb(10, 20, 30), Color.FromArgb(1, 2, 3)];
        Color bottomReady = Color.FromArgb(40, 50, 60);

        Assert.False(FlaskDualPixelReadiness.UtilityIsReady(current, bottomReady, registered));
    }

    [Fact]
    public void UtilitySamples_fullhd_steps_from_top_center_toward_bottom()
    {
        UtilityPoints points = FlaskPoints.Utility(ResolutionType.FullHD);
        int step = (points.BottomCenterY - points.TopCenterY) / FlaskPoints.UtilitySampleCount;
        (int x, int y)[] samples = FlaskPoints.UtilitySamples(ResolutionType.FullHD, 1);

        Assert.Equal(FlaskPoints.UtilitySampleCount, samples.Length);
        Assert.Equal(points.TopCenterX, samples[0].x);
        Assert.Equal(points.TopCenterY, samples[0].y);
        Assert.Equal(points.TopCenterY + step * (FlaskPoints.UtilitySampleCount - 1), samples[^1].y);
        Assert.All(samples, sample => Assert.Equal(points.TopCenterX, sample.x));

        (int x, int y)[] second = FlaskPoints.UtilitySamples(ResolutionType.FullHD, 2);
        Assert.Equal(points.TopCenterX + points.Offset, second[0].x);
        Assert.Equal(points.TopCenterY, second[0].y);
    }

    [Fact]
    public void TinctureIsReady_when_effect_off_and_not_on_cooldown()
    {
        Color top = Color.FromArgb(10, 20, 30);
        Color bottomReady = Color.FromArgb(40, 50, 60);

        Assert.True(FlaskDualPixelReadiness.TinctureIsReady(top, bottomReady, top));
    }

    [Fact]
    public void TinctureIsReady_false_when_on_cooldown()
    {
        Color top = Color.FromArgb(10, 20, 30);

        Assert.False(FlaskDualPixelReadiness.TinctureIsReady(
            top,
            FlaskDualPixelReadiness.TinctureCooldownBottomColor,
            top));
    }
}

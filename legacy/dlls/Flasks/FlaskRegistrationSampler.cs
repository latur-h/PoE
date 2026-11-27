using System.Drawing;
using PoE.dlls.Flasks.Base;
using PoE.dlls.InteropServices;

namespace PoE.dlls.Flasks
{
    public static class FlaskRegistrationSampler
    {
        public static FlaskRegistration Sample(FlaskType type, int numberOrPercent)
        {
            ResolutionType resolution = InteropHelper.GetScreenResolution();

            return type switch
            {
                FlaskType.HP => SampleTopOnly(FlaskPoints.HpAt(resolution, numberOrPercent)),
                FlaskType.MP => SampleTopOnly(FlaskPoints.MpAt(resolution, numberOrPercent)),
                FlaskType.Utility => SampleUtility(resolution, numberOrPercent),
                FlaskType.Tincture => SampleTopOnly(TopOf(FlaskPoints.TinctureAt(resolution, numberOrPercent))),
                _ => throw new NotSupportedException("Unsupported flask type."),
            };
        }

        private static FlaskRegistration SampleUtility(ResolutionType resolution, int number)
        {
            (int x, int y)[] points = FlaskPoints.UtilitySamples(resolution, number);
            var samples = new int[points.Length];
            using var capture = new ScreenPixelCapture();
            for (int i = 0; i < points.Length; i++)
                samples[i] = capture.GetColorAt(points[i].x, points[i].y).ToArgb();

            return new FlaskRegistration
            {
                TopArgb = samples[0],
                BottomArgb = Color.Empty.ToArgb(),
                SampleArgb = samples,
            };
        }

        private static FlaskRegistration SampleTopOnly((int x, int y) point)
        {
            Color top = InteropHelper.GetColorAt(point.x, point.y);
            return new FlaskRegistration { TopArgb = top.ToArgb(), BottomArgb = Color.Empty.ToArgb() };
        }

        private static (int x, int y) TopOf((int x, int y, int bottomX, int bottomY) slot) =>
            (slot.x, slot.y);
    }
}

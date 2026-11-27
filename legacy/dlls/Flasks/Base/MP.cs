using System.Drawing;
using PoE.dlls.Automation;
using PoE.dlls.Flasks;
using PoE.dlls.InteropServices;
using Poss.Win.Automation.Input;

namespace PoE.dlls.Flasks.Base
{
    internal class MP : IFlask
    {
        public Flask Flask { get; set; }
        public InputSimulator Input => _inputHost.Simulator;

        private readonly InputSimulatorHost _inputHost;
        private readonly FlaskTiming _timing;
        private readonly bool _matchEmptyColor;
        private readonly int _emptyRgb;
        private bool _shouldDrink;

        public MP(InputSimulatorHost inputHost, string key, int percent, FlaskTiming timing, FlaskRegistration? saved = null)
        {
            _inputHost = inputHost;
            _timing = timing;

            ResolutionType resolution = InteropHelper.GetScreenResolution();
            var (x, y) = FlaskPoints.MpAt(resolution, percent);

            Color pixel;
            if (resolution == ResolutionType.FullHD)
            {
                _matchEmptyColor = true;
                _emptyRgb = HpMpEmptyColumns.Mana.EmptyRgb(percent);
                pixel = HpMpEmptyColumns.Mana.EmptyColor(percent);
            }
            else
            {
                pixel = saved is not null ? saved.TopColor : InteropHelper.GetColorAt(x, y);
            }

            Flask = new Flask(FlaskType.MP, x, y, pixel, key);
        }

        public bool IsReady => true;

        public void UpdateReadiness(ScreenPixelCapture capture)
        {
            Color live = capture.GetColorAt(Flask.X, Flask.Y);
            _shouldDrink = _matchEmptyColor
                ? HpMpEmptyColumn.Matches(live, _emptyRgb)
                : live != Flask.Top;
        }

        public async Task Drink(CancellationToken cancellationToken)
        {
            if (Flask.LastUsed + _timing.HpMpCooldown > DateTimeOffset.Now)
                return;

            if (!_shouldDrink)
                return;

            Input.Send(Flask.Key + " Down");
            await Task.Delay(_timing.KeyPressDelay, cancellationToken).ConfigureAwait(false);
            Input.Send(Flask.Key + " Up");
            await Task.Delay(_timing.KeyPressDelay, cancellationToken).ConfigureAwait(false);

            Flask.LastUsed = DateTimeOffset.Now;
        }
    }
}

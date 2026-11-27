using System.Drawing;
using PoE.dlls.Automation;
using PoE.dlls.Flasks;
using PoE.dlls.InteropServices;
using Poss.Win.Automation.Input;

namespace PoE.dlls.Flasks.Base
{
    internal class Tincture : IFlask
    {
        public Flask Flask { get; set; }
        public InputSimulator Input => _inputHost.Simulator;

        private readonly InputSimulatorHost _inputHost;
        private readonly FlaskTiming _timing;
        private bool _isReady;

        public Tincture(InputSimulatorHost inputHost, string key, int number, FlaskTiming timing, FlaskRegistration? saved = null)
        {
            _inputHost = inputHost;
            _timing = timing;

            ResolutionType resolution = InteropHelper.GetScreenResolution();
            var (x, y, bottomX, bottomY) = FlaskPoints.TinctureAt(resolution, number);

            Color top = saved is not null
                ? saved.TopColor
                : InteropHelper.GetColorAt(x, y);

            Flask = new Flask(
                FlaskType.Tincture,
                x,
                y,
                bottomX,
                bottomY,
                top,
                FlaskDualPixelReadiness.TinctureCooldownBottomColor,
                key);
        }

        public bool IsReady => _isReady;

        public void UpdateReadiness(ScreenPixelCapture capture) =>
            _isReady = FlaskDualPixelReadiness.TinctureIsReady(
                capture.GetColorAt(Flask.X, Flask.Y),
                capture.GetColorAt(Flask.X_Bottom, Flask.Y_Bottom),
                Flask.Top);

        public async Task Drink(CancellationToken cancellationToken)
        {
            if (Flask.LastUsed + _timing.TinctureCooldown > DateTimeOffset.Now)
                return;

            if (!_isReady)
                return;

            Input.Send(Flask.Key + " Down");
            await Task.Delay(_timing.KeyPressDelay, cancellationToken).ConfigureAwait(false);
            Input.Send(Flask.Key + " Up");
            await Task.Delay(_timing.KeyPressDelay, cancellationToken).ConfigureAwait(false);

            Flask.LastUsed = DateTimeOffset.Now;
        }
    }
}

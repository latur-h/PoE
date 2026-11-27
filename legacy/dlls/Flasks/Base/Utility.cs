using System.Drawing;
using PoE.dlls.Automation;
using PoE.dlls.Flasks;
using PoE.dlls.InteropServices;
using Poss.Win.Automation.Input;

namespace PoE.dlls.Flasks.Base
{
    internal class Utility : IFlask
    {
        public Flask Flask { get; set; }
        public InputSimulator Input => _inputHost.Simulator;

        private readonly InputSimulatorHost _inputHost;
        private readonly FlaskTiming _timing;
        private readonly (int X, int Y)[] _samples;
        private readonly Color[] _registered;
        private readonly Color[] _live;
        private bool _isReady;

        public Utility(InputSimulatorHost inputHost, string key, int number, FlaskTiming timing, FlaskRegistration? saved = null)
        {
            _inputHost = inputHost;
            _timing = timing;

            ResolutionType resolution = InteropHelper.GetScreenResolution();
            var (x, y, bottomX, bottomY) = FlaskPoints.UtilityAt(resolution, number);
            _samples = FlaskPoints.UtilitySamples(resolution, number);
            _registered = new Color[_samples.Length];
            _live = new Color[_samples.Length];

            if (saved?.SampleArgb is { Length: > 0 } stored && stored.Length == _samples.Length)
            {
                for (int i = 0; i < stored.Length; i++)
                    _registered[i] = FlaskRegistration.ToColor(stored[i]);
            }
            else
            {
                using var capture = new ScreenPixelCapture();
                for (int i = 0; i < _samples.Length; i++)
                    _registered[i] = capture.GetColorAt(_samples[i].X, _samples[i].Y);
            }

            Flask = new Flask(
                FlaskType.Utility,
                x,
                y,
                bottomX,
                bottomY,
                _registered[0],
                FlaskDualPixelReadiness.UtilityEffectBottomColor,
                key);
        }

        public bool IsReady => _isReady;

        public void UpdateReadiness(ScreenPixelCapture capture)
        {
            for (int i = 0; i < _samples.Length; i++)
                _live[i] = capture.GetColorAt(_samples[i].X, _samples[i].Y);

            _isReady = FlaskDualPixelReadiness.UtilityIsReady(
                _live,
                capture.GetColorAt(Flask.X_Bottom, Flask.Y_Bottom),
                _registered);
        }

        public async Task Drink(CancellationToken cancellationToken)
        {
            if (Flask.LastUsed + _timing.UtilityCooldown > DateTimeOffset.Now)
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

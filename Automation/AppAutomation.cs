using System.Runtime.InteropServices;
using System.Windows;
using Poss.Win.Automation.Common.Structs;
using Poss.Win.Automation.GlobalHotKeys;

namespace PoE.Automation;

public sealed class AppAutomation : IDisposable
{
    public const string CoordinateHotkeyId = "Gambler get coordinates";

    private readonly GlobalHotKeyManager _hotkeys = new();
    private readonly HashSet<string> _boundHotkeys = new(StringComparer.Ordinal);
    private bool _hotkeysStarted;
    private bool _coordinateRegistered;
    private bool _disposed;
    private object? _armed;
    private Action<int, int>? _write;
    private Action? _showIdle;

    public AppAutomation()
    {
        Input = new InputSimulatorHost();
    }

    public InputSimulatorHost Input { get; }

    public void Start(string? processName, string? coordinateKey)
    {
        Input.Configure(processName);
        if (!_hotkeysStarted)
        {
            _hotkeys.Start();
            _hotkeysStarted = true;
        }

        SetCoordinateKey(coordinateKey);
    }

    public void SetCoordinateKey(string? sendKey)
    {
        if (string.IsNullOrWhiteSpace(sendKey) || !KeyStroke.TryParse(sendKey, out _))
            return;

        if (_coordinateRegistered)
        {
            _hotkeys.Change(CoordinateHotkeyId, sendKey);
            return;
        }

        _hotkeys.Register(CoordinateHotkeyId, OnCoordinate, sendKey);
        _coordinateRegistered = true;
        _boundHotkeys.Add(CoordinateHotkeyId);
    }

    public void BindHotkey(string id, Func<Task> action, string keys)
    {
        if (_boundHotkeys.Contains(id))
        {
            _hotkeys.Change(id, keys);
            return;
        }

        _hotkeys.Register(id, action, keys);
        _boundHotkeys.Add(id);
    }

    public void UnbindHotkey(string id)
    {
        if (!_boundHotkeys.Remove(id))
            return;
        _hotkeys.Unregister(id);
    }

    public bool IsArmed(object token) => ReferenceEquals(_armed, token);

    public void Arm(object token, Action<int, int> write, Action showArmed, Action showIdle)
    {
        Disarm();
        _armed = token;
        _write = write;
        _showIdle = showIdle;
        showArmed();
    }

    public void Disarm()
    {
        var idle = _showIdle;
        _armed = null;
        _write = null;
        _showIdle = null;
        idle?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_hotkeysStarted)
            _hotkeys.Stop();
        _hotkeys.Dispose();
    }

    private Task OnCoordinate()
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || _write == null)
            return Task.CompletedTask;

        if (dispatcher.CheckAccess())
            Apply();
        else
            dispatcher.Invoke(Apply);

        return Task.CompletedTask;
    }

    private void Apply()
    {
        if (_write == null)
            return;
        if (!GetCursorPos(out var point))
            return;

        var write = _write;
        Disarm();
        write(point.X, point.Y);
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out CursorPoint point);

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorPoint
    {
        public int X;
        public int Y;
    }
}

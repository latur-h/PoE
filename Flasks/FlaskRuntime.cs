using PoE.Config;
using PoE.dlls.Flasks;
using PoE.dlls.Flasks.Base;
using PoE.dlls.Settings;

namespace PoE.Flasks;

public sealed class FlaskRuntime : IDisposable
{
    public const string RegisterHotkeyId = "Register Flask";
    public const string DrinkHotkeyId = "Drink Flask";
    public const string StopHotkeyId = "Stop Drinking";

    private readonly PoE.dlls.Automation.InputSimulatorHost _input = new();
    private readonly FlaskManager _manager;
    private readonly HashSet<string> _bound = new(StringComparer.Ordinal);
    private UserConfig? _config;
    private bool _disposed;

    public FlaskRuntime()
    {
        _manager = new FlaskManager(_input);
        _manager.DrinkingStateChanged += () => App.Macros.RefreshStatus();
    }

    public bool IsDrinking => _manager.IsDrinking;

    public void Start(UserConfig config)
    {
        _config = config;
        _input.Configure(config.InputProcessName);
        ApplyTiming();
        Restore();
        Bind(RegisterHotkeyId, config.FlaskControls?.RegisterKey, OnRegister);
        Bind(DrinkHotkeyId, config.FlaskControls?.DrinkKey, OnDrink);
        Bind(StopHotkeyId, config.FlaskControls?.StopKey, OnStop);
    }

    public void ConfigureProcess(string? processName) => _input.Configure(processName);

    public void ApplyTiming()
    {
        if (_config?.FlaskControls == null)
            return;
        _manager.ApplySettings(ToControls(_config.FlaskControls));
    }

    public void Reload()
    {
        if (_config == null)
            return;
        _manager.Flush();
        if (_config.Flasks.Values.Any(flask => flask.IsRegistered))
            RegisterAll(captureColors: false);
        else
            App.Macros.RefreshStatus();
    }

    public void SetRegisterKey(string sendKey) => Bind(RegisterHotkeyId, sendKey, OnRegister);

    public void SetDrinkKey(string sendKey) => Bind(DrinkHotkeyId, sendKey, OnDrink);

    public void SetStopKey(string sendKey) => Bind(StopHotkeyId, sendKey, OnStop);

    public bool TryGetReady(string slot, out bool ready)
    {
        if (_manager.TryGetSlotRuntime(slot, out var runtime))
        {
            ready = runtime.IsReady;
            return true;
        }

        ready = false;
        return false;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _manager.Stop();
        foreach (var id in _bound)
            App.Automation.UnbindHotkey(id);
        _bound.Clear();
    }

    private Task OnRegister()
    {
        try
        {
            RegisterAll(captureColors: true);
        }
        catch (NotSupportedException)
        {
        }

        return Task.CompletedTask;
    }

    private Task OnDrink()
    {
        ApplyTiming();
        return _manager.DrinkFlasks();
    }

    private Task OnStop()
    {
        _manager.Stop();
        return Task.CompletedTask;
    }

    private void Restore()
    {
        if (_config?.Flasks == null || !_config.Flasks.Values.Any(flask => flask.IsRegistered))
            return;
        RegisterAll(captureColors: false);
    }

    private void RegisterAll(bool captureColors)
    {
        if (_config == null)
            return;

        _manager.Flush();
        foreach (var slot in new[] { "1", "2", "3", "4", "5" })
            RegisterSlot(slot, captureColors);
        App.Macros.RefreshStatus();
    }

    private void RegisterSlot(string slot, bool captureColors)
    {
        if (_config?.Flasks == null || !_config.Flasks.TryGetValue(slot, out var flask) || !flask.Active)
            return;
        if (!Enum.TryParse<FlaskType>(flask.FlaskType, true, out var type))
            return;

        var number = type is FlaskType.HP or FlaskType.MP ? flask.Percent : int.Parse(slot);
        FlaskRegistration? saved = null;
        if (captureColors)
        {
            saved = FlaskRegistrationSampler.Sample(type, number);
            flask.IsRegistered = true;
            flask.RegisteredTopArgb = saved.TopArgb;
            flask.RegisteredBottomArgb = saved.BottomArgb;
            flask.RegisteredSampleArgb = saved.SampleArgb.Length == 0 ? [] : [.. saved.SampleArgb];
            UserConfigFile.UpdateFlaskRegistration(slot, flask);
        }
        else if (flask.IsRegistered)
        {
            saved = new FlaskRegistration
            {
                TopArgb = flask.RegisteredTopArgb,
                BottomArgb = flask.RegisteredBottomArgb,
                SampleArgb = flask.RegisteredSampleArgb is null ? [] : [.. flask.RegisteredSampleArgb],
            };
        }

        var key = string.IsNullOrWhiteSpace(flask.Key) ? slot : flask.Key;
        _manager.RegisterFlask(slot, type, number, key, saved);
    }

    private void Bind(string id, string? key, Func<Task> action)
    {
        if (string.IsNullOrWhiteSpace(key) || !PoE.Automation.KeyBinding.TryResolveStored(key, out var send, out _))
            return;
        try
        {
            App.Automation.BindHotkey(id, action, send);
            _bound.Add(id);
        }
        catch (ArgumentException)
        {
        }
    }

    private static UIFlaskControls ToControls(FlaskControlsConfig controls) => new()
    {
        RegisterKey = controls.RegisterKey,
        DrinkKey = controls.DrinkKey,
        StopKey = controls.StopKey,
        Delay = controls.Delay,
        KeyPressDelay = controls.KeyPressDelay,
        HpMpCooldown = controls.HpMpCooldown,
        UtilityCooldown = controls.UtilityCooldown,
        TinctureCooldown = controls.TinctureCooldown,
    };
}

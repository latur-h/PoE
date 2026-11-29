using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Threading;
using PoE.Automation;
using PoE.Config;
using PoE.Overlay;
using PoE.dlls.Automation;
using PoE.dlls.KeyBindings;
using PoE.dlls.Macros;
using PoE.dlls.Settings.Macros;

namespace PoE.Macros;

public sealed class MacroRuntime : IDisposable
{
    private const string EnableHotkeyId = "Macros enable";
    private const string ToggleHotkeyPrefix = "Macro toggle ";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private readonly PoE.dlls.Automation.InputSimulatorHost _input = new();
    private readonly List<string> _toggleIds = [];
    private MacroEngine? _engine;
    private ForegroundWindowMonitor? _foreground;
    private StatusOverlayWindow? _overlay;
    private UserConfig? _config;
    private bool _enableBound;
    private bool _disposed;
    private bool _applying;

    public MacroRuntime()
    {
        Settings = new MacroSettings();
    }

    public event Action? Changed;

    public MacroSettings Settings { get; private set; }

    public void Start(UserConfig config)
    {
        _config = config;
        Settings = LoadSettings();
        _input.Configure(config.InputProcessName);
        _engine = new MacroEngine(_input);
        _engine.SettingsChanged += () => RunOnUi(OnEngineChanged);
        _engine.ApplySettings(MacroRuntimeSettingsBuilder.Build(Settings));
        _engine.Start();
        BindHotkeys();

        try
        {
            _foreground = new ForegroundWindowMonitor();
            _foreground.ForegroundChanged += () => RunOnUi(RefreshOverlay);
            _foreground.Start();
        }
        catch (InvalidOperationException)
        {
            _foreground = null;
        }

        RefreshOverlay();
    }

    public void SetFeatureEnabled(bool enabled)
    {
        if (_engine == null || _engine.FeatureEnabled == enabled)
            return;
        _engine.SetFeatureEnabled(enabled);
    }

    public void SetOverlayEnabled(bool enabled)
    {
        if (Settings.OverlayEnabled == enabled)
            return;
        Settings.OverlayEnabled = enabled;
        Persist();
        RefreshOverlay();
    }

    public void SetOverlayCorner(MacroOverlayCorner corner)
    {
        if (Settings.OverlayCorner == corner)
            return;
        Settings.OverlayCorner = corner;
        Persist();
        RefreshOverlay();
    }

    public void SetEnableKey(string sendKey)
    {
        if (string.Equals(Settings.EnableKey, sendKey, StringComparison.Ordinal))
            return;
        Settings.EnableKey = sendKey;
        BindEnableHotkey();
        Persist();
    }

    public void SetActiveProfile(string name)
    {
        if (string.Equals(Settings.ActiveBuildProfileName, name, StringComparison.OrdinalIgnoreCase))
            return;
        Settings.ActiveBuildProfileName = name;
        Apply();
        Persist();
        Changed?.Invoke();
    }

    public void SetTriggerActive(MacroTrigger trigger, bool active)
    {
        if (_applying || trigger.Active == active)
            return;
        trigger.Active = active;
        Apply();
        Persist();
        Changed?.Invoke();
    }

    public MacroTrigger AddTrigger(MacroProfile profile)
    {
        profile.Triggers ??= [];
        var trigger = new MacroTrigger();
        profile.Triggers.Add(trigger);
        Apply();
        UserConfigFile.UpsertMacroTrigger(profile.Name, IsGlobal(profile), trigger);
        Changed?.Invoke();
        return trigger;
    }

    public void CommitTriggers(IEnumerable<(MacroProfile Profile, MacroTrigger Trigger)> rows)
    {
        var list = rows.ToList();
        if (list.Count == 0)
            return;
        Apply();
        foreach (var (profile, trigger) in list)
            UserConfigFile.UpsertMacroTrigger(profile.Name, IsGlobal(profile), trigger);
    }

    private static bool IsGlobal(MacroProfile profile) =>
        string.Equals(profile.Name, MacroProfile.GlobalName, StringComparison.OrdinalIgnoreCase);

    public void ConfigureProcess(string? processName) => _input.Configure(processName);

    public void RefreshStatus() => RunOnUi(RefreshOverlay);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _engine?.Stop();
        _foreground?.Dispose();
        UnbindHotkeys();
        if (_overlay != null)
        {
            _overlay.Close();
            _overlay = null;
        }
    }

    private void Apply()
    {
        _applying = true;
        try
        {
            _engine?.ApplySettings(MacroRuntimeSettingsBuilder.Build(Settings));
            BindHotkeys();
            RefreshOverlay();
        }
        finally
        {
            _applying = false;
        }
    }

    private void OnEngineChanged()
    {
        if (_engine == null)
            return;
        Settings.FeatureEnabled = _engine.FeatureEnabled;
        foreach (var (_, trigger) in MacroSettingsHelper.EnumerateTriggers(Settings, includeGlobal: true, includeActiveBuild: true))
        {
            var resolved = _engine.FindTrigger(trigger.Id);
            if (resolved != null)
                trigger.Active = resolved.Active;
        }

        Persist();
        Changed?.Invoke();
        RefreshOverlay();
    }

    private void BindHotkeys()
    {
        BindEnableHotkey();
        foreach (var id in _toggleIds)
            App.Automation.UnbindHotkey(id);
        _toggleIds.Clear();

        if (_engine == null)
            return;

        foreach (var (_, trigger) in MacroSettingsHelper.EnumerateTriggers(Settings, includeGlobal: true, includeActiveBuild: true))
        {
            if (string.IsNullOrWhiteSpace(trigger.ToggleKey))
                continue;
            if (!KeyBindingHelper.TryResolveStored(trigger.ToggleKey, out _, out _))
                continue;

            var id = ToggleHotkeyPrefix + trigger.Id;
            var triggerId = trigger.Id;
            try
            {
                App.Automation.BindHotkey(id, () =>
                {
                    if (_engine == null || !_engine.IsGameForeground())
                        return Task.CompletedTask;
                    var resolved = _engine.FindTrigger(triggerId);
                    if (resolved != null)
                        _engine.ToggleTriggerActive(resolved);
                    return Task.CompletedTask;
                }, ToggleBinding(trigger.ToggleKey));
                _toggleIds.Add(id);
            }
            catch (ArgumentException)
            {
            }
        }
    }

    private void BindEnableHotkey()
    {
        var key = KeyBindingHelper.TryResolveStored(Settings.EnableKey, out var sendKey, out _)
            ? sendKey
            : "F9";
        try
        {
            if (_enableBound)
            {
                App.Automation.BindHotkey(EnableHotkeyId, OnEnableHotkey, key);
                return;
            }

            App.Automation.BindHotkey(EnableHotkeyId, OnEnableHotkey, key);
            _enableBound = true;
        }
        catch (ArgumentException)
        {
        }
    }

    private Task OnEnableHotkey()
    {
        if (_engine == null || !_engine.IsGameForeground())
            return Task.CompletedTask;
        _engine.ToggleFeatureEnabled();
        return Task.CompletedTask;
    }

    private void RefreshOverlay()
    {
        if (_disposed || _engine == null || _config == null)
            return;
        if (!Settings.OverlayEnabled || !_engine.IsGameForeground())
        {
            _overlay?.Hide();
            return;
        }

        var lines = BuildLines();
        if (lines.Count == 0)
        {
            _overlay?.Hide();
            return;
        }

        _overlay ??= new StatusOverlayWindow();
        _overlay.ShowRows(lines, Settings.OverlayCorner);
    }

    private List<OverlayLine> BuildLines()
    {
        var lines = new List<OverlayLine>();
        var macros = new List<OverlayLine>();
        var enabled = _engine?.FeatureEnabled == true;
        foreach (var (profile, trigger) in MacroSettingsHelper.EnumerateTriggers(Settings, includeGlobal: true, includeActiveBuild: true))
        {
            var runtime = _engine?.FindTrigger(trigger.Id);
            var on = enabled && runtime?.Active == true;
            macros.Add(new OverlayLine(on ? OverlayLineKind.On : OverlayLineKind.Off, FormatMacro(profile, trigger)));
        }

        if (macros.Count > 0)
        {
            lines.Add(new OverlayLine(OverlayLineKind.Section, "Macros"));
            lines.AddRange(macros);
        }

        var flasks = BuildFlaskLines();
        if (flasks.Count > 0)
        {
            lines.Add(new OverlayLine(OverlayLineKind.Section, "Flasks"));
            lines.AddRange(flasks);
        }

        return lines;
    }

    private List<OverlayLine> BuildFlaskLines()
    {
        var lines = new List<OverlayLine>();
        if (_config == null)
            return lines;

        foreach (var slot in new[] { "1", "2", "3", "4", "5" })
        {
            if (!_config.Flasks.TryGetValue(slot, out var flask) || !flask.Active)
                continue;

            var key = "—";
            if (KeyBinding.TryResolveStored(flask.Key, out _, out var display))
                key = display;
            else if (!string.IsNullOrWhiteSpace(flask.Key))
                key = flask.Key.Trim();

            var type = string.IsNullOrWhiteSpace(flask.FlaskType) ? "—" : flask.FlaskType;
            if (type is "HP" or "MP")
                type += $" {flask.Percent}%";

            if (!flask.IsRegistered)
            {
                lines.Add(new OverlayLine(OverlayLineKind.Warning, $"Flask {slot} · {type} · {key} · Not reg"));
                continue;
            }

            var drinking = App.Flasks.IsDrinking;
            var ready = App.Flasks.TryGetReady(slot, out var isReady) && isReady;
            var dual = type.StartsWith("Utility", StringComparison.OrdinalIgnoreCase)
                || type.StartsWith("Tincture", StringComparison.OrdinalIgnoreCase);
            if (!drinking)
            {
                lines.Add(new OverlayLine(OverlayLineKind.Off, $"Flask {slot} · {type} · {key} · Reg · Idle"));
                continue;
            }

            if (dual && !ready)
            {
                var state = type.StartsWith("Tincture", StringComparison.OrdinalIgnoreCase) ? "Cooldown" : "Effect on";
                lines.Add(new OverlayLine(OverlayLineKind.Off, $"Flask {slot} · {type} · {key} · Reg · {state}"));
                continue;
            }

            var live = dual ? "Ready" : "Drinking";
            lines.Add(new OverlayLine(ready || !dual ? OverlayLineKind.On : OverlayLineKind.Off, $"Flask {slot} · {type} · {key} · Reg · {live}"));
        }

        return lines;
    }

    private static string FormatMacro(MacroProfile profile, MacroTrigger trigger)
    {
        var key = "—";
        if (KeyBindingHelper.TryResolveStored(trigger.TriggerKey, out _, out var display))
            key = display;
        else if (!string.IsNullOrWhiteSpace(trigger.TriggerKey))
            key = trigger.TriggerKey.Trim();

        var prefix = string.Equals(profile.Name, MacroProfile.GlobalName, StringComparison.OrdinalIgnoreCase)
            ? ""
            : $"[{profile.Name}] ";
        return $"{prefix}{key} · {trigger.Behavior}";
    }

    private void Persist()
    {
        var triggers = MacroSettingsHelper.EnumerateAllTriggers(Settings)
            .Select(trigger => (trigger.Id, trigger.Active))
            .ToList();
        UserConfigFile.UpdateMacroState(
            Settings.FeatureEnabled,
            Settings.OverlayEnabled,
            (int)Settings.OverlayCorner,
            Settings.EnableKey ?? "",
            Settings.ActiveBuildProfileName ?? "",
            triggers);
    }

    private void UnbindHotkeys()
    {
        if (_enableBound)
        {
            App.Automation.UnbindHotkey(EnableHotkeyId);
            _enableBound = false;
        }

        foreach (var id in _toggleIds)
            App.Automation.UnbindHotkey(id);
        _toggleIds.Clear();
    }

    private static MacroSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(UserConfigFile.FilePath))
                return new MacroSettings();
            if (JsonNode.Parse(File.ReadAllText(UserConfigFile.FilePath)) is not JsonObject root)
                return new MacroSettings();
            if (root["Macros"] is not JsonObject node)
                return new MacroSettings();
            var settings = node.Deserialize<MacroSettings>(JsonOptions) ?? new MacroSettings();
            Prepare(settings);
            return settings;
        }
        catch
        {
            return new MacroSettings();
        }
    }

    private static void Prepare(MacroSettings settings)
    {
        settings.GlobalProfile ??= new MacroProfile { Name = MacroProfile.GlobalName };
        settings.GlobalProfile.Name = MacroProfile.GlobalName;
        settings.GlobalProfile.Triggers ??= [];
        settings.BuildProfiles ??= [];
        foreach (var profile in settings.BuildProfiles)
            profile.Triggers ??= [];
        if (string.IsNullOrWhiteSpace(settings.ActiveBuildProfileName))
            settings.ActiveBuildProfileName = MacroProfile.GlobalName;
    }

    private static string ToggleBinding(string toggleKey)
    {
        var key = toggleKey.Trim();
        if (key.EndsWith(" Down", StringComparison.OrdinalIgnoreCase)
            || key.EndsWith(" Up", StringComparison.OrdinalIgnoreCase)
            || key.EndsWith(" Press", StringComparison.OrdinalIgnoreCase))
            return key;
        return $"{key} Down";
    }

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
    }
}

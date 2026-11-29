using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PoE.Automation;
using PoE.Config;
using PoE.Macros;
using PoE.dlls.Settings.Macros;

namespace PoE.Pages;

public partial class MacrosPage : UserControl
{
    private readonly MacroRuntime _runtime;
    private readonly List<MacroProfile> _profiles = [];
    private readonly HashSet<MacroRowView> _dirty = [];
    private bool _loading = true;
    private int _saveTicket;

    public MacrosPage(UserConfig config)
    {
        InitializeComponent();
        _ = config;
        _runtime = App.Macros;
        _runtime.Changed += OnRuntimeChanged;
        Unloaded += (_, _) => FlushRows();
        LoadHeader();
        _loading = false;
    }

    private void LoadHeader()
    {
        var macros = _runtime.Settings;
        EnableKey.Text = macros.EnableKey;
        FeatureEnabled.IsChecked = macros.FeatureEnabled;
        OverlayEnabled.IsChecked = macros.OverlayEnabled;
        CornerBox.SelectedIndex = Math.Clamp((int)macros.OverlayCorner, 0, 3);
        FillProfiles();
    }

    private void FillProfiles()
    {
        var macros = _runtime.Settings;
        var selected = ProfileBox.SelectedIndex;
        _profiles.Clear();
        ProfileBox.Items.Clear();
        if (macros.GlobalProfile != null)
            _profiles.Add(macros.GlobalProfile);
        if (macros.BuildProfiles != null)
            _profiles.AddRange(macros.BuildProfiles);

        foreach (var profile in _profiles)
            ProfileBox.Items.Add(string.IsNullOrWhiteSpace(profile.Name) ? "Default" : profile.Name);

        var active = macros.ActiveBuildProfileName;
        var index = _profiles.FindIndex(profile => string.Equals(profile.Name, active, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            index = selected >= 0 && selected < _profiles.Count ? selected : (_profiles.Count > 0 ? 0 : -1);
        ProfileBox.SelectedIndex = index;
    }

    private void OnRuntimeChanged()
    {
        _loading = true;
        FeatureEnabled.IsChecked = _runtime.Settings.FeatureEnabled;
        ShowTriggers();
        _loading = false;
    }

    private void EnableKey_Captured(object sender, RoutedEventArgs e)
    {
        if (KeyBinding.TryResolveStored(EnableKey.Text, out var send, out _))
            _runtime.SetEnableKey(send);
    }

    private void FeatureEnabled_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;
        _runtime.SetFeatureEnabled(FeatureEnabled.IsChecked == true);
    }

    private void OverlayEnabled_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;
        _runtime.SetOverlayEnabled(OverlayEnabled.IsChecked == true);
    }

    private void CornerBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CornerBox.SelectedIndex < 0)
            return;
        var corner = CornerBox.SelectedIndex switch
        {
            1 => MacroOverlayCorner.TopRight,
            2 => MacroOverlayCorner.BottomLeft,
            3 => MacroOverlayCorner.BottomRight,
            _ => MacroOverlayCorner.TopLeft,
        };
        _runtime.SetOverlayCorner(corner);
    }

    private void ProfileBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading && ProfileBox.SelectedIndex > 0 && ProfileBox.SelectedIndex < _profiles.Count)
            _runtime.SetActiveProfile(_profiles[ProfileBox.SelectedIndex].Name);
        else if (!_loading && ProfileBox.SelectedIndex == 0)
            _runtime.SetActiveProfile(MacroProfile.GlobalName);

        ShowTriggers();
    }

    private void AddMacro_Click(object sender, RoutedEventArgs e)
    {
        var index = ProfileBox.SelectedIndex;
        if (index < 0 || index >= _profiles.Count)
            return;
        FlushRows();
        _runtime.AddTrigger(_profiles[index]);
    }

    private void OnRowEdited(MacroRowView row, bool immediate)
    {
        _dirty.Add(row);
        if (immediate)
        {
            FlushRows();
            return;
        }

        var ticket = ++_saveTicket;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (ticket != _saveTicket)
                return;
            FlushRows();
        });
    }

    private void FlushRows()
    {
        _saveTicket++;
        if (_dirty.Count == 0)
            return;
        var rows = _dirty.ToList();
        _dirty.Clear();
        _runtime.CommitTriggers(rows.Select(row => (row.Profile, row.Trigger)));
    }

    private void ShowTriggers()
    {
        FlushRows();
        var index = ProfileBox.SelectedIndex;
        var profile = index >= 0 && index < _profiles.Count ? _profiles[index] : null;
        var triggers = profile?.Triggers ?? [];
        TriggerList.ItemsSource = triggers.Select(trigger =>
        {
            var row = new MacroRowView(_runtime, profile!, trigger);
            row.Edited = OnRowEdited;
            return row;
        }).ToList();
    }
}

public sealed class MacroRowView : INotifyPropertyChanged
{
    private readonly MacroRuntime _runtime;
    private readonly MacroTrigger _trigger;
    private string _displayTrigger;
    private bool _triggerKeyValid = true;

    public MacroRowView(MacroRuntime runtime, MacroProfile profile, MacroTrigger trigger)
    {
        _runtime = runtime;
        Profile = profile;
        _trigger = trigger;
        if (KeyBinding.TryResolveStored(trigger.TriggerKey, out var send, out var display))
        {
            _trigger.TriggerKey = send;
            _displayTrigger = display;
            _triggerKeyValid = true;
        }
        else
        {
            _displayTrigger = trigger.TriggerKey ?? "";
            _triggerKeyValid = string.IsNullOrWhiteSpace(trigger.TriggerKey);
        }
    }

    public MacroProfile Profile { get; }

    public MacroTrigger Trigger => _trigger;

    public IReadOnlyList<string> Behaviors { get; } = Enum.GetNames<MacroBehavior>();

    public Action<MacroRowView, bool>? Edited { get; set; }

    public bool Active
    {
        get => _trigger.Active;
        set
        {
            if (_trigger.Active == value)
                return;
            _runtime.SetTriggerActive(_trigger, value);
            OnPropertyChanged();
        }
    }

    public string DisplayTrigger => _displayTrigger;

    public bool TriggerKeyValid => _triggerKeyValid;

    public void ApplyTriggerKey(string send, string display)
    {
        _displayTrigger = display;
        _triggerKeyValid = true;
        OnPropertyChanged(nameof(DisplayTrigger));
        OnPropertyChanged(nameof(TriggerKeyValid));
        if (_trigger.TriggerKey == send)
            return;
        _trigger.TriggerKey = send;
        Edited?.Invoke(this, true);
    }

    public string FireSequence
    {
        get => _trigger.FireSequence;
        set
        {
            var next = value ?? "";
            if (next == _trigger.FireSequence)
                return;
            _trigger.FireSequence = next;
            OnPropertyChanged();
            Edited?.Invoke(this, false);
        }
    }

    public string Behavior
    {
        get => _trigger.Behavior.ToString();
        set
        {
            if (!Enum.TryParse<MacroBehavior>(value, out var behavior) || behavior == _trigger.Behavior)
                return;
            _trigger.Behavior = behavior;
            OnPropertyChanged();
            Edited?.Invoke(this, true);
        }
    }

    public string Delay
    {
        get => _trigger.KeyDelayMs.ToString(CultureInfo.InvariantCulture);
        set
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var delay) || delay < 0)
                return;
            if (delay == _trigger.KeyDelayMs)
                return;
            _trigger.KeyDelayMs = delay;
            OnPropertyChanged();
            Edited?.Invoke(this, false);
        }
    }

    public string Pixel => $"{_trigger.PixelX}, {_trigger.PixelY}";

    public string Color => _trigger.ExpectedColor;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

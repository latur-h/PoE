using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using PoE.Automation;
using PoE.Config;
using PoE.Macros;
using PoE.dlls.Settings.Macros;

namespace PoE.Pages;

public partial class MacrosPage : UserControl
{
    private readonly MacroRuntime _runtime;
    private readonly List<MacroProfile> _profiles = [];
    private bool _loading = true;

    public MacrosPage(UserConfig config)
    {
        InitializeComponent();
        _ = config;
        _runtime = App.Macros;
        _runtime.Changed += OnRuntimeChanged;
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

    private void ShowTriggers()
    {
        var index = ProfileBox.SelectedIndex;
        var triggers = index >= 0 && index < _profiles.Count
            ? _profiles[index].Triggers ?? []
            : [];
        TriggerList.ItemsSource = triggers.Select(trigger => new MacroRowView(_runtime, trigger)).ToList();
    }
}

public sealed class MacroRowView : INotifyPropertyChanged
{
    private readonly MacroRuntime _runtime;
    private readonly MacroTrigger _trigger;

    public MacroRowView(MacroRuntime runtime, MacroTrigger trigger)
    {
        _runtime = runtime;
        _trigger = trigger;
    }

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

    public string TriggerKey => _trigger.TriggerKey;

    public string FireSequence => _trigger.FireSequence;

    public string Behavior => _trigger.Behavior.ToString();

    public string Delay => _trigger.KeyDelayMs.ToString(CultureInfo.InvariantCulture);

    public string Pixel => $"{_trigger.PixelX}, {_trigger.PixelY}";

    public string Color => _trigger.ExpectedColor;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

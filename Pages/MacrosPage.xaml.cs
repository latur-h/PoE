using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using PoE.Automation;
using PoE.Config;

namespace PoE.Pages;

public partial class MacrosPage : UserControl
{
    private static readonly string[] Behaviors = ["Single", "Repeat", "Loop", "JE", "JNE"];
    private readonly List<MacroProfileConfig> _profiles = [];
    private readonly MacroSettingsConfig _macros;

    public MacrosPage(UserConfig config)
    {
        InitializeComponent();
        _macros = config.Macros ?? new MacroSettingsConfig();
        config.Macros = _macros;
        var macros = _macros;
        EnableKey.Text = macros.EnableKey;
        FeatureEnabled.IsChecked = macros.FeatureEnabled;
        OverlayEnabled.IsChecked = macros.OverlayEnabled;
        CornerBox.SelectedIndex = Math.Clamp(macros.OverlayCorner, 0, 3);

        if (macros.GlobalProfile != null)
            _profiles.Add(macros.GlobalProfile);
        if (macros.BuildProfiles != null)
            _profiles.AddRange(macros.BuildProfiles);

        foreach (var profile in _profiles)
            ProfileBox.Items.Add(string.IsNullOrWhiteSpace(profile.Name) ? "Default" : profile.Name);

        var active = macros.ActiveBuildProfileName;
        var index = _profiles.FindIndex(p => string.Equals(p.Name, active, StringComparison.OrdinalIgnoreCase));
        ProfileBox.SelectedIndex = index >= 0 ? index : (_profiles.Count > 0 ? 0 : -1);
    }

    private void EnableKey_Captured(object sender, RoutedEventArgs e)
    {
        if (KeyBinding.TryResolveStored(EnableKey.Text, out var send, out _))
            _macros.EnableKey = send;
    }

    private void ProfileBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var index = ProfileBox.SelectedIndex;
        var triggers = index >= 0 && index < _profiles.Count
            ? _profiles[index].Triggers ?? []
            : [];
        TriggerList.ItemsSource = triggers.Select(trigger => new MacroRowView(
            trigger.Active,
            trigger.TriggerKey,
            trigger.FireSequence,
            Behaviors[Math.Clamp(trigger.Behavior, 0, Behaviors.Length - 1)],
            trigger.KeyDelayMs.ToString(CultureInfo.InvariantCulture),
            $"{trigger.PixelX}, {trigger.PixelY}",
            trigger.ExpectedColor)).ToList();
    }
}

public sealed record MacroRowView(
    bool Active,
    string TriggerKey,
    string FireSequence,
    string Behavior,
    string Delay,
    string Pixel,
    string Color);

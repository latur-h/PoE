using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PoE.Config;
using PoE.dlls.GameData;
using PoE.dlls.Settings.Mods;
using PoE.GameData;

namespace PoE.Pages;

public partial class GamblePage : UserControl
{
    private static readonly (string Key, string Label)[] Modes =
    [
        ("Alt", "Alt"),
        ("Alt_Aug", "Alt + Aug"),
        ("Chromatic", "Chromatic"),
        ("Chaos", "Chaos"),
        ("Essence", "Essence"),
        ("Map", "Map"),
        ("MapT17", "Map T17"),
        ("MapExalt", "Map Exalt"),
        ("Harvest", "Harvest"),
        ("Eldritch", "Eldritch"),
    ];

    private static readonly string[] CraftRoles = ["None", "Required", "Optional", "Exclude"];
    private static readonly string[] MapRoles = ["None", "Stat", "Include", "Exclude"];
    private static readonly string[] Influences = ["Searing Exarch", "Eater of Worlds"];

    private static readonly Regex CompactStatRuleRegex = new(
        @"q\d+r\d+ps\d+",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex MoreStatRuleRegex = new(
        @".*?:\d+(?>;|$)",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex ModCountStatRuleRegex = new(
        @"^(?'kind'mods|affixes):(?'min'\d+);?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly ModifiersConfig _modifiers;
    private bool _filling;
    private string _modeKey = "Alt";

    public GamblePage(UserConfig config)
    {
        InitializeComponent();
        _modifiers = config.Modifiers ?? new ModifiersConfig();
        FillBulk(_modifiers.MapBulk ?? new MapBulkConfig());

        _filling = true;
        foreach (var mode in Modes)
            ModeBox.Items.Add(new ModeChoice(mode.Key, mode.Label));
        var index = Math.Clamp(_modifiers.GambleType, 0, Modes.Length - 1);
        ModeBox.SelectedIndex = index;
        _filling = false;
        ShowMode();
    }

    private void ModeBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || ModeBox.SelectedItem is not ModeChoice)
            return;
        ShowMode();
    }

    private void PresetBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || ModeBox.SelectedItem is not ModeChoice mode)
            return;
        ShowRules(mode.Key);
    }

    private void ShowMode()
    {
        if (ModeBox.SelectedItem is not ModeChoice mode)
            return;

        _modeKey = mode.Key;
        var map = mode.Key is "Map" or "MapT17" or "MapExalt";
        var chromatic = mode.Key == "Chromatic";
        var eldritch = mode.Key == "Eldritch";

        BulkCard.Visibility = map ? Visibility.Visible : Visibility.Collapsed;
        RoleColumn.Width = chromatic ? new GridLength(0) : new GridLength(140);
        RoleHeader.Visibility = chromatic ? Visibility.Collapsed : Visibility.Visible;
        TierHeader.Text = eldritch ? "Influence" : "Tier";

        var store = _modifiers.ModeStores != null && _modifiers.ModeStores.TryGetValue(mode.Key, out var found)
            ? found
            : null;
        var presets = store?.Presets ?? [];

        _filling = true;
        PresetBox.Items.Clear();
        foreach (var preset in presets)
            PresetBox.Items.Add(string.IsNullOrWhiteSpace(preset.Name) ? "Default" : preset.Name);
        var active = store?.ActivePresetName;
        var presetIndex = presets.FindIndex(p => string.Equals(p.Name, active, StringComparison.OrdinalIgnoreCase));
        PresetBox.SelectedIndex = presetIndex >= 0 ? presetIndex : (presets.Count > 0 ? 0 : -1);
        _filling = false;
        ShowRules(mode.Key);
    }

    private void ShowRules(string modeKey)
    {
        var store = _modifiers.ModeStores != null && _modifiers.ModeStores.TryGetValue(modeKey, out var found)
            ? found
            : null;
        var presets = store?.Presets ?? [];
        var index = PresetBox.SelectedIndex;
        var rules = index >= 0 && index < presets.Count ? presets[index].Rules ?? [] : [];

        var map = modeKey is "Map" or "MapT17" or "MapExalt";
        var chromatic = modeKey == "Chromatic";
        var eldritch = modeKey == "Eldritch";
        var roles = map ? MapRoles : CraftRoles;

        var roleWidth = chromatic ? new GridLength(0) : new GridLength(140);
        RulesList.ItemsSource = rules.Select(rule => new RuleLine(
            RoleWidth: roleWidth,
            ShowRole: !chromatic,
            Role: RoleOf(map, rule.Priority, rule.Content),
            RoleOptions: roles,
            ItemType: rule.ItemTypeFilter ?? "",
            ShowTier: !eldritch,
            Tier: rule.Tier.ToString(CultureInfo.InvariantCulture),
            ShowInfluence: eldritch,
            Influence: rule.EldritchInfluence switch
            {
                0 => Influences[0],
                1 => Influences[1],
                _ => null,
            },
            InfluenceOptions: Influences,
            Content: rule.Content ?? "",
            Source: rule)).ToList();
    }

    private void ContentBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox content)
            return;

        var row = FindAncestor<Grid>(content);
        var itemType = row?.Children.OfType<TextBox>().FirstOrDefault(box => Grid.GetColumn(box) == 1);
        ModContentSuggest.Attach(content, () => SuggestionStrategy(content, itemType));
    }

    private void ContentBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox { DataContext: RuleLine line } box)
            line.Source.Content = box.Text;
    }

    private IModSuggestionStrategy SuggestionStrategy(TextBox content, TextBox? itemType)
    {
        var filter = itemType?.Text;
        if (_modeKey == "Eldritch")
        {
            var influence = content.DataContext is RuleLine { Influence: "Eater of Worlds" }
                ? EldritchInfluence.EaterOfWorlds
                : EldritchInfluence.SearingExarch;
            return EldritchModSuggestionStrategy.For(influence, filter);
        }

        if (_modeKey is "Map" or "MapT17" or "MapExalt")
            return MapModSuggestionStrategy.Instance;

        return ItemModSuggestionStrategy.For(filter);
    }

    private static T? FindAncestor<T>(DependencyObject start) where T : DependencyObject
    {
        var current = VisualTreeHelper.GetParent(start);
        while (current != null && current is not T)
            current = VisualTreeHelper.GetParent(current);
        return current as T;
    }

    private void RecFirst_Click(object sender, RoutedEventArgs e) =>
        ArmBulk(RecFirst, (x, y) =>
        {
            var anchor = EnsureAnchor();
            anchor.X = x;
            anchor.Y = y;
            CellFirst.Text = anchor.Text;
            UpdateGridStatus();
        });

    private void RecLast_Click(object sender, RoutedEventArgs e) =>
        ArmBulk(RecLast, (x, y) =>
        {
            var end = EnsureEnd();
            end.X = x;
            end.Y = y;
            CellLast.Text = end.Text;
            UpdateGridStatus();
        });

    private void ArmBulk(Button button, Action<int, int> write)
    {
        var automation = App.Automation;
        if (automation.IsArmed(button))
        {
            automation.Disarm();
            return;
        }

        automation.Arm(
            button,
            write,
            () =>
            {
                button.Content = "...";
                button.Foreground = (Brush)FindResource("OffBrush");
            },
            () =>
            {
                button.Content = "Rec";
                button.ClearValue(Button.ForegroundProperty);
            });
    }

    private PointConfig EnsureAnchor()
    {
        _modifiers.MapBulk ??= new MapBulkConfig();
        return _modifiers.MapBulk.CellAnchor ??= new PointConfig();
    }

    private PointConfig EnsureEnd()
    {
        _modifiers.MapBulk ??= new MapBulkConfig();
        return _modifiers.MapBulk.CellEnd ??= new PointConfig();
    }

    private void UpdateGridStatus()
    {
        var anchor = _modifiers.MapBulk?.CellAnchor ?? new PointConfig();
        var end = _modifiers.MapBulk?.CellEnd ?? new PointConfig();
        var configured = anchor.X > 0 && anchor.Y > 0 && end.X > anchor.X && end.Y > anchor.Y;
        GridStatus.Text = configured ? $"Grid: {anchor.Text} to {end.Text}" : "Grid: not configured";
    }

    private void FillBulk(MapBulkConfig bulk)
    {
        BulkInventory.IsChecked = bulk.BulkInventory;
        CorruptOnSuccess.IsChecked = bulk.CorruptOnSuccess;
        EightMods.IsChecked = bulk.CorruptRequireEightMods;
        BrokenBox.SelectedIndex = Math.Clamp(bulk.BrokenMapDisposition, 0, 1);
        var anchor = bulk.CellAnchor ?? new PointConfig();
        var end = bulk.CellEnd ?? new PointConfig();
        CellFirst.Text = anchor.Text;
        CellLast.Text = end.Text;
        var configured = anchor.X > 0 && anchor.Y > 0 && end.X > anchor.X && end.Y > anchor.Y;
        GridStatus.Text = configured ? $"Grid: {anchor.Text} to {end.Text}" : "Grid: not configured";
        RefreshMs.Text = bulk.RefreshDelayMs.ToString(CultureInfo.InvariantCulture);
        FastEmpty.IsChecked = bulk.FastEmptyColorCheck;
        var slots = bulk.EmptySlotSignatures?.Count ?? 0;
        EmptyStatus.Text = slots > 0 ? $"Empty slots: {slots} registered" : "Empty slots: not registered";
    }

    private static string RoleOf(bool map, decimal priority, string? content)
    {
        if (priority <= -1)
            return "Exclude";
        if (priority >= 1)
            return map ? "Include" : "Required";
        if (priority > 0)
            return map ? "None" : "Optional";
        if (map && LooksLikeStat(content))
            return "Stat";
        return "None";
    }

    private static bool LooksLikeStat(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return false;
        var trimmed = content.Trim();
        return CompactStatRuleRegex.IsMatch(trimmed)
            || MoreStatRuleRegex.IsMatch(trimmed)
            || ModCountStatRuleRegex.IsMatch(trimmed);
    }

    private sealed record ModeChoice(string Key, string Label)
    {
        public override string ToString() => Label;
    }
}

public sealed record RuleLine(
    GridLength RoleWidth,
    bool ShowRole,
    string Role,
    IReadOnlyList<string> RoleOptions,
    string ItemType,
    bool ShowTier,
    string Tier,
    bool ShowInfluence,
    string? Influence,
    IReadOnlyList<string> InfluenceOptions,
    string Content,
    PoE.Config.GambleRuleConfig Source);

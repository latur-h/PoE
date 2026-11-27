using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PoE.Config;
using PoE.dlls.GameData;
using PoE.dlls.Gamble;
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
    private readonly ModifiersConfig _modifiers;
    private bool _filling;
    private int _saveTicket;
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

        var index = ModeBox.SelectedIndex;
        if (index >= 0 && _modifiers.GambleType != index)
        {
            _modifiers.GambleType = index;
            UserConfigFile.UpdateGambleType(index);
        }

        ShowMode();
    }

    private void PresetBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || ModeBox.SelectedItem is not ModeChoice mode)
            return;
        RememberPreset(mode.Key);
        ShowRules(mode.Key);
    }

    private void RememberPreset(string modeKey)
    {
        if (_modifiers.ModeStores == null || !_modifiers.ModeStores.TryGetValue(modeKey, out var store))
            return;

        var presets = store.Presets;
        var index = PresetBox.SelectedIndex;
        if (presets == null || index < 0 || index >= presets.Count)
            return;

        var name = presets[index].Name ?? "";
        if (string.Equals(store.ActivePresetName, name, StringComparison.Ordinal))
            return;

        store.ActivePresetName = name;
        UserConfigFile.UpdateActivePreset(modeKey, name);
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
            roleWidth,
            !chromatic,
            map,
            eldritch,
            modeKey,
            roles,
            rule,
            CommitRules)).ToList();
        AddRule.IsEnabled = rules.Count < GambleModeLayout.MaxRules;
    }

    private void AddRule_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPreset() is not { } preset)
            return;
        preset.Rules ??= [];
        if (preset.Rules.Count >= GambleModeLayout.MaxRules)
            return;

        preset.Rules.Add(new GambleRuleConfig
        {
            Tier = 1,
            EldritchInfluence = _modeKey == "Eldritch" ? 0 : null,
        });
        ShowRules(_modeKey);
        CommitRules();
    }

    private void RemoveRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: RuleLine line } || SelectedPreset() is not { } preset)
            return;
        if (preset.Rules == null || !preset.Rules.Remove(line.Source))
            return;

        ShowRules(_modeKey);
        CommitRules();
    }

    private GamblePresetConfig? SelectedPreset()
    {
        if (ModeBox.SelectedItem is not ModeChoice mode)
            return null;
        if (_modifiers.ModeStores == null || !_modifiers.ModeStores.TryGetValue(mode.Key, out var store))
            return null;
        var presets = store.Presets;
        var index = PresetBox.SelectedIndex;
        if (presets == null || index < 0 || index >= presets.Count)
            return null;
        return presets[index];
    }

    private void CommitRules()
    {
        if (_filling || ModeBox.SelectedItem is not ModeChoice mode)
            return;
        if (_modifiers.ModeStores == null || !_modifiers.ModeStores.TryGetValue(mode.Key, out var store))
            return;

        var index = PresetBox.SelectedIndex;
        var presets = store.Presets;
        if (presets == null || index < 0 || index >= presets.Count)
            return;

        var preset = presets[index];
        var name = preset.Name ?? "";
        if (!string.Equals(store.ActivePresetName, name, StringComparison.Ordinal))
        {
            store.ActivePresetName = name;
            UserConfigFile.UpdateActivePreset(mode.Key, name);
        }

        App.Gamble.UseRules(mode.Key, name);
        var rules = preset.Rules ?? [];
        var ticket = ++_saveTicket;
        var modeKey = mode.Key;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (ticket != _saveTicket)
                return;
            UserConfigFile.UpdateGambleRules(modeKey, index, rules);
        });
    }

    private void ContentBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox content)
            return;

        var row = FindAncestor<Grid>(content);
        var itemType = row?.Children.OfType<TextBox>().FirstOrDefault(box => Grid.GetColumn(box) == 1);
        ModContentSuggest.Attach(content, () => SuggestionStrategy(content, itemType));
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

    private sealed record ModeChoice(string Key, string Label)
    {
        public override string ToString() => Label;
    }
}

public sealed class RuleLine
{
    private readonly GambleRuleConfig _source;
    private readonly bool _map;
    private readonly bool _eldritch;
    private readonly string _modeKey;
    private readonly Action _changed;
    private string _role;
    private string _itemType;
    private string _tier;
    private string? _influence;
    private string _content;
    private bool _ready;

    public RuleLine(
        GridLength roleWidth,
        bool showRole,
        bool map,
        bool eldritch,
        string modeKey,
        IReadOnlyList<string> roleOptions,
        GambleRuleConfig source,
        Action changed)
    {
        RoleWidth = roleWidth;
        ShowRole = showRole;
        _map = map;
        _eldritch = eldritch;
        _modeKey = modeKey;
        RoleOptions = roleOptions;
        Source = source;
        _source = source;
        _changed = changed;
        _role = RoleOf(map, source.Priority, source.Content);
        _itemType = source.ItemTypeFilter ?? "";
        _tier = source.Tier.ToString(CultureInfo.InvariantCulture);
        _influence = source.EldritchInfluence switch
        {
            0 => "Searing Exarch",
            1 => "Eater of Worlds",
            _ => null,
        };
        _content = source.Content ?? "";
        ShowTier = !eldritch;
        ShowInfluence = eldritch;
        InfluenceOptions = ["Searing Exarch", "Eater of Worlds"];
        _ready = true;
    }

    public GambleRuleConfig Source { get; }

    public GridLength RoleWidth { get; }

    public bool ShowRole { get; }

    public IReadOnlyList<string> RoleOptions { get; }

    public bool ShowTier { get; }

    public bool ShowInfluence { get; }

    public IReadOnlyList<string> InfluenceOptions { get; }

    public string Role
    {
        get => _role;
        set
        {
            if (string.IsNullOrEmpty(value) || value == _role)
                return;
            _role = value;
            if (!_ready || !Enum.TryParse(_modeKey, out GambleType type))
                return;
            _source.Priority = RuleRoleMapper.ToPriority(type, RuleRoleMapper.FromDisplayName(type, value));
            _changed();
        }
    }

    public string ItemType
    {
        get => _itemType;
        set
        {
            if (value == _itemType)
                return;
            _itemType = value ?? "";
            if (!_ready)
                return;
            _source.ItemTypeFilter = ModSpawnTagFilter.Normalize(_itemType) ?? "";
            _changed();
        }
    }

    public string Tier
    {
        get => _tier;
        set
        {
            if (value == _tier)
                return;
            _tier = value ?? "";
            if (!_ready || !int.TryParse(_tier, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tier))
                return;
            if (tier is < 1 or > 9)
                return;
            _source.Tier = tier;
            _changed();
        }
    }

    public string? Influence
    {
        get => _influence;
        set
        {
            if (value == _influence)
                return;
            _influence = value;
            if (!_ready || !_eldritch)
                return;
            _source.EldritchInfluence = value == "Eater of Worlds" ? 1 : 0;
            _changed();
        }
    }

    public string Content
    {
        get => _content;
        set
        {
            if (value == _content)
                return;
            _content = value ?? "";
            if (!_ready)
                return;
            _source.Content = _content;
            _changed();
        }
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

    private static readonly Regex CompactStatRuleRegex = new(
        @"q\d+r\d+ps\d+",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex MoreStatRuleRegex = new(
        @".*?:\d+(?>;|$)",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex ModCountStatRuleRegex = new(
        @"^(?'kind'mods|affixes):(?'min'\d+);?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
}

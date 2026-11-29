using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PoE.Config;
using PoE.dlls.GameData;
using PoE.dlls.Gamble;
using PoE.dlls.Gamble.Bulk;
using PoE.dlls.InteropServices;
using PoE.dlls.Logger;
using PoE.dlls.Settings.Mods;
using PoE.GameData;
using PoE.Overlay;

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
    private static readonly string[] EldritchRoles = ["Required", "Optional", "Exclude"];
    private static readonly string[] MapRoles = ["None", "Stat", "Include", "Exclude"];
    private readonly ModifiersConfig _modifiers;
    private bool _filling;
    private int _saveTicket;
    private string _modeKey = "Alt";

    public GamblePage(UserConfig config)
    {
        InitializeComponent();
        _modifiers = config.Modifiers ?? new ModifiersConfig();
        _filling = true;
        FillBulk(_modifiers.MapBulk ?? new MapBulkConfig());
        var dropped = DropStaleRegistration(Bulk());
        RefreshBulkLabels();
        _filling = false;
        if (dropped)
            UserConfigFile.UpdateMapBulk(Bulk());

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
        var roles = eldritch ? EldritchRoles : map ? MapRoles : CraftRoles;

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

    private void ItemTypeBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box)
            SpawnTagSuggest.Attach(box, () => _modeKey == "Eldritch");
    }

    private IModSuggestionStrategy SuggestionStrategy(TextBox content, TextBox? itemType)
    {
        var filter = itemType?.Text;
        if (_modeKey == "Eldritch")
        {
            var influence = content.DataContext is RuleLine { Influence: "Eater of Worlds" }
                ? EldritchInfluence.EaterOfWorlds
                : EldritchInfluence.SearingExarch;
            var normalized = ModSpawnTagFilter.Normalize(filter);
            if (normalized is not null && !ModItemTypeTags.IsEldritchEligibleItemType(normalized))
                filter = null;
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

    private void Bulk_Changed(object sender, RoutedEventArgs e)
    {
        if (_filling)
            return;
        var bulk = Bulk();
        bulk.BulkInventory = BulkInventory.IsChecked == true;
        bulk.CorruptRequireEightMods = EightMods.IsChecked == true;
        bulk.FastEmptyColorCheck = FastEmpty.IsChecked == true;
        CommitBulk();
    }

    private void Corrupt_Changed(object sender, RoutedEventArgs e)
    {
        if (_filling)
            return;
        var bulk = Bulk();
        bulk.CorruptOnSuccess = CorruptOnSuccess.IsChecked == true;
        EightMods.IsEnabled = bulk.CorruptOnSuccess;
        if (!bulk.CorruptOnSuccess)
        {
            _filling = true;
            EightMods.IsChecked = false;
            _filling = false;
            bulk.CorruptRequireEightMods = false;
        }

        CommitBulk();
    }

    private void Broken_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || BrokenBox.SelectedIndex < 0)
            return;
        var bulk = Bulk();
        bulk.BrokenMapDisposition = BrokenBox.SelectedIndex == 1 ? 1 : 0;
        if (bulk.BrokenMapDisposition == 0)
            App.Gamble.ClearBulkHighlight();
        CommitBulk();
    }

    private void HighlightColor_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_filling)
            return;
        var bulk = Bulk();
        bulk.HighlightBroken = SelectedSwatch(ColorBroken, BulkHighlightPalette.Broken);
        bulk.HighlightSafe = SelectedSwatch(ColorSafe, BulkHighlightPalette.Safe);
        bulk.HighlightSix = SelectedSwatch(ColorSix, BulkHighlightPalette.Six);
        bulk.HighlightHighTier = SelectedSwatch(ColorHighTier, BulkHighlightPalette.HighTier);
        App.Gamble.UseHighlightColors(bulk);
        CommitBulk();
    }

    private static string SelectedSwatch(ComboBox box, string fallback) =>
        box.SelectedItem is HighlightSwatch swatch ? swatch.Name : fallback;

    private void Refresh_Changed(object sender, TextChangedEventArgs e)
    {
        if (_filling)
            return;
        if (int.TryParse(RefreshMs.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value > 0)
        {
            RefreshMs.Foreground = (Brush)FindResource("TextBrush");
            Bulk().RefreshDelayMs = value;
            CommitBulk();
            return;
        }

        RefreshMs.Foreground = (Brush)FindResource("OffBrush");
    }

    private void Cell_Changed(object sender, TextChangedEventArgs e)
    {
        if (_filling || sender is not TextBox box)
            return;
        if (!TryParseCell(box.Text, out var x, out var y))
        {
            box.Foreground = (Brush)FindResource("OffBrush");
            return;
        }

        box.Foreground = (Brush)FindResource("TextBrush");
        var point = ReferenceEquals(box, CellFirst) ? EnsureAnchor() : EnsureEnd();
        if (point.X == x && point.Y == y)
        {
            RefreshBulkLabels();
            return;
        }

        if (ReferenceEquals(box, CellLast))
            WarnIfLastIsNotBelowRight(x, y);
        point.X = x;
        point.Y = y;
        CommitBulk();
    }

    private void RegisterEmpty_Click(object sender, RoutedEventArgs e)
    {
        var bulk = Bulk();
        var settings = ToSettings(bulk);
        if (!BulkEmptySlotHelper.TryRegister(settings, out var error))
        {
            GamblerLog.Warn(error);
            RefreshBulkLabels();
            return;
        }

        CopySignatures(bulk, settings);
        GamblerLog.Info($"Registered empty slots for {settings.EmptySlotSignatures.Count} grid cell(s).");
        CommitBulk();
    }

    private void RecFirst_Click(object sender, RoutedEventArgs e) =>
        ArmBulk(RecFirst, (x, y) =>
        {
            var anchor = EnsureAnchor();
            anchor.X = x;
            anchor.Y = y;
            SetCellText(CellFirst, anchor.Text);
            CommitBulk();
        });

    private void RecLast_Click(object sender, RoutedEventArgs e) =>
        ArmBulk(RecLast, (x, y) =>
        {
            WarnIfLastIsNotBelowRight(x, y);
            var end = EnsureEnd();
            end.X = x;
            end.Y = y;
            SetCellText(CellLast, end.Text);
            CommitBulk();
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

    private MapBulkConfig Bulk() => _modifiers.MapBulk ??= new MapBulkConfig();

    private void SetCellText(TextBox box, string text)
    {
        _filling = true;
        box.Text = text;
        box.Foreground = (Brush)FindResource("TextBrush");
        _filling = false;
    }

    private void CommitBulk()
    {
        var bulk = Bulk();
        DropStaleRegistration(bulk);
        RefreshBulkLabels();
        UserConfigFile.UpdateMapBulk(bulk);
    }

    private static bool DropStaleRegistration(MapBulkConfig bulk)
    {
        var settings = ToSettings(bulk);
        var before = settings.EmptySlotSignatures.Count;
        BulkEmptySlotHelper.ClearRegistrationIfStale(settings);
        if (settings.EmptySlotSignatures.Count == before)
            return false;
        CopySignatures(bulk, settings);
        return true;
    }

    private void RefreshBulkLabels()
    {
        var bulk = Bulk();
        var anchor = bulk.CellAnchor ?? new PointConfig();
        var end = bulk.CellEnd ?? new PointConfig();
        EightMods.IsEnabled = bulk.CorruptOnSuccess;
        if (anchor.X <= 0 || anchor.Y <= 0)
            GridStatus.Text = "Grid: Rec the top-left slot (First)";
        else if (end.X <= 0 || end.Y <= 0)
            GridStatus.Text = "Grid: Rec the bottom-right slot (Last)";
        else if (end.X <= anchor.X || end.Y <= anchor.Y)
            GridStatus.Text = "Grid: Last must be below and to the right of First";
        else
            GridStatus.Text = $"Grid ready: {GambleGridCalculator.BuildCellCenters(ToSettings(bulk)).Count} cells (12×5)";

        var settings = ToSettings(bulk);
        if (!settings.IsConfigured)
        {
            EmptyStatus.Text = "Empty slots: configure grid first";
            EmptyStatus.Foreground = (Brush)FindResource("MutedBrush");
            RegisterEmpty.IsEnabled = false;
            return;
        }

        RegisterEmpty.IsEnabled = true;
        if (BulkEmptySlotHelper.IsRegistrationValid(settings))
        {
            EmptyStatus.Text = $"Empty slots: registered ({settings.EmptySlotSignatures.Count})";
            EmptyStatus.Foreground = (Brush)FindResource("OnBrush");
            return;
        }

        EmptyStatus.Text = "Empty slots: not registered";
        EmptyStatus.Foreground = (Brush)FindResource("MutedBrush");
    }

    private void WarnIfLastIsNotBelowRight(int x, int y)
    {
        var anchor = Bulk().CellAnchor ?? new PointConfig();
        if (anchor.X > 0 && anchor.Y > 0 && (x <= anchor.X || y <= anchor.Y))
            GamblerLog.Warn("Last cell must be the bottom-right slot, below and to the right of First.");
    }

    private static bool TryParseCell(string text, out int x, out int y)
    {
        x = 0;
        y = 0;
        var parts = text.Split(',');
        return parts.Length == 2
            && int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
            && int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out y);
    }

    private static GambleMapBulkSettings ToSettings(MapBulkConfig bulk) => new()
    {
        BulkInventory = bulk.BulkInventory,
        CorruptOnSuccess = bulk.CorruptOnSuccess,
        CorruptRequireEightMods = bulk.CorruptRequireEightMods,
        BrokenMapDisposition = bulk.BrokenMapDisposition == 1
            ? BulkMapBrokenDisposition.Highlight
            : BulkMapBrokenDisposition.Stash,
        CellAnchor = new Coordinates(bulk.CellAnchor?.X ?? 0, bulk.CellAnchor?.Y ?? 0),
        CellEnd = new Coordinates(bulk.CellEnd?.X ?? 0, bulk.CellEnd?.Y ?? 0),
        RefreshDelayMs = bulk.RefreshDelayMs,
        FastEmptyColorCheck = bulk.FastEmptyColorCheck,
        HighlightBroken = bulk.HighlightBroken,
        HighlightSafe = bulk.HighlightSafe,
        HighlightSix = bulk.HighlightSix,
        HighlightHighTier = bulk.HighlightHighTier,
        EmptySlotSignatures = (bulk.EmptySlotSignatures ?? []).Select(slot => new BulkEmptySlotSignature
        {
            X = slot.X,
            Y = slot.Y,
            Color = slot.Color ?? "",
        }).ToList(),
    };

    private static void CopySignatures(MapBulkConfig bulk, GambleMapBulkSettings settings)
    {
        bulk.EmptySlotSignatures = settings.EmptySlotSignatures.Select(slot => new EmptySlotConfig
        {
            X = slot.X,
            Y = slot.Y,
            Color = slot.Color,
        }).ToList();
    }

    private void FillBulk(MapBulkConfig bulk)
    {
        BulkInventory.IsChecked = bulk.BulkInventory;
        CorruptOnSuccess.IsChecked = bulk.CorruptOnSuccess;
        EightMods.IsChecked = bulk.CorruptRequireEightMods;
        EightMods.IsEnabled = bulk.CorruptOnSuccess;
        BrokenBox.SelectedIndex = Math.Clamp(bulk.BrokenMapDisposition, 0, 1);
        bulk.HighlightBroken = BindSwatches(ColorBroken, bulk.HighlightBroken, BulkHighlightPalette.Broken);
        bulk.HighlightSafe = BindSwatches(ColorSafe, bulk.HighlightSafe, BulkHighlightPalette.Safe);
        bulk.HighlightSix = BindSwatches(ColorSix, bulk.HighlightSix, BulkHighlightPalette.Six);
        bulk.HighlightHighTier = BindSwatches(ColorHighTier, bulk.HighlightHighTier, BulkHighlightPalette.HighTier);
        var anchor = bulk.CellAnchor ?? new PointConfig();
        var end = bulk.CellEnd ?? new PointConfig();
        CellFirst.Text = anchor.Text;
        CellLast.Text = end.Text;
        RefreshMs.Text = bulk.RefreshDelayMs.ToString(CultureInfo.InvariantCulture);
        FastEmpty.IsChecked = bulk.FastEmptyColorCheck;
    }

    private static string BindSwatches(ComboBox box, string stored, string fallback)
    {
        var name = BulkHighlightPalette.Normalize(stored, fallback);
        if (box.ItemsSource == null)
            box.ItemsSource = BulkHighlightPalette.Swatches;
        box.SelectedItem = BulkHighlightPalette.Swatches.First(swatch => swatch.Name == name);
        return name;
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
        _role = RoleOf(map, eldritch, source.Priority, source.Content);
        _itemType = ModSpawnTagDisplay.GetDisplayName(source.ItemTypeFilter ?? "");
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

    private static string RoleOf(bool map, bool eldritch, decimal priority, string? content)
    {
        if (priority <= -1)
            return "Exclude";
        if (priority >= 1 || (eldritch && priority == 0))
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

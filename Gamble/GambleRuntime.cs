using PoE.Config;
using PoE.GameData;
using PoE.dlls.Automation;
using PoE.dlls.Gamba;
using PoE.dlls.Gamble;
using PoE.dlls.Gamble.Bulk;
using PoE.dlls.Gamble.Modifiers;
using PoE.dlls.InteropServices;
using PoE.dlls.Logger;
using PoE.dlls.Settings.Mods;

namespace PoE.Gamble;

public sealed class GambleRuntime : IDisposable
{
    public const string StartHotkeyId = "Gambler start";
    public const string StopHotkeyId = "Gambler stop";

    private readonly InputSimulatorHost _input = new();
    private readonly WpfGambleHost _host;
    private readonly HashSet<string> _bound = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private UserConfig? _config;
    private readonly List<Rule> _liveRules = [];
    private Gambler? _gambler;
    private GambleMapBulkSettings? _liveBulk;
    private GambleType? _liveType;
    private string? _livePreset;
    private bool _starting;
    private bool _stopRequested;
    private bool _disposed;

    public GambleRuntime()
    {
        _host = new WpfGambleHost(_input);
    }

    public void Start(UserConfig config)
    {
        _config = config;
        _input.Configure(config.InputProcessName);
        _host.WatchForeground();
        Bind(StartHotkeyId, config.Modifiers?.GamblerStart, OnStart);
        Bind(StopHotkeyId, config.Modifiers?.GamblerStop, OnStop);
    }

    public void ConfigureProcess(string? processName) => _input.Configure(processName);

    public void SetStartKey(string sendKey) => Bind(StartHotkeyId, sendKey, OnStart);

    public void SetStopKey(string sendKey) => Bind(StopHotkeyId, sendKey, OnStop);

    public void ClearBulkHighlight() => _host.ClearBulkMapHighlight();

    public void UseHighlightColors(MapBulkConfig bulk)
    {
        lock (_gate)
        {
            if (_liveBulk == null)
                return;
            _liveBulk.HighlightBroken = bulk.HighlightBroken;
            _liveBulk.HighlightSafe = bulk.HighlightSafe;
            _liveBulk.HighlightSix = bulk.HighlightSix;
            _liveBulk.HighlightHighTier = bulk.HighlightHighTier;
        }
    }

    public void UseRules(string modeKey, string? presetName)
    {
        if (_config?.Modifiers == null || !Enum.TryParse(modeKey, out GambleType type))
            return;

        lock (_gate)
        {
            if (_liveType != type || !string.Equals(_livePreset, presetName ?? "", StringComparison.OrdinalIgnoreCase))
                return;
            ReplaceLive(ToRules(ActivePreset(_config.Modifiers, type)));
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Stop();
        foreach (var id in _bound)
            App.Automation.UnbindHotkey(id);
        _bound.Clear();
        _host.Close();
    }

    private Task OnStart()
    {
        lock (_gate)
        {
            if (_starting || _gambler?.IsRunning() == true)
                return Task.CompletedTask;
            _starting = true;
            _stopRequested = false;
        }

        return RunAsync();
    }

    private async Task RunAsync()
    {
        Gambler? gambler = null;
        try
        {
            if (_config?.Modifiers == null)
                return;

            var mods = _config.Modifiers;
            if (!Enum.IsDefined(typeof(GambleType), mods.GambleType))
                return;

            var type = (GambleType)mods.GambleType;
            var preset = ActivePreset(mods, type);
            var rules = ToRules(preset);
            if (rules.Count == 0)
            {
                GamblerLog.Warn("No gamble rules to run.");
                return;
            }

            var items = ToItems(mods.Items);
            var orbs = ToOrbs(mods.Orbs);
            var coords = GambleCoordinateResolver.Resolve(type, items, orbs);
            MapGambleSession? session = null;
            if (type is GambleType.Map or GambleType.MapExalt or GambleType.MapT17)
            {
                var bulk = ToBulk(mods.MapBulk);
                lock (_gate)
                    _liveBulk = bulk;
                IReadOnlyList<Coordinates>? cells = null;
                if (bulk.BulkInventory && bulk.IsConfigured)
                {
                    cells = GambleGridCalculator.BuildCellCenters(bulk);
                    if (cells.Count == 0)
                        return;
                }

                session = new MapGambleSession(
                    bulk.CorruptOnSuccess,
                    orbs.Vaal,
                    orbs.Exalt,
                    orbs.Chaos,
                    cells,
                    bulk);
            }

            lock (_gate)
            {
                if (_stopRequested)
                    return;
                ReplaceLive(rules);
                _liveType = type;
                _livePreset = preset?.Name ?? "";
            }

            gambler = new Gambler(
                _host,
                _input,
                TimeSpan.FromMilliseconds(mods.Delay),
                mods.Speed,
                type,
                coords.Item,
                coords.Base,
                coords.Second,
                coords.Third,
                _liveRules,
                session,
                GameDataSession.Database);

            lock (_gate)
            {
                if (_stopRequested)
                {
                    _liveType = null;
                    _livePreset = null;
                    return;
                }

                _gambler = gambler;
            }

            _host.ClearBulkMapHighlight();
            await gambler.StartGambling();
        }
        catch (OperationCanceledException)
        {
            GamblerLog.Cancelled();
        }
        catch (Exception ex)
        {
            GamblerLog.Error(ex.Message);
        }
        finally
        {
            lock (_gate)
            {
                _starting = false;
                _liveType = null;
                _livePreset = null;
                _liveBulk = null;
                if (gambler != null && ReferenceEquals(_gambler, gambler))
                    _gambler = null;
            }
        }
    }

    private Task OnStop()
    {
        Stop();
        return Task.CompletedTask;
    }

    private void Stop()
    {
        Gambler? gambler;
        lock (_gate)
        {
            _stopRequested = true;
            gambler = _gambler;
        }
        if (gambler?.IsRunning() == true)
            gambler.StopGambling();
        _host.ClearBulkMapHighlight();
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

    private void ReplaceLive(List<Rule> next)
    {
        if (next.Count == _liveRules.Count)
        {
            for (var i = 0; i < next.Count; i++)
                _liveRules[i] = next[i];
            return;
        }

        _liveRules.Clear();
        _liveRules.AddRange(next);
    }

    private static GamblePresetConfig? ActivePreset(ModifiersConfig mods, GambleType type)
    {
        var key = type.ToString();
        if (mods.ModeStores == null || !mods.ModeStores.TryGetValue(key, out var store) || store.Presets == null)
            return null;

        return store.Presets.FirstOrDefault(item =>
            string.Equals(item.Name, store.ActivePresetName, StringComparison.OrdinalIgnoreCase))
            ?? store.Presets.FirstOrDefault();
    }

    private static List<Rule> ToRules(GamblePresetConfig? preset)
    {
        if (preset?.Rules == null)
            return [];

        return preset.Rules
            .Where(rule => !string.IsNullOrWhiteSpace(rule.Content))
            .Take(GambleModeLayout.MaxRules)
            .Select(rule => new Rule(
                rule.Priority,
                Enum.IsDefined(typeof(ModifierType), rule.ModifierType) ? (ModifierType)rule.ModifierType : ModifierType.Any,
                rule.Tier,
                rule.Content,
                rule.EldritchInfluence is int influence && Enum.IsDefined(typeof(EldritchInfluence), influence)
                    ? (EldritchInfluence)influence
                    : null))
            .ToList();
    }

    private static GambleItemCoordinates ToItems(ItemCoordinatesConfig? items) => new()
    {
        Default = Point(items?.Default),
        Harvest = Point(items?.Harvest),
        Essence = Point(items?.Essence),
    };

    private static GambleOrbCoordinates ToOrbs(OrbCoordinatesConfig? orbs) => new()
    {
        Alt = Point(orbs?.Alt),
        Aug = Point(orbs?.Aug),
        Chaos = Point(orbs?.Chaos),
        Chromatic = Point(orbs?.Chromatic),
        Essence = Point(orbs?.Essence),
        Alchemy = Point(orbs?.Alchemy),
        Scouring = Point(orbs?.Scouring),
        Exalt = Point(orbs?.Exalt),
        Vaal = Point(orbs?.Vaal),
        EldritchExarch = Point(orbs?.EldritchExarch),
        EldritchEater = Point(orbs?.EldritchEater),
        Craft = Point(orbs?.Craft),
    };

    private static GambleMapBulkSettings ToBulk(MapBulkConfig? bulk) => new()
    {
        BulkInventory = bulk?.BulkInventory == true,
        CorruptOnSuccess = bulk?.CorruptOnSuccess == true,
        CorruptRequireEightMods = bulk?.CorruptRequireEightMods == true,
        BrokenMapDisposition = Enum.IsDefined(typeof(BulkMapBrokenDisposition), bulk?.BrokenMapDisposition ?? 0)
            ? (BulkMapBrokenDisposition)(bulk?.BrokenMapDisposition ?? 0)
            : BulkMapBrokenDisposition.Stash,
        CellAnchor = Point(bulk?.CellAnchor),
        CellEnd = Point(bulk?.CellEnd),
        RefreshDelayMs = bulk?.RefreshDelayMs ?? 80,
        FastEmptyColorCheck = bulk?.FastEmptyColorCheck == true,
        HighlightBroken = bulk?.HighlightBroken ?? "Red",
        HighlightSafe = bulk?.HighlightSafe ?? "Amber",
        HighlightSix = bulk?.HighlightSix ?? "Green",
        HighlightHighTier = bulk?.HighlightHighTier ?? "Cyan",
        EmptySlotSignatures = bulk?.EmptySlotSignatures?.Select(slot => new BulkEmptySlotSignature
        {
            X = slot.X,
            Y = slot.Y,
            Color = slot.Color,
        }).ToList() ?? [],
    };

    private static Coordinates Point(PointConfig? point) => new(point?.X ?? 0, point?.Y ?? 0);
}

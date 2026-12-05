using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using PoE.dlls.Gamble;
using PoE.dlls.Settings.Macros;

namespace PoE.Config;

public static class UserConfigFile
{
    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PoE",
        "userSettings.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static UserConfig Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return new UserConfig();

            return JsonSerializer.Deserialize<UserConfig>(File.ReadAllText(FilePath), Options) ?? new UserConfig();
        }
        catch
        {
            return new UserConfig();
        }
    }

    public static void UpdateGameFolder(string folder)
    {
        Update(root => ObjectOf(root, "GameData")["GameFolderPath"] = folder);
    }

    public static void UpdateInputProcessName(string stored)
    {
        Update(root => root["InputProcessName"] = stored);
    }

    public static void UpdateWindowSize(int width, int height)
    {
        Update(root =>
        {
            root["WindowWidth"] = width;
            root["WindowHeight"] = height;
        });
    }

    public static void UpdateFlaskControls(FlaskControlsConfig controls)
    {
        Update(root =>
        {
            var node = ObjectOf(root, "FlaskControls");
            node["RegisterKey"] = controls.RegisterKey ?? "";
            node["DrinkKey"] = controls.DrinkKey ?? "";
            node["StopKey"] = controls.StopKey ?? "";
            node["Delay"] = controls.Delay;
            node["KeyPressDelay"] = controls.KeyPressDelay;
            node["HpMpCooldown"] = controls.HpMpCooldown;
            node["UtilityCooldown"] = controls.UtilityCooldown;
            node["TinctureCooldown"] = controls.TinctureCooldown;
        });
    }

    public static void UpdateGambleSettings(ModifiersConfig mods)
    {
        Update(root =>
        {
            var node = ObjectOf(root, "Modifiers");
            node["GetCoorinatesKey"] = mods.GetCoorinatesKey ?? "";
            node["GamblerStart"] = mods.GamblerStart ?? "";
            node["GamblerStop"] = mods.GamblerStop ?? "";
            node["Delay"] = mods.Delay;
            node["Speed"] = mods.Speed;
        });
    }

    public static void UpdateGambleType(int gambleType)
    {
        Update(root => ObjectOf(root, "Modifiers")["GambleType"] = gambleType);
    }

    public static void UpdateMapBulk(MapBulkConfig bulk)
    {
        Update(root =>
        {
            var node = ObjectOf(ObjectOf(root, "Modifiers"), "MapBulk");
            node["BulkInventory"] = bulk.BulkInventory;
            node["CorruptOnSuccess"] = bulk.CorruptOnSuccess;
            node["CorruptRequireEightMods"] = bulk.CorruptRequireEightMods;
            node["BrokenMapDisposition"] = bulk.BrokenMapDisposition;
            node["HighlightBroken"] = bulk.HighlightBroken ?? "";
            node["HighlightSafe"] = bulk.HighlightSafe ?? "";
            node["HighlightSix"] = bulk.HighlightSix ?? "";
            node["HighlightHighTier"] = bulk.HighlightHighTier ?? "";
            node["RefreshDelayMs"] = bulk.RefreshDelayMs;
            node["FastEmptyColorCheck"] = bulk.FastEmptyColorCheck;
            var anchor = ObjectOf(node, "CellAnchor");
            anchor["X"] = bulk.CellAnchor?.X ?? 0;
            anchor["Y"] = bulk.CellAnchor?.Y ?? 0;
            var end = ObjectOf(node, "CellEnd");
            end["X"] = bulk.CellEnd?.X ?? 0;
            end["Y"] = bulk.CellEnd?.Y ?? 0;
            node["EmptySlotSignatures"] = new JsonArray((bulk.EmptySlotSignatures ?? []).Select(slot =>
                new JsonObject
                {
                    ["X"] = slot.X,
                    ["Y"] = slot.Y,
                    ["Color"] = slot.Color ?? "",
                }).ToArray<JsonNode>());
        });
    }

    public static void UpdateActivePreset(string modeKey, string presetName)
    {
        Update(root =>
        {
            if (root["Modifiers"] is not JsonObject mods || mods["ModeStores"] is not JsonObject stores)
                return;
            if (Property(stores, modeKey) is not JsonObject store)
                return;
            store["ActivePresetName"] = presetName ?? "";
        });
    }

    public static void UpdateGambleRules(string modeKey, int presetIndex, IReadOnlyList<GambleRuleConfig> rules)
    {
        Update(root =>
        {
            if (root["Modifiers"] is not JsonObject mods || mods["ModeStores"] is not JsonObject stores)
                return;
            if (Property(stores, modeKey) is not JsonObject store || store["Presets"] is not JsonArray presets)
                return;
            if (presetIndex < 0 || presetIndex >= presets.Count || presets[presetIndex] is not JsonObject preset)
                return;

            var nodes = preset["Rules"] as JsonArray ?? new JsonArray();
            preset["Rules"] = nodes;
            for (var i = 0; i < rules.Count; i++)
            {
                var created = i >= nodes.Count || nodes[i] is not JsonObject;
                var item = created ? new JsonObject() : (JsonObject)nodes[i]!;
                if (created)
                {
                    item["ModifierType"] = rules[i].ModifierType;
                    nodes.Add(item);
                }
                var rule = rules[i];
                item["Role"] = rule.Role.ToString();
                item["ItemTypeFilter"] = rule.ItemTypeFilter ?? "";
                item["Tier"] = rule.Tier;
                item["Content"] = rule.Content ?? "";
                item["EldritchInfluence"] = rule.EldritchInfluence is int influence
                    ? JsonValue.Create(influence)
                    : null;
            }

            while (nodes.Count > rules.Count)
                nodes.RemoveAt(nodes.Count - 1);
        });
    }

    public static void UpdateFlaskRegistration(string slot, FlaskConfig flask)
    {
        Update(root =>
        {
            if (root["Flasks"] is not JsonObject flasks)
            {
                flasks = new JsonObject();
                root["Flasks"] = flasks;
            }

            var item = flasks[slot] as JsonObject ?? new JsonObject();
            flasks[slot] = item;
            item["IsRegistered"] = flask.IsRegistered;
            item["RegisteredTopArgb"] = flask.RegisteredTopArgb;
            item["RegisteredBottomArgb"] = flask.RegisteredBottomArgb;
            item["RegisteredSampleArgb"] = new JsonArray(flask.RegisteredSampleArgb.Select(value => JsonValue.Create(value)).ToArray());
        });
    }

    public static void UpdateFlaskSlot(string slot, FlaskConfig flask)
    {
        Update(root =>
        {
            var flasks = ObjectOf(root, "Flasks");
            var item = flasks[slot] as JsonObject ?? new JsonObject();
            flasks[slot] = item;
            item["Active"] = flask.Active;
            item["Key"] = flask.Key ?? "";
            item["FlaskType"] = flask.FlaskType ?? "HP";
            item["Percent"] = flask.Percent;
            item["IsRegistered"] = flask.IsRegistered;
            item["RegisteredTopArgb"] = flask.RegisteredTopArgb;
            item["RegisteredBottomArgb"] = flask.RegisteredBottomArgb;
            item["RegisteredSampleArgb"] = new JsonArray((flask.RegisteredSampleArgb ?? []).Select(value => JsonValue.Create(value)).ToArray());
        });
    }

    public static void UpdateGameData(string folder, int entryCount, DateTime refreshedUtc)
    {
        Update(root =>
        {
            var game = ObjectOf(root, "GameData");
            game["GameFolderPath"] = folder;
            game["ModCacheEntryCount"] = entryCount;
            game["ModCacheRefreshedUtc"] = refreshedUtc;
        });
    }

    public static void UpdateMacroState(
        bool featureEnabled,
        bool overlayEnabled,
        int overlayCorner,
        string enableKey,
        string activeProfile,
        IReadOnlyList<(Guid Id, bool Active)> triggers)
    {
        Update(root =>
        {
            var macros = ObjectOf(root, "Macros");
            macros["FeatureEnabled"] = featureEnabled;
            macros["OverlayEnabled"] = overlayEnabled;
            macros["OverlayCorner"] = overlayCorner;
            macros["EnableKey"] = enableKey;
            macros["ActiveBuildProfileName"] = activeProfile;
            foreach (var (id, active) in triggers)
                SetTriggerActive(macros, id, active);
        });
    }

    public static void UpsertMacroTrigger(string profileName, bool global, MacroTrigger trigger)
    {
        Update(root =>
        {
            var macros = ObjectOf(root, "Macros");
            var profile = global
                ? ObjectOf(macros, "GlobalProfile")
                : FindBuildProfile(macros, profileName);
            if (profile["Name"] is null)
                profile["Name"] = profileName ?? "";

            var triggers = profile["Triggers"] as JsonArray ?? new JsonArray();
            profile["Triggers"] = triggers;
            var item = FindTrigger(triggers, trigger.Id);
            var created = item == null;
            item ??= new JsonObject();
            if (created)
                triggers.Add(item);

            item["Id"] = trigger.Id.ToString("D");
            item["Active"] = trigger.Active;
            item["TriggerKey"] = trigger.TriggerKey ?? "";
            item["FireSequence"] = trigger.FireSequence ?? "";
            item["Behavior"] = (int)trigger.Behavior;
            item["KeyDelayMs"] = trigger.KeyDelayMs;
            if (!created)
                return;

            item["CycleDelayMs"] = trigger.CycleDelayMs;
            item["ToggleKey"] = trigger.ToggleKey ?? "";
            item["PixelX"] = trigger.PixelX;
            item["PixelY"] = trigger.PixelY;
            item["ExpectedColor"] = string.IsNullOrWhiteSpace(trigger.ExpectedColor) ? "#000000" : trigger.ExpectedColor;
            item["LockMs"] = trigger.LockMs;
        });
    }

    public static void UpdateNotesProfiles(string activeName, IReadOnlyList<NotesProfileConfig> profiles)
    {
        Update(root =>
        {
            var notes = ObjectOf(root, "Notes");
            notes["ActiveProfileName"] = activeName ?? "";
            var existing = notes["Profiles"] as JsonArray ?? new JsonArray();
            var next = new JsonArray();
            foreach (var profile in profiles)
            {
                JsonObject? match = null;
                foreach (var node in existing)
                {
                    if (node is JsonObject item
                        && string.Equals(item["Name"]?.GetValue<string>(), profile.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        match = item;
                        break;
                    }
                }

                if (match == null)
                {
                    match = new JsonObject
                    {
                        ["Name"] = profile.Name ?? "",
                        ["Markdown"] = profile.Markdown ?? "",
                    };
                }
                else
                {
                    existing.Remove(match);
                    match["Name"] = profile.Name ?? "";
                    match["Markdown"] = profile.Markdown ?? "";
                }

                match["Id"] = profile.Id ?? "";
                match["Pinned"] = profile.Pinned;
                match["SheetVersion"] = profile.SheetVersion ?? "";
                var sheets = new JsonArray();
                foreach (EldritchSheetCopy sheet in profile.Sheets ?? [])
                {
                    sheets.Add(new JsonObject
                    {
                        ["Version"] = sheet.Version ?? "",
                        ["Markdown"] = sheet.Markdown ?? "",
                    });
                }

                match["Sheets"] = sheets;

                next.Add(match);
            }

            notes["Profiles"] = next;
        });
    }

    public static void UpdateNotesMarkdown(string profileName, string markdown)
    {
        Update(root =>
        {
            var notes = ObjectOf(root, "Notes");
            var profiles = notes["Profiles"] as JsonArray ?? new JsonArray();
            notes["Profiles"] = profiles;
            foreach (var profile in profiles)
            {
                if (profile is not JsonObject item)
                    continue;
                if (!string.Equals(item["Name"]?.GetValue<string>(), profileName, StringComparison.OrdinalIgnoreCase))
                    continue;
                item["Markdown"] = markdown;
                return;
            }
        });
    }

    private static void Update(Action<JsonObject> edit)
    {
        try
        {
            if (!File.Exists(FilePath))
                return;
            if (JsonNode.Parse(File.ReadAllText(FilePath)) is not JsonObject root)
                return;
            edit(root);
            File.WriteAllText(FilePath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
        }
    }

    private static void SetTriggerActive(JsonObject macros, Guid id, bool active)
    {
        if (macros["GlobalProfile"] is JsonObject global)
            SetProfileTriggerActive(global, id, active);
        if (macros["BuildProfiles"] is not JsonArray builds)
            return;
        foreach (var profile in builds)
        {
            if (profile is JsonObject item)
                SetProfileTriggerActive(item, id, active);
        }
    }

    private static JsonObject FindBuildProfile(JsonObject macros, string profileName)
    {
        var builds = macros["BuildProfiles"] as JsonArray ?? new JsonArray();
        macros["BuildProfiles"] = builds;
        foreach (var node in builds)
        {
            if (node is JsonObject item && string.Equals(Text(item, "Name"), profileName, StringComparison.OrdinalIgnoreCase))
                return item;
        }

        var created = new JsonObject { ["Name"] = profileName ?? "" };
        builds.Add(created);
        return created;
    }

    private static JsonObject? FindTrigger(JsonArray triggers, Guid id)
    {
        foreach (var node in triggers)
        {
            if (node is not JsonObject trigger)
                continue;
            if (Guid.TryParse(Text(trigger, "Id"), out var found) && found == id)
                return trigger;
        }

        return null;
    }

    private static string? Text(JsonObject obj, string name)
    {
        var node = Property(obj, name);
        if (node is not JsonValue value)
            return null;
        return value.TryGetValue<string>(out var text) ? text : value.ToString();
    }

    private static void SetProfileTriggerActive(JsonObject profile, Guid id, bool active)
    {
        if (profile["Triggers"] is not JsonArray triggers)
            return;
        foreach (var node in triggers)
        {
            if (node is not JsonObject trigger)
                continue;
            var text = trigger["Id"]?.GetValue<string>();
            if (!Guid.TryParse(text, out var found) || found != id)
                continue;
            trigger["Active"] = active;
        }
    }

    private static JsonObject ObjectOf(JsonObject root, string name)
    {
        if (root[name] is JsonObject existing)
            return existing;
        var created = new JsonObject();
        root[name] = created;
        return created;
    }

    private static JsonNode? Property(JsonObject obj, string name)
    {
        if (obj.TryGetPropertyValue(name, out var exact))
            return exact;
        foreach (var item in obj)
        {
            if (string.Equals(item.Key, name, StringComparison.OrdinalIgnoreCase))
                return item.Value;
        }

        return null;
    }
}

public sealed class UserConfig
{
    public Dictionary<string, FlaskConfig> Flasks { get; set; } = [];
    public FlaskControlsConfig FlaskControls { get; set; } = new();
    public ModifiersConfig Modifiers { get; set; } = new();
    public GameDataConfig GameData { get; set; } = new();
    public MacroSettingsConfig Macros { get; set; } = new();
    public NotesConfig Notes { get; set; } = new();
    public string InputProcessName { get; set; } = "";
    public int WindowWidth { get; set; }
    public int WindowHeight { get; set; }

    public string EffectiveProcessName =>
        string.IsNullOrWhiteSpace(InputProcessName) ? "PathOfExile.exe" : InputProcessName.Trim();
}

public sealed class FlaskConfig
{
    public bool Active { get; set; }
    public bool IsRegistered { get; set; }
    public int RegisteredTopArgb { get; set; }
    public int RegisteredBottomArgb { get; set; }
    public List<int> RegisteredSampleArgb { get; set; } = [];
    public string Key { get; set; } = "";
    public string FlaskType { get; set; } = "HP";
    public int Percent { get; set; }
}

public sealed class FlaskControlsConfig
{
    public string RegisterKey { get; set; } = "";
    public string DrinkKey { get; set; } = "";
    public string StopKey { get; set; } = "";
    public int Delay { get; set; }
    public int KeyPressDelay { get; set; }
    public int HpMpCooldown { get; set; }
    public int UtilityCooldown { get; set; }
    public int TinctureCooldown { get; set; }
}

public sealed class ModifiersConfig
{
    public string GetCoorinatesKey { get; set; } = "";
    public string GamblerStart { get; set; } = "";
    public string GamblerStop { get; set; } = "";
    public int GambleType { get; set; }
    public MapBulkConfig MapBulk { get; set; } = new();
    public int Delay { get; set; }
    public double Speed { get; set; }
    public Dictionary<string, GambleModeConfig> ModeStores { get; set; } = [];
    public ItemCoordinatesConfig Items { get; set; } = new();
    public OrbCoordinatesConfig Orbs { get; set; } = new();
}

public sealed class MapBulkConfig
{
    public bool BulkInventory { get; set; }
    public bool CorruptOnSuccess { get; set; }
    public bool CorruptRequireEightMods { get; set; }
    public int BrokenMapDisposition { get; set; }
    public string HighlightBroken { get; set; } = "Red";
    public string HighlightSafe { get; set; } = "Amber";
    public string HighlightSix { get; set; } = "Green";
    public string HighlightHighTier { get; set; } = "Cyan";
    public PointConfig CellAnchor { get; set; } = new();
    public PointConfig CellEnd { get; set; } = new();
    public int RefreshDelayMs { get; set; }
    public bool FastEmptyColorCheck { get; set; }
    public List<EmptySlotConfig> EmptySlotSignatures { get; set; } = [];
}

public sealed class EmptySlotConfig
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Color { get; set; } = "";
}

public sealed class PointConfig
{
    public int X { get; set; }
    public int Y { get; set; }

    public string Text => $"{X}, {Y}";
}

public sealed class ItemCoordinatesConfig
{
    public PointConfig Default { get; set; } = new();
    public PointConfig Harvest { get; set; } = new();
    public PointConfig Essence { get; set; } = new();
}

public sealed class OrbCoordinatesConfig
{
    public PointConfig Alt { get; set; } = new();
    public PointConfig Aug { get; set; } = new();
    public PointConfig Chaos { get; set; } = new();
    public PointConfig Chromatic { get; set; } = new();
    public PointConfig Essence { get; set; } = new();
    public PointConfig Alchemy { get; set; } = new();
    public PointConfig Scouring { get; set; } = new();
    public PointConfig Exalt { get; set; } = new();
    public PointConfig Vaal { get; set; } = new();
    public PointConfig EldritchExarch { get; set; } = new();
    public PointConfig EldritchEater { get; set; } = new();
    public PointConfig Craft { get; set; } = new();
}

public sealed class GambleModeConfig
{
    public string ActivePresetName { get; set; } = "";
    public List<GamblePresetConfig> Presets { get; set; } = [];
}

public sealed class GamblePresetConfig
{
    public string Name { get; set; } = "";
    public List<GambleRuleConfig> Rules { get; set; } = [];
}

public sealed class GambleRuleConfig
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public RuleRole Role { get; set; } = RuleRole.None;
    public int ModifierType { get; set; }
    public string ItemTypeFilter { get; set; } = "";
    public int Tier { get; set; }
    public string Content { get; set; } = "";
    public int? EldritchInfluence { get; set; }
}

public sealed class GameDataConfig
{
    public string GameFolderPath { get; set; } = "";
    public DateTime? ModCacheRefreshedUtc { get; set; }
    public int ModCacheEntryCount { get; set; }
}

public sealed class MacroSettingsConfig
{
    public string EnableKey { get; set; } = "";
    public bool FeatureEnabled { get; set; }
    public bool OverlayEnabled { get; set; }
    public int OverlayCorner { get; set; }
    public MacroProfileConfig GlobalProfile { get; set; } = new();
    public string ActiveBuildProfileName { get; set; } = "";
    public List<MacroProfileConfig> BuildProfiles { get; set; } = [];
}

public sealed class MacroProfileConfig
{
    public string Name { get; set; } = "";
    public List<MacroTriggerConfig> Triggers { get; set; } = [];
}

public sealed class MacroTriggerConfig
{
    public bool Active { get; set; }
    public string TriggerKey { get; set; } = "";
    public string FireSequence { get; set; } = "";
    public int Behavior { get; set; }
    public int KeyDelayMs { get; set; }
    public int PixelX { get; set; }
    public int PixelY { get; set; }
    public string ExpectedColor { get; set; } = "";
}

public sealed class NotesConfig
{
    public string ActiveProfileName { get; set; } = "";
    public List<NotesProfileConfig> Profiles { get; set; } = [];
}

public sealed class NotesProfileConfig
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Markdown { get; set; } = "";
    public bool Pinned { get; set; }
    public string SheetVersion { get; set; } = "";
    public List<EldritchSheetCopy> Sheets { get; set; } = [];

    public string Badge
    {
        get
        {
            if (!string.Equals(Id, PoE.Notes.EldritchImplicitsNote.Id, StringComparison.Ordinal))
                return "";

            return string.IsNullOrWhiteSpace(SheetVersion) ? "Eldritch" : "Eldritch " + SheetVersion;
        }
    }

    public bool HasBadge => Badge.Length > 0;
}

public sealed class EldritchSheetCopy
{
    public string Version { get; set; } = "";
    public string Markdown { get; set; } = "";
}

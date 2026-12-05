using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PoE.dlls.GameData
{
    internal static class EldritchImplicitSheet
    {
        private const string UniquePresenceStat = "local_influence_mod_requires_unique_monster_presence";
        private const string PinnaclePresenceStat = "local_influence_mod_requires_celestial_boss_presence";

        private static readonly string[] StatKeyColumns =
        [
            "StatsKey1", "StatsKey2", "StatsKey3", "StatsKey4", "StatsKey5", "StatsKey6",
        ];

        private static readonly (ModEldritchInfluence Influence, string ClassName, string Label)[] Influences =
        [
            (ModEldritchInfluence.EaterOfWorlds, "eater", "Eater of Worlds"),
            (ModEldritchInfluence.SearingExarch, "exarch", "Searing Exarch"),
        ];

        private static readonly (string Tag, string ClassName, string Label)[] Slots =
        [
            ("helmet", "helm", "Helm"),
            ("body_armour", "body", "Body"),
            ("gloves", "gloves", "Gloves"),
            ("boots", "boots", "Boots"),
        ];

        private static readonly string[] VariantOrder =
        [
            "Physical", "Fire", "Cold", "Lightning", "Chaos",
            "Attack", "Spell", "Ignite", "Freeze", "Shock", "Bleed", "Poison",
        ];

        private static readonly string[] TierNames =
        [
            "Lesser", "Greater", "Grand", "Exceptional", "Exquisite", "Perfect",
        ];

        public static string Render(
            LibDat2DatTable mods,
            LibDat2DatTable tags,
            LibDat2DatTable stats,
            StatDescriptionCatalog catalog,
            string? version)
        {
            string?[] tagIds = new string?[tags.RowCount];
            for (int i = 0; i < tags.RowCount; i++)
                tagIds[i] = tags.GetString(i, "Id");

            string?[] statIds = new string?[stats.RowCount];
            for (int i = 0; i < stats.RowCount; i++)
                statIds[i] = stats.GetString(i, "Id");

            var groups = new Dictionary<GroupKey, GroupBuilder>();
            for (int row = 0; row < mods.RowCount; row++)
            {
                ModEldritchInfluence influence = mods.GetInt32(row, "GenerationType") switch
                {
                    28 => ModEldritchInfluence.SearingExarch,
                    29 => ModEldritchInfluence.EaterOfWorlds,
                    _ => ModEldritchInfluence.None,
                };
                if (influence == ModEldritchInfluence.None)
                    continue;

                var effects = ReadEffects(mods, statIds, catalog, row);
                if (effects.Count == 0)
                    continue;

                Band band = effects.Exists(effect => effect.Presence == Presence.Pinnacle)
                    ? Band.Pinnacle
                    : effects.Exists(effect => effect.Presence == Presence.Unique)
                        ? Band.Unique
                        : Band.Always;
                var values = effects.Where(effect => effect.Presence == Presence.None).ToList();
                if (values.Count == 0)
                    continue;

                int tier = TierOf(mods.GetString(row, "Id"));
                if (tier == 0)
                    continue;

                foreach ((string tag, int weight) in ReadSlotWeights(mods, tagIds, row))
                {
                    var key = new GroupKey(influence, tag, FamilyKey(mods, row), values[0].Template);
                    if (!groups.TryGetValue(key, out GroupBuilder? group))
                    {
                        group = new GroupBuilder(values[0].Template);
                        groups[key] = group;
                    }

                    group.Add(band, tier, weight, CellText(values));
                }
            }

            var html = new StringBuilder();
            html.Append(Style);
            if (!string.IsNullOrWhiteSpace(version))
            {
                html.Append("<p class=\"ver\">");
                html.Append(WebUtility.HtmlEncode(version));
                html.Append("</p>");
            }

            html.Append("<div class=\"wrap\">");
            html.Append("<input type=\"radio\" name=\"inf\" id=\"inf-eater\" checked><input type=\"radio\" name=\"inf\" id=\"inf-exarch\">");
            html.Append("<input type=\"radio\" name=\"slot\" id=\"slot-helm\" checked><input type=\"radio\" name=\"slot\" id=\"slot-body\">");
            html.Append("<input type=\"radio\" name=\"slot\" id=\"slot-gloves\"><input type=\"radio\" name=\"slot\" id=\"slot-boots\">");
            html.Append("<div class=\"switch\"><label for=\"inf-eater\">Eater of Worlds</label><label for=\"inf-exarch\">Searing Exarch</label></div>");
            html.Append("<div class=\"switch\"><label for=\"slot-helm\">Helm</label><label for=\"slot-body\">Body</label><label for=\"slot-gloves\">Gloves</label><label for=\"slot-boots\">Boots</label></div>");

            foreach (var influence in Influences)
            {
                foreach (var slot in Slots)
                {
                    var rows = groups
                        .Where(pair => pair.Key.Influence == influence.Influence && pair.Key.Slot == slot.Tag)
                        .Select(pair => pair.Value.ToRow())
                        .ToList();
                    rows = CollapseVariants(rows);
                    int totalWeight = rows.Where(row => row.PoolWeight > 0).Sum(row => row.PoolWeight);
                    rows.Sort((a, b) => string.Compare(a.Category, b.Category, StringComparison.OrdinalIgnoreCase));
                    AppendSheet(html, influence, slot, rows, totalWeight);
                }
            }

            html.Append("</div>");
            return html.ToString();
        }

        private static void AppendSheet(
            StringBuilder html,
            (ModEldritchInfluence Influence, string ClassName, string Label) influence,
            (string Tag, string ClassName, string Label) slot,
            List<SheetRow> rows,
            int totalWeight)
        {
            int always = TierNames.Length;
            int unique = TierNames.Length;
            int pinnacle = TierNames.Length;
            string sheetClass = influence.ClassName + "-" + slot.ClassName;

            html.Append("<div class=\"sheet ");
            html.Append(sheetClass);
            html.Append("\"><p class=\"who\">");
            html.Append(WebUtility.HtmlEncode(influence.Label));
            html.Append(" — ");
            html.Append(WebUtility.HtmlEncode(slot.Label));
            html.Append("</p><table class=\"tiers\"><tr>");
            html.Append("<th class=\"cat\">Category</th><th>Prob.</th><th>Weight</th><th class=\"var\">Variant</th>");
            AppendBandHeader(html, "al", "Always", always);
            AppendBandHeader(html, "un", "Unique", unique);
            AppendBandHeader(html, "pi", "Pinnacle", pinnacle);
            html.Append("</tr><tr><th></th><th></th><th></th><th class=\"var\"></th>");
            AppendTierNames(html, "al");
            AppendTierNames(html, "un");
            AppendTierNames(html, "pi");
            html.Append("</tr>");

            foreach (SheetRow row in rows)
            {
                html.Append(row.Weight <= 0 ? "<tr class=\"dead\" data-row=\"" : "<tr data-row=\"");
                html.Append(WebUtility.HtmlEncode(row.Category + "\u001f" + row.Variant));
                html.Append("\"><td class=\"cat\">");
                html.Append(WebUtility.HtmlEncode(row.Category));
                html.Append("</td><td>");
                html.Append(totalWeight <= 0 || row.PoolWeight <= 0
                    ? "0%"
                    : (100d * row.PoolWeight / totalWeight).ToString("0.##", CultureInfo.InvariantCulture) + "%");
                html.Append("</td><td>");
                html.Append(row.Weight.ToString(CultureInfo.InvariantCulture));
                html.Append("</td><td class=\"var\">");
                html.Append(WebUtility.HtmlEncode(row.Variant));
                html.Append("</td>");
                AppendCells(html, "al", row.Always, always);
                AppendCells(html, "un", row.Unique, unique);
                AppendCells(html, "pi", row.Pinnacle, pinnacle);
                html.Append("</tr>");
            }

            html.Append("</table></div>");
        }

        private static void AppendTierNames(StringBuilder html, string color)
        {
            foreach (string name in TierNames)
            {
                html.Append("<th class=\"");
                html.Append(color);
                html.Append(" tier\">");
                html.Append(name);
                html.Append("</th>");
            }
        }

        private static int TierOf(string? id)
        {
            if (string.IsNullOrEmpty(id))
                return 0;

            Match match = Regex.Match(id, @"(\d+)$");
            if (!match.Success || !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int tier))
                return 0;

            return tier >= 1 && tier <= TierNames.Length ? tier : 0;
        }

        private static void AppendBandHeader(StringBuilder html, string color, string label, int count)
        {
            html.Append("<th class=\"");
            html.Append(color);
            html.Append(" grp\" colspan=\"");
            html.Append(count.ToString(CultureInfo.InvariantCulture));
            html.Append("\">");
            html.Append(label);
            html.Append("</th>");
        }

        private static void AppendCells(StringBuilder html, string color, List<string> values, int count)
        {
            for (int i = 0; i < count; i++)
            {
                html.Append("<td class=\"");
                html.Append(color);
                html.Append("\">");
                if (i < values.Count)
                    html.Append(WebUtility.HtmlEncode(values[i]));
                html.Append("</td>");
            }
        }

        private static List<SheetRow> CollapseVariants(List<SheetRow> rows)
        {
            var used = new bool[rows.Count];
            var result = new List<SheetRow>();
            for (int i = 0; i < rows.Count; i++)
            {
                if (used[i])
                    continue;

                var cluster = new List<int> { i };
                used[i] = true;
                for (int j = i + 1; j < rows.Count; j++)
                {
                    if (used[j] || rows[i].Weight != rows[j].Weight)
                        continue;
                    if (!SameValues(rows[i], rows[j]) || !OneTokenApart(rows[i].Category, rows[j].Category))
                        continue;
                    cluster.Add(j);
                    used[j] = true;
                }

                if (!TryMerge(rows, cluster, out SheetRow? merged))
                {
                    foreach (int index in cluster)
                        used[index] = index == i;
                    result.Add(rows[i]);
                    continue;
                }

                result.Add(merged!);
            }

            return result;
        }

        private static bool TryMerge(List<SheetRow> rows, List<int> cluster, out SheetRow? merged)
        {
            merged = null;
            if (cluster.Count < 2)
                return false;

            string[] first = Tokens(rows[cluster[0]].Category);
            int differAt = -1;
            var words = new List<string>();
            for (int n = 1; n < cluster.Count; n++)
            {
                string[] tokens = Tokens(rows[cluster[n]].Category);
                if (tokens.Length != first.Length)
                    return false;

                int found = -1;
                for (int token = 0; token < tokens.Length; token++)
                {
                    if (string.Equals(tokens[token], first[token], StringComparison.Ordinal))
                        continue;
                    if (found >= 0)
                        return false;
                    found = token;
                }

                if (found < 0)
                    return false;
                if (differAt < 0)
                    differAt = found;
                else if (differAt != found)
                    return false;

                words.Add(tokens[found]);
            }

            if (differAt < 0)
                return false;

            words.Add(first[differAt]);

            string[] category = (string[])first.Clone();
            words.Sort(CompareVariant);
            string variant = string.Join('/', words);
            category[differAt] = "(Variant)";
            SheetRow source = rows[cluster[0]];
            int sharedWeight = source.Weight;
            merged = new SheetRow
            {
                Category = string.Join(' ', category),
                Variant = variant,
                Weight = sharedWeight,
                PoolWeight = cluster.Sum(index => rows[index].PoolWeight),
                Always = source.Always,
                Unique = source.Unique,
                Pinnacle = source.Pinnacle,
            };
            return true;
        }

        private static int CompareVariant(string left, string right)
        {
            int leftRank = Array.FindIndex(VariantOrder, name => string.Equals(name, left, StringComparison.OrdinalIgnoreCase));
            int rightRank = Array.FindIndex(VariantOrder, name => string.Equals(name, right, StringComparison.OrdinalIgnoreCase));
            if (leftRank < 0)
                leftRank = VariantOrder.Length;
            if (rightRank < 0)
                rightRank = VariantOrder.Length;
            int rank = leftRank.CompareTo(rightRank);
            return rank != 0 ? rank : string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private static bool SameValues(SheetRow left, SheetRow right) =>
            SameList(left.Always, right.Always)
            && SameList(left.Unique, right.Unique)
            && SameList(left.Pinnacle, right.Pinnacle);

        private static bool SameList(List<string> left, List<string> right)
        {
            if (left.Count != right.Count)
                return false;
            for (int i = 0; i < left.Count; i++)
            {
                if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        private static bool OneTokenApart(string left, string right)
        {
            string[] a = Tokens(left);
            string[] b = Tokens(right);
            if (a.Length != b.Length)
                return false;

            int diffs = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                    diffs++;
            }

            return diffs == 1;
        }

        private static string[] Tokens(string text) =>
            text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        private static List<EffectStat> ReadEffects(
            LibDat2DatTable mods,
            string?[] statIds,
            StatDescriptionCatalog catalog,
            int row)
        {
            var ranges = new Dictionary<string, (int Min, int Max)>(StringComparer.OrdinalIgnoreCase);
            var pending = new List<(string StatId, int Min, int Max)>();
            for (int i = 0; i < StatKeyColumns.Length; i++)
            {
                int? statRow = mods.GetForeignKey(row, StatKeyColumns[i]);
                if (statRow is null or < 0 || (uint)statRow.Value >= (uint)statIds.Length)
                    continue;

                string? statId = statIds[statRow.Value];
                if (string.IsNullOrWhiteSpace(statId))
                    continue;

                int min = mods.GetInt32(row, $"Stat{i + 1}Min");
                int max = mods.GetInt32(row, $"Stat{i + 1}Max");
                ranges[statId] = (min, max);
                pending.Add((statId, min, max));
            }

            var effects = new List<EffectStat>(pending.Count);
            foreach ((string statId, int min, int max) in pending)
            {
                Presence presence = statId switch
                {
                    _ when statId.Equals(PinnaclePresenceStat, StringComparison.OrdinalIgnoreCase) => Presence.Pinnacle,
                    _ when statId.Equals(UniquePresenceStat, StringComparison.OrdinalIgnoreCase) => Presence.Unique,
                    _ => Presence.None,
                };
                StatTranslation? translation = catalog.ResolveTranslation(statId, min, max, ranges);
                effects.Add(new EffectStat(presence, min, max, translation?.Template ?? statId, translation?.Formats ?? ""));
            }

            return effects;
        }

        private static string CellText(List<EffectStat> values)
        {
            string template = values[0].Template;
            int hashes = template.Count(ch => ch == '#');
            if (hashes == values.Count && hashes > 1)
                return string.Join(" to ", values.Select(FormatRange));

            if (values.Count == 1)
                return FormatRange(values[0]);

            return string.Join(" / ", values.Select(FormatRange));
        }

        private static string FormatRange(EffectStat stat)
        {
            string min = FormatValue(stat.Min, stat.Formats);
            string max = FormatValue(stat.Max, stat.Formats);
            return string.Equals(min, max, StringComparison.Ordinal) ? min : min + "–" + max;
        }

        private static string FormatValue(int value, string formats)
        {
            decimal number = value;
            foreach (string token in formats.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (token.StartsWith("per_minute_to_per_second", StringComparison.Ordinal))
                    number /= 60m;
                else if (token.StartsWith("milliseconds_to_seconds", StringComparison.Ordinal)
                         || token.StartsWith("divide_by_one_thousand", StringComparison.Ordinal))
                    number /= 1000m;
                else if (token.StartsWith("divide_by_one_hundred", StringComparison.Ordinal))
                    number /= 100m;
                else if (token.StartsWith("deciseconds_to_seconds", StringComparison.Ordinal)
                         || token.StartsWith("divide_by_ten", StringComparison.Ordinal))
                    number /= 10m;
                else if (token.StartsWith("divide_by_twelve", StringComparison.Ordinal))
                    number /= 12m;
                else if (token.StartsWith("divide_by_fifteen", StringComparison.Ordinal))
                    number /= 15m;
                else if (token.StartsWith("divide_by_twenty", StringComparison.Ordinal))
                    number /= 20m;
                else if (token.StartsWith("divide_by_five", StringComparison.Ordinal))
                    number /= 5m;
                else if (token.StartsWith("divide_by_two", StringComparison.Ordinal))
                    number /= 2m;
                else if (token.Equals("negate", StringComparison.Ordinal))
                    number = -number;
            }

            return number == decimal.Truncate(number)
                ? decimal.ToInt64(number).ToString(CultureInfo.InvariantCulture)
                : number.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static List<(string Tag, int Weight)> ReadSlotWeights(
            LibDat2DatTable mods,
            string?[] tagIds,
            int row)
        {
            var spawnTags = mods.GetForeignKeyArray(row, "SpawnWeight_TagsKeys");
            var spawnValues = mods.GetInt32Array(row, "SpawnWeight_Values");
            int count = Math.Min(spawnTags.Count, spawnValues.Count);
            var hits = new List<(string Tag, int Weight)>();
            for (int i = 0; i < count; i++)
            {
                if ((uint)spawnTags[i] >= (uint)tagIds.Length)
                    continue;

                string? tag = tagIds[spawnTags[i]];
                if (tag is null || !Slots.Any(slot => string.Equals(slot.Tag, tag, StringComparison.OrdinalIgnoreCase)))
                    continue;

                hits.Add((tag, Math.Max(0, spawnValues[i])));
            }

            var positive = hits.Where(hit => hit.Weight > 0).ToList();
            if (positive.Count > 0)
                return positive;

            return hits.Count == 1 ? hits : [];
        }

        private static string FamilyKey(LibDat2DatTable mods, int row)
        {
            var families = mods.GetForeignKeyArray(row, "Families");
            if (families.Count > 0)
                return "f" + families[0].ToString(CultureInfo.InvariantCulture);

            string id = mods.GetString(row, "Id") ?? "row" + row.ToString(CultureInfo.InvariantCulture);
            id = Regex.Replace(id, "(Unique|Pinnacle)Presence\\d+$", "", RegexOptions.IgnoreCase);
            return "id:" + Regex.Replace(id, "\\d+$", "");
        }

        private const string Style = """
            <style>
            .ver { margin:0 0 8px; color:#9aa0a6; }
            .switch { display:flex; gap:6px; flex-wrap:wrap; margin:0 0 8px; }
            .switch label { border:1px solid #555; border-radius:4px; padding:2px 10px; cursor:pointer; }
            .wrap input { position:absolute; opacity:0; width:0; height:0; }
            .wrap:has(#inf-eater:checked) label[for="inf-eater"] { color:#8ec8ff; border-color:#8ec8ff; }
            .wrap:has(#inf-exarch:checked) label[for="inf-exarch"] { color:#ff8d7a; border-color:#ff8d7a; }
            .wrap:has(#slot-helm:checked) label[for="slot-helm"],
            .wrap:has(#slot-body:checked) label[for="slot-body"],
            .wrap:has(#slot-gloves:checked) label[for="slot-gloves"],
            .wrap:has(#slot-boots:checked) label[for="slot-boots"] { color:#F2F3F5; border-color:#F2F3F5; }
            .sheet { display:none; }
            .wrap:has(#inf-eater:checked):has(#slot-helm:checked) .eater-helm,
            .wrap:has(#inf-eater:checked):has(#slot-body:checked) .eater-body,
            .wrap:has(#inf-eater:checked):has(#slot-gloves:checked) .eater-gloves,
            .wrap:has(#inf-eater:checked):has(#slot-boots:checked) .eater-boots,
            .wrap:has(#inf-exarch:checked):has(#slot-helm:checked) .exarch-helm,
            .wrap:has(#inf-exarch:checked):has(#slot-body:checked) .exarch-body,
            .wrap:has(#inf-exarch:checked):has(#slot-gloves:checked) .exarch-gloves,
            .wrap:has(#inf-exarch:checked):has(#slot-boots:checked) .exarch-boots { display:block; }
            .who { margin:0 0 8px; font-weight:600; }
            table.tiers { font-size:12px; white-space:nowrap; border-collapse:collapse; }
            table.tiers th, table.tiers td { text-align:right; padding:2px 6px; }
            table.tiers .cat, table.tiers .var { text-align:left; }
            table.tiers .grp { text-align:center; }
            table.tiers th.tier { font-size:10px; font-weight:600; }
            table.tiers .al { color:#9aaa4a; }
            table.tiers .un { color:#d4b24c; }
            table.tiers .pi { color:#e15a52; }
            table.tiers th { position:sticky; top:0; background:#1E1F22; }
            table.tiers tr.dead td { opacity:0.55; }
            table.tiers tr.dead td.cat { text-decoration:line-through; }
            </style>
            """;

        private readonly record struct GroupKey(ModEldritchInfluence Influence, string Slot, string Family, string Template);

        private enum Band { Always, Unique, Pinnacle }

        private enum Presence { None, Unique, Pinnacle }

        private readonly record struct EffectStat(Presence Presence, int Min, int Max, string Template, string Formats);

        private sealed class GroupBuilder(string category)
        {
            private readonly string[] _always = Blank();
            private readonly string[] _unique = Blank();
            private readonly string[] _pinnacle = Blank();
            private readonly int[] _weights = new int[TierNames.Length];
            private readonly bool[] _weightSet = new bool[TierNames.Length];

            public void Add(Band band, int tier, int weight, string cell)
            {
                if (tier < 1 || tier > TierNames.Length)
                    return;

                int index = tier - 1;
                var target = band switch
                {
                    Band.Unique => _unique,
                    Band.Pinnacle => _pinnacle,
                    _ => _always,
                };
                target[index] = cell;
                if (!_weightSet[index] || weight > _weights[index])
                {
                    _weights[index] = weight;
                    _weightSet[index] = true;
                }
            }

            public SheetRow ToRow()
            {
                int weight = 0;
                for (int i = 0; i < _weights.Length; i++)
                {
                    if (_weightSet[i] && _weights[i] > weight)
                        weight = _weights[i];
                }

                return new SheetRow
                {
                    Category = category,
                    Weight = weight,
                    PoolWeight = weight,
                    Always = [.. _always],
                    Unique = [.. _unique],
                    Pinnacle = [.. _pinnacle],
                };
            }

            private static string[] Blank() => Enumerable.Repeat("", TierNames.Length).ToArray();
        }

        private sealed class SheetRow
        {
            public string Category { get; init; } = "";
            public string Variant { get; init; } = "";
            public int Weight { get; init; }
            public int PoolWeight { get; init; }
            public List<string> Always { get; init; } = [];
            public List<string> Unique { get; init; } = [];
            public List<string> Pinnacle { get; init; } = [];
        }
    }
}

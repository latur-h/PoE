using PoE.dlls.Gamble.Modifiers;
using System.Text.RegularExpressions;
using PoE.dlls.Logger;

namespace PoE.dlls.Gamble.Modes
{
    public enum MapRuleFailure
    {
        None,
        Exclude,
        Include,
        Stats,
        NoMods,
    }

    public readonly record struct MapRulesResult(
        bool IsMap,
        bool IsRare,
        bool IsCorrupted,
        int ModCount,
        int AffixModCount,
        MapRuleFailure Failure,
        bool RulesPassed)
    {
        public bool ExcludeHit => Failure == MapRuleFailure.Exclude;
    }

    public static class MapRulesEvaluator
    {
        private static readonly Regex MapClassRegex = new(
            @"item\sclass:\s(?>maps|expedition logbooks)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex RarityRareRegex = new(
            @"Rarity:\s*Rare",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RarityMagicRegex = new(
            @"Rarity:\s*Magic",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RarityNormalRegex = new(
            @"Rarity:\s*Normal",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex CorruptedRegex = new(
            @"(?m)^Corrupted\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex StatSegmentRegex = new(
            @"(?<type>[^:;]+):(?<number>\d+);?",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex HeaderStatLineRegex = new(
            @"(?m)^(?<label>.+?):\s\+(?<number>\d+)%\s\(augmented\)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static bool IsRare(string itemContent) => RarityRareRegex.IsMatch(itemContent);

        public static bool IsMagic(string itemContent) => RarityMagicRegex.IsMatch(itemContent);

        public static bool IsNormal(string itemContent) => RarityNormalRegex.IsMatch(itemContent);

        public static bool IsCorrupted(string itemContent) => CorruptedRegex.IsMatch(itemContent);

        public static MapRulesResult Evaluate(string itemContent, IReadOnlyList<Rule> rules, bool logMods = true)
        {
            if (!MapClassRegex.IsMatch(itemContent))
                return new MapRulesResult(false, false, false, 0, 0, MapRuleFailure.None, false);

            bool isRare = IsRare(itemContent);
            bool isCorrupted = IsCorrupted(itemContent);
            var modifiers = ParseModifiers(itemContent, logMods);
            int modCount = modifiers.Count;
            int affixModCount = CountAffixMods(modifiers);

            if (modCount == 0)
                return new MapRulesResult(true, isRare, isCorrupted, 0, 0, MapRuleFailure.NoMods, false);

            if (!CheckStats(itemContent, rules))
                return new MapRulesResult(true, isRare, isCorrupted, modCount, affixModCount, MapRuleFailure.Stats, false);

            var include = rules.Where(x => x.Role == RuleRole.Include).ToList();
            var exclude = rules.Where(x => x.Role == RuleRole.Exclude).ToList();
            int includeCount = 0;

            foreach (var mod in modifiers)
            {
                foreach (var rule in exclude)
                {
                    if (Regex.IsMatch(mod.Name, rule.Content, RegexOptions.IgnoreCase))
                        return new MapRulesResult(true, isRare, isCorrupted, modCount, affixModCount, MapRuleFailure.Exclude, false);
                }

                foreach (var rule in include)
                {
                    if (Regex.IsMatch(mod.Name, rule.Content, RegexOptions.IgnoreCase))
                        includeCount++;
                }
            }

            bool rulesPassed = include.Count == includeCount;
            return new MapRulesResult(
                true,
                isRare,
                isCorrupted,
                modCount,
                affixModCount,
                rulesPassed ? MapRuleFailure.None : MapRuleFailure.Include,
                rulesPassed);
        }

        public static int CountAffixMods(IReadOnlyList<Modifier> modifiers) =>
            modifiers.Count(m => m.Type is ModifierType.Prefix or ModifierType.Suffix);

        private static bool CheckStats(string itemContent, IReadOnlyList<Rule> rules)
        {
            var statRules = rules
                .Where(x => x.Role == RuleRole.Stat && !string.IsNullOrEmpty(x.Content))
                .ToList();

            if (statRules.Count == 0)
                return true;

            foreach (var rule in statRules)
            {
                if (!CheckStatContent(itemContent, rule.Content.Trim()))
                    return false;
            }

            return true;
        }

        private static bool CheckStatContent(string itemContent, string content)
        {
            MatchCollection segments = StatSegmentRegex.Matches(content);
            if (segments.Count == 0)
                return false;

            foreach (Match segment in segments)
            {
                string type = segment.Groups["type"].Value.Trim();
                if (!int.TryParse(segment.Groups["number"].Value, out int minimum))
                    return false;

                if (string.Equals(type, "mods", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(type, "affixes", StringComparison.OrdinalIgnoreCase))
                {
                    if (!CheckModCountStat(itemContent, type, minimum))
                        return false;
                    continue;
                }

                int mapValue = ReadHeaderStat(itemContent, type);
                GamblerLog.Debug($"{type} {mapValue} vs {minimum}");
                if (mapValue < minimum)
                    return false;
            }

            return true;
        }

        private static bool CheckModCountStat(string itemContent, string kind, int minimum)
        {
            var modifiers = ParseModifiers(itemContent, logMods: false);
            int count = string.Equals(kind, "affixes", StringComparison.OrdinalIgnoreCase)
                ? CountAffixMods(modifiers)
                : modifiers.Count;

            GamblerLog.Debug($"Affixes {count} vs {minimum}");
            return count >= minimum;
        }

        private static int ReadHeaderStat(string itemContent, string ruleType)
        {
            int suffix = -1;
            foreach (Match line in HeaderStatLineRegex.Matches(itemContent))
            {
                string label = line.Groups["label"].Value.Trim();
                if (!int.TryParse(line.Groups["number"].Value, out int number))
                    continue;

                if (label.StartsWith("More ", StringComparison.OrdinalIgnoreCase))
                    label = label["More ".Length..].Trim();

                if (string.Equals(label, ruleType, StringComparison.OrdinalIgnoreCase))
                    return number;

                if (suffix < 0 && label.EndsWith(" " + ruleType, StringComparison.OrdinalIgnoreCase))
                    suffix = number;
            }

            return Math.Max(suffix, 0);
        }

        private static List<Modifier> ParseModifiers(string itemContent, bool logMods)
        {
            Regex getModifiers = new(@"\{.*?\}.*?(?={|--------|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            Regex getType = new(@"\{.*?(?'Type'implicit|prefix|suffix).*?\}", RegexOptions.IgnoreCase);
            Regex getName = new(@"\{.*?""(?'Name'.*?)"".*?\}", RegexOptions.IgnoreCase);
            Regex getTier = new(@"\{.*?\(Tier:\s(?'Tier'\d+)\).*?\}", RegexOptions.IgnoreCase);
            Regex getContent = new(@"}(?'Content'.*?)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);

            var mods = getModifiers.Matches(itemContent);
            List<Modifier> modifiers = [];

            if (logMods)
                GamblerLog.DebugSeparator();

            foreach (var mod in mods.Cast<Match>())
            {
                ModifierType type = Enum.Parse<ModifierType>(getType.Match(mod.Value).Groups["Type"].Value.Trim());

                string name = getName.IsMatch(mod.Value)
                    ? getName.Match(mod.Value).Groups["Name"].Value.Trim()
                    : string.Empty;

                int tier = getTier.IsMatch(mod.Value)
                    ? int.Parse(getTier.Match(mod.Value).Groups["Tier"].Value.Trim())
                    : 0;

                string content = getContent.Match(mod.Value).Groups["Content"].Value.Trim();
                content = GambleModContentMatcher.NormalizeItemModContent(content);

                if (logMods && !Regex.IsMatch(content, @"fractured", RegexOptions.IgnoreCase))
                    GamblerLog.DebugMod(type, tier, name, content);

                modifiers.Add(new Modifier(type, tier, name, content));
            }

            return modifiers;
        }
    }
}

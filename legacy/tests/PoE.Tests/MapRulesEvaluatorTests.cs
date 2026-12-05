using PoE.dlls.Gamble;
using PoE.dlls.Gamble.Modes;
using PoE.dlls.Gamble.Modifiers;
using Xunit;

namespace PoE.Tests;

public class MapRulesEvaluatorTests
{
    private const string SixModMapWithAugmentedStats = """
        Item Class: Maps
        Rarity: Rare
        Savage Journey
        Map (Tier 16)
        --------
        Atlas Drops: +72% (augmented)
        Item Rarity: +43% (augmented)
        Monster Pack Size: +28% (augmented)
        --------
        Item Level: 85
        --------
        Monster Level: 83
        --------
        Area contains an Empowered Mirage which covers the entire Map (enchant)
        --------
        { Prefix Modifier "Shocking" (Tier: 1) — Damage, Physical, Elemental, Lightning }
        Monsters deal 97(90-110)% extra Physical Damage as Lightning
        { Prefix Modifier "Conflagrating" (Tier: 1) — Elemental, Fire, Ailment }
        All Monster Damage from Hits always Ignites — Unscalable Value
        { Prefix Modifier "Ceremonial" (Tier: 1) }
        Area contains many Totems — Unscalable Value
        { Suffix Modifier "of Enfeeblement" (Tier: 1) — Caster, Curse }
        Players are Cursed with Enfeeble
        { Suffix Modifier "of Endurance" (Tier: 1) }
        Monsters gain an Endurance Charge on Hit
        { Suffix Modifier "of Bloodlines" (Tier: 1) }
        27(20-30)% increased Magic Monsters
        --------
        Travel to a Map of this tier or lower by using this in a personal Map Device. Maps can only be used once.
        """;

    [Fact]
    public void Evaluate_counts_six_affixes_with_augmented_stat_lines_present()
    {
        var result = MapRulesEvaluator.Evaluate(SixModMapWithAugmentedStats, [], logMods: false);

        Assert.True(result.IsMap);
        Assert.True(result.IsRare);
        Assert.Equal(6, result.ModCount);
        Assert.Equal(6, result.AffixModCount);
    }

    [Fact]
    public void Evaluate_keeps_affix_count_when_stat_rules_fail()
    {
        var rules = new List<Rule>
        {
            new(RuleRole.Stat, ModifierType.Any, 0, "Atlas drops:99;"),
        };

        var result = MapRulesEvaluator.Evaluate(SixModMapWithAugmentedStats, rules, logMods: false);

        Assert.Equal(MapRuleFailure.Stats, result.Failure);
        Assert.False(result.RulesPassed);
        Assert.Equal(6, result.ModCount);
        Assert.Equal(6, result.AffixModCount);
    }

    [Fact]
    public void Evaluate_ignores_none_line_even_when_text_looks_like_a_stat()
    {
        var rules = new List<Rule>
        {
            new(RuleRole.None, ModifierType.Any, 0, "Atlas drops:99;"),
        };

        var result = MapRulesEvaluator.Evaluate(SixModMapWithAugmentedStats, rules, logMods: false);

        Assert.Equal(MapRuleFailure.None, result.Failure);
        Assert.True(result.RulesPassed);
    }

    [Fact]
    public void Evaluate_affixes_stat_rule_requires_minimum_affix_count()
    {
        var rules = new List<Rule>
        {
            new(RuleRole.Stat, ModifierType.Prefix, 0, "affixes:8;"),
        };

        var result = MapRulesEvaluator.Evaluate(SixModMapWithAugmentedStats, rules, logMods: false);

        Assert.Equal(MapRuleFailure.Stats, result.Failure);
        Assert.False(result.RulesPassed);
    }

    [Fact]
    public void MapCorruptRulesHelper_adds_eight_affix_rule_when_enabled()
    {
        var rules = new List<Rule> { new(RuleRole.Include, ModifierType.Prefix, 0, "foo") };

        var augmented = MapCorruptRulesHelper.RulesForPostCorruptEvaluation(rules, requireEightAffixes: true);

        Assert.Equal(2, augmented.Count);
        Assert.Contains(augmented, r => r.Content == MapCorruptRulesHelper.EightAffixStatRule);
    }

    [Fact]
    public void IsMagic_and_IsNormal_detect_rarity_lines()
    {
        const string magicMap = """
            Item Class: Maps
            Rarity: Magic
            """;

        const string normalMap = """
            Item Class: Maps
            Rarity: Normal
            """;

        Assert.True(MapRulesEvaluator.IsMagic(magicMap));
        Assert.False(MapRulesEvaluator.IsNormal(magicMap));
        Assert.True(MapRulesEvaluator.IsNormal(normalMap));
        Assert.False(MapRulesEvaluator.IsMagic(normalMap));
    }

    [Fact]
    public void CountAffixMods_ignores_implicit_blocks()
    {
        var modifiers = new List<Modifier>
        {
            new(ModifierType.Prefix, 1, "A", "line"),
            new(ModifierType.Suffix, 1, "B", "line"),
            new(ModifierType.Implicit, 0, "Quantity", "line"),
        };

        Assert.Equal(2, MapRulesEvaluator.CountAffixMods(modifiers));
    }

    [Fact]
    public void IsCorrupted_detects_corrupted_flag_at_end_of_clipboard()
    {
        const string corruptedMap = """
            Item Class: Maps
            Rarity: Rare
            Miracle Portent
            Map (Tier 16)
            --------
            Travel to a Map of this tier or lower by using this in a personal Map Device. Maps can only be used once.
            --------
            Corrupted
            """;

        Assert.True(MapRulesEvaluator.IsCorrupted(corruptedMap));
        Assert.False(MapRulesEvaluator.IsCorrupted(SixModMapWithAugmentedStats));
    }

    [Fact]
    public void Evaluate_sets_IsCorrupted_on_corrupted_maps()
    {
        const string corruptedMap = """
            Item Class: Maps
            Rarity: Rare
            Miracle Portent
            Map (Tier 16)
            --------
            { Prefix Modifier "Antagonist's" (Tier: 1) }
            20% increased number of Rare Monsters
            --------
            Travel to a Map of this tier or lower by using this in a personal Map Device. Maps can only be used once.
            --------
            Corrupted
            """;

        var result = MapRulesEvaluator.Evaluate(corruptedMap, [], logMods: false);

        Assert.True(result.IsMap);
        Assert.True(result.IsCorrupted);
    }

    [Fact]
    public void Evaluate_matches_header_stats_as_separate_segments()
    {
        const string map = """
            Item Class: Maps
            Rarity: Rare
            Profane Solitude
            Map (Tier 16)
            --------
            Atlas Drops: +58% (augmented)
            Item Rarity: +81% (augmented)
            Monster Pack Size: +22% (augmented)
            More Threads: +35% (augmented)
            --------
            Item Level: 84
            --------
            Monster Level: 83
            --------
            { Implicit Modifier }
            Area is Influenced by the Originator's Memories — Unscalable Value
            --------
            { Prefix Modifier "Enthralled" (Tier: 1) }
            Unique Bosses are Possessed
            { Prefix Modifier "Shocking" — Damage, Physical, Elemental, Lightning }
            Monsters deal 100(90-110)% extra Physical Damage as Lightning
            { Prefix Modifier "Fecund" — Life }
            46(40-49)% more Monster Life
            { Suffix Modifier "of Miring" (Tier: 1) }
            Players have 29(30-25)% less Defences
            --------
            Travel to a Map of this tier or lower by using this in a personal Map Device. Maps can only be used once.
            """;

        var passed = MapRulesEvaluator.Evaluate(
            map,
            [new(RuleRole.Stat, ModifierType.Any, 0, "Atlas drops:58;Rarity:81;Pack size:22;Threads:35;")],
            logMods: false);
        var rarityOnly = MapRulesEvaluator.Evaluate(
            map,
            [new(RuleRole.Stat, ModifierType.Any, 0, "Rarity:80;")],
            logMods: false);
        var threadsTooHigh = MapRulesEvaluator.Evaluate(
            map,
            [new(RuleRole.Stat, ModifierType.Any, 0, "Atlas drops:58;Threads:36;")],
            logMods: false);

        Assert.True(passed.RulesPassed);
        Assert.True(rarityOnly.RulesPassed);
        Assert.Equal(MapRuleFailure.Stats, threadsTooHigh.Failure);
    }
}

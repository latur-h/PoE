using PoE.dlls.GameData;
using Xunit;

namespace PoE.Tests;

public class MapStatSuggestionStrategyTests
{
    [Fact]
    public void Search_offers_currency_and_rarity_instead_of_mods()
    {
        IReadOnlyList<ModSuggestionItem> items = MapStatSuggestionStrategy.Instance.Search(null!, "", 20, 0);

        Assert.Contains(items, item => item.ModName == "Currency" && item.ModContent == "Currency:40;");
        Assert.Contains(items, item => item.ModName == "Atlas drops" && item.ModContent == "Atlas drops:40;");
        Assert.Contains(items, item => item.ModName == "Rarity" && item.ModContent == "Rarity:40;");
        Assert.Contains(items, item => item.ModName == "Pack size" && item.ModContent == "Pack size:40;");
        Assert.DoesNotContain(items, item => item.ModContent.Contains("ad80", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(items, item => item.ModName.Contains("Splitting", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Search_filters_the_segment_after_a_semicolon()
    {
        IReadOnlyList<ModSuggestionItem> items = MapStatSuggestionStrategy.Instance.Search(null!, "Currency:40;thr", 20, 0);

        Assert.Single(items);
        Assert.Equal("Threads:40;", items[0].ModContent);
    }

    [Fact]
    public void FormatInsert_keeps_the_segments_already_typed()
    {
        var threads = new ModSuggestionItem { ModName = "Threads", ModContent = "Threads:40;" };

        string inserted = MapStatSuggestionStrategy.Instance.FormatInsert(threads, "Currency:40;thr");

        Assert.Equal("Currency:40;Threads:40;", inserted);
    }
}

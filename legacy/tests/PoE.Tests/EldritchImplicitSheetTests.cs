using PoE.dlls.GameData;
using Xunit;

namespace PoE.Tests;

public class EldritchImplicitSheetTests
{
    [Fact]
    public void Client_version_is_the_global_tag()
    {
        const string gameFolder = @"L:\PoE";
        if (!Directory.Exists(gameFolder))
            return;

        Assert.Equal("3.30.0", GameClientVersion.TryRead(gameFolder));
    }

    [Fact]
    public void Sheet_uses_mod_values_and_client_version()
    {
        const string gameFolder = @"L:\PoE";
        if (!Directory.Exists(gameFolder))
            return;

        string schemaPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PoE",
            "schema.min.json");

        using GameArchiveSession archive = new(gameFolder);
        Assert.True(archive.TryReadRequiredDatFile("data/mods.datc64", out byte[] modsBytes, out _, out _));
        Assert.True(archive.TryReadRequiredDatFile("data/tags.datc64", out byte[] tagsBytes, out _, out _));
        Assert.True(archive.TryReadRequiredDatFile("data/stats.datc64", out byte[] statsBytes, out _, out _));

        string? version = GameClientVersion.TryRead(gameFolder);
        var (catalog, _) = StatDescriptionParser.ParseEnglishTemplatesFromFiles(archive.ReadStatDescriptionFiles());
        string html = EldritchImplicitSheet.Render(
            LibDat2DatTable.Load(modsBytes, "mods", schemaPath),
            LibDat2DatTable.Load(tagsBytes, "tags", schemaPath),
            LibDat2DatTable.Load(statsBytes, "stats", schemaPath),
            catalog,
            version);

        Assert.Contains("3.30.0", html);
        Assert.Contains("Energy Shield Recharge Rate", html);
        Assert.Contains(">21<", html);
        Assert.Contains("Eater of Worlds — Helm", html);
        Assert.Contains("taken as (Variant)", html);
        Assert.Contains("Avoid being (Variant)", html);
        Assert.Contains("Fire/Cold/Lightning", html);
        Assert.Contains(">Lesser<", html);
        Assert.Contains(">Greater<", html);
        Assert.Contains(">Perfect<", html);
        Assert.DoesNotContain("taken as Fire Damage", html);
    }

    [Fact]
    public void Diff_marks_a_changed_cell_and_a_removed_row()
    {
        const string selected = """
            <style></style><div class="sheet eater-helm"><table class="tiers"><tr><th>Category</th></tr>
            <tr data-row="Life&#x1f;"><td class="cat">Life</td><td>1%</td><td>500</td><td class="var"></td><td class="al">10</td></tr>
            </table></div>
            """;
        const string previous = """
            <div class="sheet eater-helm"><table class="tiers"><tr><th>Category</th></tr>
            <tr data-row="Life&#x1f;"><td class="cat">Life</td><td>1%</td><td>500</td><td class="var"></td><td class="al">8</td></tr>
            <tr data-row="Mana&#x1f;"><td class="cat">Mana</td><td>1%</td><td>500</td><td class="var"></td><td class="al">4</td></tr>
            </table></div>
            """;

        string diff = EldritchSheetDiff.Build(selected, previous);

        Assert.Contains("class=\"al chg\"", diff);
        Assert.Contains("class=\"gone\"", diff);
        Assert.Contains(">Mana<", diff);
    }
}

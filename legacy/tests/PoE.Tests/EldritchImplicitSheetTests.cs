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
        Assert.DoesNotContain("taken as Fire Damage", html);
    }
}

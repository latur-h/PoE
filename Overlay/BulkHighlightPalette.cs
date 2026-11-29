using System.Windows.Media;

namespace PoE.Overlay;

public sealed class HighlightSwatch
{
    public required string Name { get; init; }

    public required SolidColorBrush Brush { get; init; }
}

public static class BulkHighlightPalette
{
    public const string Broken = "Red";
    public const string Safe = "Amber";
    public const string Six = "Green";
    public const string HighTier = "Cyan";

    private static readonly (string Name, byte R, byte G, byte B)[] Named =
    [
        ("Red", 0xE2, 0x4B, 0x4B),
        ("Amber", 0xE0, 0xA8, 0x3A),
        ("Green", 0x3B, 0xA5, 0x5D),
        ("Cyan", 0x3D, 0xB8, 0xE0),
        ("Blue", 0x3D, 0x8B, 0xFF),
        ("Violet", 0x9B, 0x6D, 0xFF),
    ];

    public static IReadOnlyList<HighlightSwatch> Swatches { get; } = Named.Select(color =>
    {
        var brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        brush.Freeze();
        return new HighlightSwatch { Name = color.Name, Brush = brush };
    }).ToList();

    public static string Normalize(string? name, string fallback)
    {
        var match = Swatches.FirstOrDefault(swatch => string.Equals(swatch.Name, name, StringComparison.OrdinalIgnoreCase));
        return match?.Name ?? fallback;
    }

    public static (Color Fill, Color Stroke) Paint(string? name, string fallback)
    {
        var resolved = Normalize(name, fallback);
        var swatch = Swatches.First(item => item.Name == resolved);
        var color = swatch.Brush.Color;
        return (Color.FromArgb(90, color.R, color.G, color.B), Color.FromArgb(220, color.R, color.G, color.B));
    }
}

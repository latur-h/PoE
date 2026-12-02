using System.IO;
using System.Reflection;

namespace PoE.Notes;

internal static class EldritchImplicitsNote
{
    public const string Id = "eldritch-implicits";

    public static string Markdown { get; } = Load();

    private static string Load()
    {
        var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PoE.Notes.EldritchImplicits.html");
        if (stream is null)
            return "";

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

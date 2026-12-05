using PoE.Config;

namespace PoE.Notes;

internal static class EldritchNoteStore
{
    public static event Action? Changed;

    public static void Write(UserConfig config, string markdown, string? version)
    {
        NotesConfig notes = config.Notes ??= new NotesConfig();
        List<NotesProfileConfig> profiles = notes.Profiles;
        NotesProfileConfig? profile = profiles.FirstOrDefault(item =>
            string.Equals(item.Id, EldritchImplicitsNote.Id, StringComparison.Ordinal));
        if (profile is null)
        {
            var used = profiles.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var name = "Implicits";
            if (used.Contains(name))
                name = "Eldritch implicits";
            var suffix = 2;
            while (used.Contains(name))
                name = $"Eldritch implicits {suffix++}";

            profile = new NotesProfileConfig
            {
                Id = EldritchImplicitsNote.Id,
                Name = name,
            };
            profiles.Add(profile);
        }

        profile.Sheets ??= [];
        string key = version ?? "";
        EldritchSheetCopy? sheet = profile.Sheets.FirstOrDefault(item =>
            string.Equals(item.Version, key, StringComparison.Ordinal));
        if (sheet is null)
        {
            sheet = new EldritchSheetCopy { Version = key };
            profile.Sheets.Add(sheet);
        }

        sheet.Markdown = markdown;
        ApplyLatest(profile);
        UserConfigFile.UpdateNotesProfiles(notes.ActiveProfileName, profiles);
        Changed?.Invoke();
    }

    public static void Normalize(NotesProfileConfig profile)
    {
        if (!string.Equals(profile.Id, EldritchImplicitsNote.Id, StringComparison.Ordinal))
            return;

        profile.Sheets ??= [];
        if (profile.Sheets.Count == 0 && !string.IsNullOrWhiteSpace(profile.Markdown))
        {
            profile.Sheets.Add(new EldritchSheetCopy
            {
                Version = profile.SheetVersion ?? "",
                Markdown = profile.Markdown,
            });
        }

        ApplyLatest(profile);
    }

    public static IReadOnlyList<string> VersionsDescending(NotesProfileConfig profile)
    {
        profile.Sheets ??= [];
        return profile.Sheets
            .Select(sheet => sheet.Version ?? "")
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(version => version, VersionComparer.Instance)
            .ToList();
    }

    public static string MarkdownFor(NotesProfileConfig profile, string version)
    {
        profile.Sheets ??= [];
        return profile.Sheets.FirstOrDefault(sheet => string.Equals(sheet.Version, version, StringComparison.Ordinal))?.Markdown
            ?? "";
    }

    public static string Display(string version) =>
        string.IsNullOrWhiteSpace(version) ? "Saved" : version;

    public static string FromDisplay(string? display) =>
        string.IsNullOrWhiteSpace(display) || string.Equals(display, "Saved", StringComparison.Ordinal) || string.Equals(display, "Off", StringComparison.Ordinal)
            ? ""
            : display;

    private static void ApplyLatest(NotesProfileConfig profile)
    {
        string? latest = VersionsDescending(profile).FirstOrDefault();
        if (latest is null)
            return;

        profile.SheetVersion = latest;
        profile.Markdown = MarkdownFor(profile, latest);
    }

    private sealed class VersionComparer : IComparer<string>
    {
        public static readonly VersionComparer Instance = new();

        public int Compare(string? left, string? right)
        {
            int[] a = Parts(left);
            int[] b = Parts(right);
            int count = Math.Max(a.Length, b.Length);
            for (int i = 0; i < count; i++)
            {
                int av = i < a.Length ? a[i] : 0;
                int bv = i < b.Length ? b[i] : 0;
                int cmp = av.CompareTo(bv);
                if (cmp != 0)
                    return cmp;
            }

            return string.Compare(left, right, StringComparison.Ordinal);
        }

        private static int[] Parts(string? version)
        {
            if (string.IsNullOrWhiteSpace(version))
                return [];

            var numbers = new List<int>();
            foreach (string part in version.Split('.'))
            {
                if (!int.TryParse(part, out int number))
                    break;
                numbers.Add(number);
            }

            return numbers.ToArray();
        }
    }
}

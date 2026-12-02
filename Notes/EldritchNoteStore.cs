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

        profile.Markdown = markdown;
        profile.SheetVersion = version ?? "";
        UserConfigFile.UpdateNotesProfiles(notes.ActiveProfileName, profiles);
        Changed?.Invoke();
    }
}

namespace PoE.dlls.GameData
{
    public sealed class MapStatSuggestionStrategy : IModSuggestionStrategy
    {
        public static MapStatSuggestionStrategy Instance { get; } = new();

        private static readonly (string Label, string Insert)[] Entries =
        [
            ("Atlas drops", "Atlas drops:40;"),
            ("Rarity", "Rarity:40;"),
            ("Pack size", "Pack size:40;"),
            ("Currency", "Currency:40;"),
            ("Maps", "Maps:40;"),
            ("Threads", "Threads:40;"),
            ("Divination Cards", "Divination Cards:40;"),
            ("Mods", "mods:6;"),
            ("Affixes", "affixes:8;"),
        ];

        public bool UsesModCatalog => false;

        public int MinimumTermLength => 0;

        public IReadOnlyList<ModSuggestionItem> Search(ModCacheDatabase database, string term, int limit, int offset)
        {
            string tail = Tail(term);
            return Entries
                .Where(entry => tail.Length == 0
                    || entry.Label.Contains(tail, StringComparison.OrdinalIgnoreCase)
                    || entry.Insert.Contains(tail, StringComparison.OrdinalIgnoreCase))
                .Skip(offset)
                .Take(limit)
                .Select(entry => new ModSuggestionItem { ModName = entry.Label, ModContent = entry.Insert })
                .ToList();
        }

        public string FormatDisplay(ModSuggestionItem item, string searchTerm) =>
            $"{item.ModName} — {item.ModContent}";

        public string FormatInsert(ModSuggestionItem item, string searchTerm)
        {
            int split = searchTerm.LastIndexOf(';');
            string prefix = split >= 0 ? searchTerm[..(split + 1)] : "";
            return prefix + item.ModContent;
        }

        public int SuggestionPopupMinWidth => 360;

        private static string Tail(string term)
        {
            int split = term.LastIndexOf(';');
            string tail = split >= 0 ? term[(split + 1)..] : term;
            return tail.Trim();
        }
    }
}

using PoE.dlls.GameData;

namespace PoE.GameData;

public static class GameDataSession
{
    public static ModCacheDatabase Database { get; } = new();

    public static ModSuggestionService Suggestions { get; } = new(Database);

    public static GameDataRefreshService Refresh { get; } = new(Database);

    public static int CachedCount()
    {
        try
        {
            return Database.HasEntries ? Database.Count() : 0;
        }
        catch
        {
            return 0;
        }
    }
}

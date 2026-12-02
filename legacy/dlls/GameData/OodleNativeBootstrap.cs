namespace PoE.dlls.GameData
{
    internal static class OodleNativeBootstrap
    {
        internal static readonly string[] DllNames =
        [
            "oo2core_8_win64.dll",
            "oo2core_7_win64.dll",
            "oo2core_6_win64.dll",
            "oo2core.dll",
        ];

        /// <summary>
        /// Loads Oodle from the game install. A copy beside the app is used only when that folder does not have one.
        /// </summary>
        public static string? Resolve(string gameFolder) =>
            FindInFolder(gameFolder) ?? FindInFolder(AppContext.BaseDirectory);

        private static string? FindInFolder(string folder)
        {
            foreach (string name in DllNames)
            {
                string path = Path.Combine(folder, name);
                if (File.Exists(path))
                    return path;
            }

            return null;
        }
    }
}

namespace PoE.dlls.Gamble
{
    public enum RuleRole
    {
        None,
        Exclude,
        Optional,
        Required,
        Include,
        Stat,
    }

    internal static class RuleRoleMapper
    {
        public static bool IsMapMode(GambleType type) =>
            type is GambleType.Map or GambleType.MapExalt or GambleType.MapT17;

        public static bool IsRoleColumnVisible(GambleType type) => type != GambleType.Chromatic;

        public static string GetDisplayName(RuleRole role) => role switch
        {
            RuleRole.None => "None",
            RuleRole.Exclude => "Exclude",
            RuleRole.Optional => "Optional",
            RuleRole.Required => "Required",
            RuleRole.Include => "Include",
            RuleRole.Stat => "Stat",
            _ => "None",
        };

        public static RuleRole FromDisplayName(GambleType type, string? displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
                return RuleRole.None;

            foreach (RuleRole role in GetRolesForMode(type))
            {
                if (string.Equals(GetDisplayName(role), displayName.Trim(), StringComparison.OrdinalIgnoreCase))
                    return role;
            }

            return RuleRole.None;
        }

        public static IReadOnlyList<RuleRole> GetRolesForMode(GambleType type)
        {
            if (type == GambleType.Chromatic)
                return [];

            if (IsMapMode(type))
                return [RuleRole.None, RuleRole.Stat, RuleRole.Include, RuleRole.Exclude];

            return [RuleRole.None, RuleRole.Required, RuleRole.Optional, RuleRole.Exclude];
        }
    }
}

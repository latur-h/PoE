using PoE.dlls.Gamble;
using Xunit;

namespace PoE.Tests;

public class RuleRoleMapperTests
{
    [Fact]
    public void Map_roles_keep_stat_separate_from_none()
    {
        IReadOnlyList<RuleRole> roles = RuleRoleMapper.GetRolesForMode(GambleType.Map);

        Assert.Contains(RuleRole.None, roles);
        Assert.Contains(RuleRole.Stat, roles);
        Assert.Contains(RuleRole.Include, roles);
        Assert.Contains(RuleRole.Exclude, roles);
        Assert.DoesNotContain(RuleRole.Required, roles);
        Assert.DoesNotContain(RuleRole.Optional, roles);
    }

    [Fact]
    public void Craft_roles_keep_required_and_optional()
    {
        IReadOnlyList<RuleRole> roles = RuleRoleMapper.GetRolesForMode(GambleType.Alt);

        Assert.Equal(
            [RuleRole.None, RuleRole.Required, RuleRole.Optional, RuleRole.Exclude],
            roles);
    }
}

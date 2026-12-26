using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;

namespace Cmdb.Domain.Tests.Identity;

public class RoleTests
{
    private static readonly RoleGroups Groups = new(editors: ["cmdb-editors", "ops"], administrators: ["cmdb-admins"]);

    [Fact]
    public void Roles_are_ordered_from_least_to_most() =>
        Assert.True(Role.Reader < Role.Editor && Role.Editor < Role.Administrator);

    [Theory]
    [InlineData(Role.Reader)]
    [InlineData(Role.Reader, "sales")]
    [InlineData(Role.Editor, "cmdb-editors")]
    [InlineData(Role.Editor, "sales", "ops")]
    [InlineData(Role.Administrator, "cmdb-admins")]
    [InlineData(Role.Administrator, "ops", "cmdb-admins", "cmdb-editors")]
    public void The_highest_role_of_any_group_wins_and_no_group_gives_reader(Role expected, params string[] groups) =>
        Assert.Equal(expected, Groups.RoleFor(groups));

    [Theory]
    [InlineData("CMDB-ADMINS")]
    [InlineData("cmdb-admins2")]
    [InlineData(" cmdb-admins")]
    [InlineData("")]
    public void Groups_are_compared_exactly(string group) =>
        Assert.Equal(Role.Reader, Groups.RoleFor([group]));

    [Fact]
    public void A_blank_group_is_refused_so_it_can_never_match()
    {
        Assert.Throws<DomainException>(() => new RoleGroups([" "], ["cmdb-admins"]));
        Assert.Throws<DomainException>(() => new RoleGroups(["cmdb-editors"], [""]));
    }
}

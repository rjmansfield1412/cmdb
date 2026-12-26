using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Tests.Catalog;

public class TeamTests
{
    [Fact]
    public void Create_sets_a_trimmed_name_and_description()
    {
        var team = Team.Create(TeamName.Create(" Payments "), "  Cards and refunds ");

        Assert.NotEqual(Guid.Empty, team.Id.Value);
        Assert.Equal(("Payments", "Cards and refunds"), (team.Name.Value, team.Description));
        Assert.Null(Team.Create(TeamName.Create("X"), " ").Description);
    }

    [Fact]
    public void Rename_and_describe_change_it()
    {
        var team = Team.Create(TeamName.Create("Payments"), null);

        team.Rename(TeamName.Create("Cards"));
        team.Describe("New scope");

        Assert.Equal(("Cards", "New scope"), (team.Name.Value, team.Description));
        Assert.Throws<ArgumentNullException>(() => team.Rename(null!));
    }

    [Fact]
    public void Names_ignore_case_including_accented_letters()
    {
        Assert.Equal(TeamName.Create("Équipe Réseau"), TeamName.Create("ÉQUIPE RÉSEAU"));
        Assert.Equal(TeamName.Create("Équipe").GetHashCode(), TeamName.Create("équipe").GetHashCode());
        Assert.NotEqual(TeamName.Create("Payments"), TeamName.Create("Payments team"));
    }

    [Fact]
    public void Names_and_descriptions_are_limited()
    {
        Assert.Equal(200, TeamName.Create(new string('x', 200)).Value.Length);
        Assert.Throws<DomainException>(() => TeamName.Create(new string('x', 201)));
        Assert.Throws<DomainException>(() => TeamName.Create(" "));
        Assert.Throws<DomainException>(() => Team.Create(TeamName.Create("X"), new string('d', Team.DescriptionMaxLength + 1)));
    }
}

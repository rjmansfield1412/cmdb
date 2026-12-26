using Cmdb.Domain.Common;

namespace Cmdb.Domain.Catalog;

/// <summary>
/// A group of people who own virtual machines and applications. Aggregate root of the Catalog context, because it is
/// reference data that Inventory refers to by <see cref="TeamId"/>. Who belongs to a team is not recorded yet.
/// </summary>
public sealed class Team : AggregateRoot<TeamId>
{
    public const int DescriptionMaxLength = 500;

    private Team(TeamId id, TeamName name)
        : base(id) => Name = name;

    // For the persistence layer.
    private Team()
        : base(default) => Name = null!;

    public TeamName Name { get; private set; }

    public string? Description { get; private set; }

    public static Team Create(TeamName name, string? description)
    {
        ArgumentNullException.ThrowIfNull(name);

        var team = new Team(TeamId.New(), name);
        team.Describe(description);
        return team;
    }

    public void Rename(TeamName name) => Name = name ?? throw new ArgumentNullException(nameof(name));

    public void Describe(string? description) =>
        Description = Guard.Optional(description, DescriptionMaxLength, "Description");
}

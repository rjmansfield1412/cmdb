namespace Cmdb.Domain.Catalog;

/// <summary>Loads and stores <see cref="Team"/> aggregates. Changes are saved by the unit of work.</summary>
public interface ITeamRepository
{
    Task<Team?> GetByIdAsync(TeamId id, CancellationToken cancellationToken = default);

    /// <summary>Finds a team by name, ignoring case.</summary>
    Task<Team?> GetByNameAsync(TeamName name, CancellationToken cancellationToken = default);

    /// <summary>All teams, ordered by name.</summary>
    Task<IReadOnlyList<Team>> ListAsync(CancellationToken cancellationToken = default);

    void Add(Team team);

    void Remove(Team team);
}

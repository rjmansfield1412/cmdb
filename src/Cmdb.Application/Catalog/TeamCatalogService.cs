using Cmdb.Application.Audit;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Catalog;

/// <summary>Use cases for the team catalogue.</summary>
public sealed class TeamCatalogService(
    ITeamRepository teams,
    CatalogRulesService catalogRules,
    InventoryRulesService inventoryRules,
    IUnitOfWork unitOfWork,
    AuditRecorder audit)
{
    public async Task<IReadOnlyList<TeamDto>> ListAsync(CancellationToken cancellationToken = default) =>
        (await teams.ListAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(t => t.Name.Normalized, StringComparer.Ordinal)
            .Select(TeamDto.From)
            .ToList();

    public async Task<TeamDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        TeamDto.From(await LoadAsync(id, cancellationToken).ConfigureAwait(false));

    public async Task<TeamDto> CreateAsync(TeamInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var team = Team.Create(TeamName.Create(input.Name), input.Description);

        await catalogRules.EnsureTeamNameIsAvailableAsync(team.Name, null, cancellationToken).ConfigureAwait(false);
        teams.Add(team);
        Record(AuditAction.Created, team, "Created");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return TeamDto.From(team);
    }

    public async Task<TeamDto> UpdateAsync(Guid id, TeamInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var team = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var name = TeamName.Create(input.Name);

        await catalogRules.EnsureTeamNameIsAvailableAsync(name, team.Id, cancellationToken).ConfigureAwait(false);
        var before = team.Name.Value;
        team.Rename(name);
        team.Describe(input.Description);
        Record(AuditAction.Updated, team, AuditRecorder.EditSummary(before, team.Name.Value));
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return TeamDto.From(team);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var team = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        await inventoryRules.EnsureTeamCanBeDeletedAsync(team.Id, cancellationToken).ConfigureAwait(false);
        teams.Remove(team);
        Record(AuditAction.Deleted, team, "Deleted");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private void Record(AuditAction action, Team team, string summary) =>
        audit.Record(action, AuditItemType.Team, team.Id.Value, team.Name.Value, summary);

    private async Task<Team> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await teams.GetByIdAsync(new TeamId(id), cancellationToken).ConfigureAwait(false)
        ?? throw new NotFoundException($"Team {id} does not exist.");
}

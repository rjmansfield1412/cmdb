using Cmdb.Api.Identity;
using Cmdb.Application.Catalog;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

/// <summary>The team catalogue. Virtual machines and applications are owned by a team from it.</summary>
[ApiController]
[Route("api/catalog/teams")]
public sealed class TeamsController(TeamCatalogService teams) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TeamDto>> List(CancellationToken cancellationToken) => teams.ListAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<TeamDto> Get(Guid id, CancellationToken cancellationToken) => teams.GetAsync(id, cancellationToken);

    [HttpPost]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<TeamDto>> Create(TeamInput input, CancellationToken cancellationToken)
    {
        var team = await teams.CreateAsync(input, cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = team.Id }, team);
    }

    [HttpPut("{id:guid}")]
    [RequireRole(Role.Administrator)]
    public Task<TeamDto> Update(Guid id, TeamInput input, CancellationToken cancellationToken) => teams.UpdateAsync(id, input, cancellationToken);

    [HttpDelete("{id:guid}")]
    [RequireRole(Role.Administrator)]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await teams.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }
}

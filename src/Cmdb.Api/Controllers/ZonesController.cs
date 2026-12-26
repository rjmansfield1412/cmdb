using Cmdb.Api.Identity;
using Cmdb.Application.Zones;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

[ApiController]
[Route("api/zones")]
public sealed class ZonesController(ZoneService zones) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ZoneDto>> List(CancellationToken cancellationToken) => zones.ListAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ZoneDto> Get(Guid id, CancellationToken cancellationToken) => zones.GetAsync(id, cancellationToken);

    [HttpPost]
    [RequireRole(Role.Administrator)]
    public async Task<ActionResult<ZoneDto>> Create(ZoneInput input, CancellationToken cancellationToken)
    {
        var zone = await zones.CreateAsync(input, cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = zone.Id }, zone);
    }

    [HttpPut("{id:guid}")]
    [RequireRole(Role.Administrator)]
    public Task<ZoneDto> Update(Guid id, ZoneInput input, CancellationToken cancellationToken) => zones.UpdateAsync(id, input, cancellationToken);

    /// <summary>Sets the zone's external domain, or clears it when null.</summary>
    [HttpPut("{id:guid}/external-domain")]
    [RequireRole(Role.Administrator)]
    public Task<ZoneDto> SetExternalDomain(Guid id, ExternalDomainInput input, CancellationToken cancellationToken) =>
        zones.SetExternalDomainAsync(id, input, cancellationToken);

    [HttpDelete("{id:guid}")]
    [RequireRole(Role.Administrator)]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await zones.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }
}

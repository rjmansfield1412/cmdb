using Cmdb.Api.Identity;
using Cmdb.Application.Catalog;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

[ApiController]
[Route("api/catalog/operating-systems")]
public sealed class OperatingSystemsController(OsCatalogService osCatalog) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<OsEntryDto>> List(CancellationToken cancellationToken) => osCatalog.ListAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<OsEntryDto> Get(Guid id, CancellationToken cancellationToken) => osCatalog.GetAsync(id, cancellationToken);

    /// <summary>How many VMs run this OS. Read it before an edit, to warn people.</summary>
    [HttpGet("{id:guid}/usage")]
    public Task<CatalogUsageDto> Usage(Guid id, CancellationToken cancellationToken) => osCatalog.GetUsageAsync(id, cancellationToken);

    [HttpPost]
    [RequireRole(Role.Administrator)]
    public async Task<ActionResult<OsEntryDto>> Create(OsEntryInput input, CancellationToken cancellationToken)
    {
        var entry = await osCatalog.CreateAsync(input, cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = entry.Id }, entry);
    }

    [HttpPut("{id:guid}")]
    [RequireRole(Role.Administrator)]
    public Task<OsEntryDto> Update(Guid id, OsEntryInput input, CancellationToken cancellationToken) => osCatalog.UpdateAsync(id, input, cancellationToken);

    [HttpDelete("{id:guid}")]
    [RequireRole(Role.Administrator)]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await osCatalog.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }
}

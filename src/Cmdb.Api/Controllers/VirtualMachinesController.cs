using Cmdb.Api.Identity;
using Cmdb.Application.Applications;
using Cmdb.Application.Audit;
using Cmdb.Application.Search;
using Cmdb.Application.VirtualMachines;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Inventory;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

/// <summary>Virtual machines: search, registration, one endpoint per kind of change, and deletion.</summary>
[ApiController]
[Route("api/virtual-machines")]
public sealed class VirtualMachinesController(
    VirtualMachineService virtualMachines, VirtualMachineSearchService search, ApplicationImpactService impact, AuditLogService auditLog) : ControllerBase
{
    /// <param name="q">Free text, including the names and URLs of applications. Every word must match; misspellings are tolerated.</param>
    /// <param name="zone">Zone ids; repeat for "any of".</param>
    /// <param name="environment">Environments; repeat for "any of".</param>
    /// <param name="owner">Ids of owning teams; repeat for "any of".</param>
    /// <param name="os">OS catalogue entry ids; repeat for "any of".</param>
    /// <param name="product">Product ids installed at any version; repeat for "any of".</param>
    /// <param name="productType">Product types installed; repeat for "any of".</param>
    /// <param name="versionsOf">Product ids whose installed versions each row should carry (at most 10).</param>
    /// <param name="sort">Name (default), Zone, Environment, OperatingSystem or Owner.</param>
    /// <param name="descending">Sort descending.</param>
    /// <param name="page">Page number from 1.</param>
    /// <param name="pageSize">1 to 200, default 50.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    [HttpGet]
    public Task<VirtualMachineSearchResult> Search(
        [FromQuery] string? q,
        [FromQuery] Guid[]? zone,
        [FromQuery] DeploymentEnvironment[]? environment,
        [FromQuery] Guid[]? owner,
        [FromQuery] Guid[]? os,
        [FromQuery] Guid[]? product,
        [FromQuery] ProductType[]? productType,
        [FromQuery] Guid[]? versionsOf,
        [FromQuery] VmSortField sort = VmSortField.Name,
        [FromQuery] bool descending = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = VirtualMachineSearchService.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        search.SearchAsync(new VirtualMachineSearchQuery(q, zone, environment, owner, os, product, productType, versionsOf, sort, descending, page, pageSize), cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<VirtualMachineDto> Get(Guid id, CancellationToken cancellationToken) => virtualMachines.GetAsync(id, cancellationToken);

    /// <summary>The VM's own changes and its installed software's changes, newest first. Still answers after the VM is deleted.</summary>
    [HttpGet("{id:guid}/history")]
    public Task<AuditLogPage> History(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = AuditLogService.DefaultPageSize, CancellationToken cancellationToken = default) =>
        auditLog.GetVmHistoryAsync(id, page, pageSize, cancellationToken);

    /// <summary>The applications on this VM, and those affected through them. Read it before a delete or an environment change, to warn people.</summary>
    [HttpGet("{id:guid}/impact")]
    public Task<VirtualMachineImpactDto> Impact(Guid id, CancellationToken cancellationToken) => impact.GetVirtualMachineImpactAsync(id, cancellationToken);

    [HttpPost]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<VirtualMachineDto>> Register(RegisterVmInput input, CancellationToken cancellationToken)
    {
        var vm = await virtualMachines.RegisterAsync(input, cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = vm.Id }, vm);
    }

    [HttpPut("{id:guid}/name")]
    [RequireRole(Role.Editor)]
    public Task<VirtualMachineDto> Rename(Guid id, RenameVmInput input, CancellationToken cancellationToken) =>
        virtualMachines.RenameAsync(id, input, cancellationToken);

    [HttpPut("{id:guid}/environment")]
    [RequireRole(Role.Editor)]
    public Task<VirtualMachineDto> ChangeEnvironment(Guid id, ChangeEnvironmentInput input, CancellationToken cancellationToken) =>
        virtualMachines.ChangeEnvironmentAsync(id, input, cancellationToken);

    [HttpPut("{id:guid}/operating-system")]
    [RequireRole(Role.Editor)]
    public Task<VirtualMachineDto> ChangeOperatingSystem(Guid id, ChangeOperatingSystemInput input, CancellationToken cancellationToken) =>
        virtualMachines.ChangeOperatingSystemAsync(id, input, cancellationToken);

    [HttpPut("{id:guid}/details")]
    [RequireRole(Role.Editor)]
    public Task<VirtualMachineDto> UpdateDetails(Guid id, UpdateVmDetailsInput input, CancellationToken cancellationToken) =>
        virtualMachines.UpdateDetailsAsync(id, input, cancellationToken);

    [HttpDelete("{id:guid}")]
    [RequireRole(Role.Editor)]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await virtualMachines.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }
}

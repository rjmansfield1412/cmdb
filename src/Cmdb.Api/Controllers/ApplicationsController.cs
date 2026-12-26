using Cmdb.Api.Identity;
using Cmdb.Application.Applications;
using Cmdb.Application.Audit;
using Cmdb.Application.Search;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Inventory;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

/// <summary>Applications: search, one endpoint per kind of change, dependencies, review, copying and impact.</summary>
[ApiController]
[Route("api/applications")]
public sealed class ApplicationsController(
    ApplicationService applications,
    ApplicationCopyService copies,
    ApplicationImpactService impact,
    ApplicationSearchService search,
    AuditLogService auditLog) : ControllerBase
{
    /// <param name="q">Free text over names, owners, descriptions, components, products and URLs. Every word must match; misspellings are tolerated.</param>
    /// <param name="zone">Zone ids; repeat for "any of".</param>
    /// <param name="environment">Environments with a placement or endpoint; repeat for "any of".</param>
    /// <param name="owner">Ids of owning teams; repeat for "any of".</param>
    /// <param name="needsReview">True for only those that need a review, false for only those that don't.</param>
    /// <param name="sort">Name (default), Zone or Owner.</param>
    /// <param name="descending">Sort descending.</param>
    /// <param name="page">Page number from 1.</param>
    /// <param name="pageSize">1 to 200, default 50.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    [HttpGet]
    public Task<ApplicationSearchResult> Search(
        [FromQuery] string? q,
        [FromQuery] Guid[]? zone,
        [FromQuery] DeploymentEnvironment[]? environment,
        [FromQuery] Guid[]? owner,
        [FromQuery] bool? needsReview,
        [FromQuery] ApplicationSortField sort = ApplicationSortField.Name,
        [FromQuery] bool descending = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = VirtualMachineSearchService.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        search.SearchAsync(new ApplicationSearchQuery(q, zone, environment, owner, needsReview, sort, descending, page, pageSize), cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ApplicationDto> Get(Guid id, CancellationToken cancellationToken) => applications.GetAsync(id, cancellationToken);

    [HttpPost]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<ApplicationDto>> Create(CreateApplicationInput input, CancellationToken cancellationToken)
    {
        var application = await applications.CreateAsync(input, cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = application.Id }, application);
    }

    [HttpPut("{id:guid}/name")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> Rename(Guid id, RenameApplicationInput input, CancellationToken cancellationToken) =>
        applications.RenameAsync(id, input, cancellationToken);

    [HttpPut("{id:guid}/details")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> UpdateDetails(Guid id, UpdateApplicationDetailsInput input, CancellationToken cancellationToken) =>
        applications.UpdateDetailsAsync(id, input, cancellationToken);

    [HttpDelete("{id:guid}")]
    [RequireRole(Role.Editor)]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await applications.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }

    [HttpPost("{id:guid}/dependencies")]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<ApplicationDto>> AddDependency(Guid id, DependencyInput input, CancellationToken cancellationToken)
    {
        var application = await applications.AddDependencyAsync(id, input, cancellationToken).ConfigureAwait(false);
        return Created(new Uri($"/api/applications/{id}/dependencies/{input.ApplicationId}", UriKind.Relative), application);
    }

    [HttpDelete("{id:guid}/dependencies/{dependsOnId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> RemoveDependency(Guid id, Guid dependsOnId, CancellationToken cancellationToken) =>
        applications.RemoveDependencyAsync(id, dependsOnId, cancellationToken);

    /// <summary>Clears the review reasons the person was shown.</summary>
    [HttpPost("{id:guid}/review")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> MarkReviewed(Guid id, ReviewInput input, CancellationToken cancellationToken) =>
        applications.MarkReviewedAsync(id, input, cancellationToken);

    /// <summary>Copies the application to another zone and lists the dependencies and URLs that were left out.</summary>
    [HttpPost("{id:guid}/copies")]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<CopiedApplicationDto>> Copy(Guid id, CopyApplicationInput input, CancellationToken cancellationToken)
    {
        var copy = await copies.CopyAsync(id, input, cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = copy.Application.Id }, copy);
    }

    /// <summary>Every application that depends on this one, directly or through others.</summary>
    [HttpGet("{id:guid}/impact")]
    public Task<ApplicationImpactDto> Impact(Guid id, CancellationToken cancellationToken) => impact.GetApplicationImpactAsync(id, cancellationToken);

    /// <summary>Changes to the application and everything in it, newest first. Still answers after it is deleted.</summary>
    [HttpGet("{id:guid}/history")]
    public Task<AuditLogPage> History(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = AuditLogService.DefaultPageSize, CancellationToken cancellationToken = default) =>
        auditLog.GetApplicationHistoryAsync(id, page, pageSize, cancellationToken);
}

using Cmdb.Api.Identity;
using Cmdb.Application.Applications;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

/// <summary>One application's components, where they are placed and their endpoints. Every response is the application as it now stands.</summary>
[ApiController]
[Route("api/applications/{id:guid}/components")]
public sealed class ApplicationComponentsController(ApplicationService applications) : ControllerBase
{
    [HttpPost]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<ApplicationDto>> Add(Guid id, ComponentInput input, CancellationToken cancellationToken)
    {
        var (componentId, application) = await applications.AddComponentAsync(id, input, cancellationToken).ConfigureAwait(false);
        return CreatedAt(id, $"{componentId}", application);
    }

    [HttpPut("{componentId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> Update(Guid id, Guid componentId, ComponentInput input, CancellationToken cancellationToken) =>
        applications.UpdateComponentAsync(id, componentId, input, cancellationToken);

    [HttpDelete("{componentId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> Remove(Guid id, Guid componentId, CancellationToken cancellationToken) =>
        applications.RemoveComponentAsync(id, componentId, cancellationToken);

    [HttpPost("{componentId:guid}/placements")]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<ApplicationDto>> Place(Guid id, Guid componentId, PlacementInput input, CancellationToken cancellationToken)
    {
        var (placementId, application) = await applications.PlaceComponentAsync(id, componentId, input, cancellationToken).ConfigureAwait(false);
        return CreatedAt(id, $"{componentId}/placements/{placementId}", application);
    }

    [HttpPut("{componentId:guid}/placements/{placementId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> LinkPlacement(Guid id, Guid componentId, Guid placementId, LinkPlacementInput input, CancellationToken cancellationToken) =>
        applications.LinkPlacementAsync(id, componentId, placementId, input, cancellationToken);

    [HttpDelete("{componentId:guid}/placements/{placementId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> RemovePlacement(Guid id, Guid componentId, Guid placementId, CancellationToken cancellationToken) =>
        applications.RemovePlacementAsync(id, componentId, placementId, cancellationToken);

    [HttpPost("{componentId:guid}/endpoints")]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<ApplicationDto>> AddEndpoint(Guid id, Guid componentId, EndpointInput input, CancellationToken cancellationToken)
    {
        var (endpointId, application) = await applications.AddEndpointAsync(id, componentId, input, cancellationToken).ConfigureAwait(false);
        return CreatedAt(id, $"{componentId}/endpoints/{endpointId}", application);
    }

    [HttpPut("{componentId:guid}/endpoints/{endpointId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> UpdateEndpoint(Guid id, Guid componentId, Guid endpointId, EndpointInput input, CancellationToken cancellationToken) =>
        applications.UpdateEndpointAsync(id, componentId, endpointId, input, cancellationToken);

    [HttpDelete("{componentId:guid}/endpoints/{endpointId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<ApplicationDto> RemoveEndpoint(Guid id, Guid componentId, Guid endpointId, CancellationToken cancellationToken) =>
        applications.RemoveEndpointAsync(id, componentId, endpointId, cancellationToken);

    private CreatedResult CreatedAt(Guid id, string path, ApplicationDto application) =>
        Created(new Uri($"/api/applications/{id}/components/{path}", UriKind.Relative), application);
}

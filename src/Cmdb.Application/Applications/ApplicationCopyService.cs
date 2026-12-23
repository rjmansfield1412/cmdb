using Cmdb.Application.Audit;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Applications;

/// <summary>
/// Copies an application to another zone, where it is a separate record from then on. Components and internal URLs go
/// with it; placements and external URLs belong to the original zone. Dependencies go to the target zone's application
/// of the same name, if there is one.
/// </summary>
public sealed class ApplicationCopyService(
    IApplicationRepository applications,
    IAvailabilityZoneRepository zones,
    IApplicationGraphQuery graphs,
    ApplicationRulesService rules,
    ApplicationReader reader,
    IUnitOfWork unitOfWork,
    AuditRecorder audit)
{
    public async Task<CopiedApplicationDto> CopyAsync(Guid id, CopyApplicationInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var source = await applications.GetByIdAsync(new BusinessApplicationId(id), cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException($"Application {id} does not exist.");
        var target = new AvailabilityZoneId(input.ZoneId);
        await rules.EnsureZoneExistsAsync(target, cancellationToken).ConfigureAwait(false);
        await rules.EnsureNameIsAvailableAsync(target, source.Name, null, cancellationToken).ConfigureAwait(false);

        var copy = BusinessApplication.Create(source.Name, target, source.OwnerId, source.Description);
        var urlsLeftOut = await CopyComponentsAsync(source, copy, cancellationToken).ConfigureAwait(false);
        var dependenciesLeftOut = await CopyDependenciesAsync(source, copy, cancellationToken).ConfigureAwait(false);

        applications.Add(copy);
        var sourceZone = await zones.GetByIdAsync(source.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);
        audit.Record(AuditAction.Created, AuditItemType.Application, copy.Id.Value, copy.Name.Value, $"Copied from {sourceZone?.Name.Value ?? "another zone"}");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new CopiedApplicationDto(await reader.ReadAsync(copy, cancellationToken).ConfigureAwait(false), dependenciesLeftOut, urlsLeftOut);
    }

    private async Task<List<LeftOutUrlDto>> CopyComponentsAsync(BusinessApplication source, BusinessApplication copy, CancellationToken cancellationToken)
    {
        var leftOut = new List<LeftOutUrlDto>();
        foreach (var component in source.Components)
        {
            var copied = copy.AddComponent(component.Name, component.Type, component.ProductId);
            foreach (var endpoint in component.Endpoints)
            {
                if (endpoint.Exposure == Exposure.External)
                {
                    leftOut.Add(new LeftOutUrlDto(component.Name, endpoint.Url.Value, UrlLeftOutReason.External));
                    continue;
                }

                var uses = await applications.ListUsesOfUrlAsync(endpoint.Url, cancellationToken).ConfigureAwait(false);
                if (uses.Any(u => u.AvailabilityZoneId == copy.AvailabilityZoneId))
                {
                    leftOut.Add(new LeftOutUrlDto(component.Name, endpoint.Url.Value, UrlLeftOutReason.AlreadyUsed));
                    continue;
                }

                copy.AddEndpoint(copied, new EndpointDetails(endpoint.Url, endpoint.Exposure, endpoint.Environment, endpoint.SiteName));
            }
        }

        return leftOut.OrderBy(u => u.Component, StringComparer.OrdinalIgnoreCase).ThenBy(u => u.Url, StringComparer.Ordinal).ToList();
    }

    private async Task<List<string>> CopyDependenciesAsync(BusinessApplication source, BusinessApplication copy, CancellationToken cancellationToken)
    {
        if (source.Dependencies.Count == 0)
        {
            return [];
        }

        var here = await graphs.GetZoneGraphAsync(source.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);
        var there = (await graphs.GetZoneGraphAsync(copy.AvailabilityZoneId, cancellationToken).ConfigureAwait(false))
            .Names.ToDictionary(n => n.Value, n => n.Key, StringComparer.OrdinalIgnoreCase);
        var leftOut = new List<string>();
        foreach (var name in source.Dependencies.Select(d => here.Reference(d.DependsOnId).Name))
        {
            if (there.TryGetValue(name, out var match))
            {
                copy.DependOn(match);
            }
            else
            {
                leftOut.Add(name);
            }
        }

        return leftOut.Order(StringComparer.OrdinalIgnoreCase).ToList();
    }
}

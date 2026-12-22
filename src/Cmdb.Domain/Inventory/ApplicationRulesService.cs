using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// Domain service for application rules that span aggregates. A zone is a namespace: names and URLs are unique
/// within it, and components and dependencies never cross it. Unique indexes and foreign keys back these up.
/// </summary>
public sealed class ApplicationRulesService(
    IApplicationRepository applications,
    IVirtualMachineRepository virtualMachines,
    IAvailabilityZoneRepository zones,
    IProductCatalogRepository productCatalog)
{
    /// <param name="zoneId">The application's zone.</param>
    /// <param name="name">The proposed name.</param>
    /// <param name="exceptId">The application being renamed, which may keep its own name; null for a new one.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task EnsureNameIsAvailableAsync(
        AvailabilityZoneId zoneId, ApplicationName name, BusinessApplicationId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await applications.GetByNameAsync(zoneId, name, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainConflictException($"An application named '{existing.Name}' already exists in this availability zone.");
        }
    }

    public Task EnsureZoneExistsAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default) => LoadZoneAsync(zoneId, cancellationToken);

    /// <summary>The product must exist, and software already linked to the component's placements must be installs of it.</summary>
    /// <param name="application">The application the component belongs to.</param>
    /// <param name="componentId">The component being changed; null for a new one.</param>
    /// <param name="productId">The proposed product, if any.</param>
    /// <param name="cancellationToken">Cancels the lookups.</param>
    public async Task EnsureComponentProductIsAllowedAsync(
        BusinessApplication application, ApplicationComponentId? componentId, ProductCatalogEntryId? productId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        if (productId is not { } product)
        {
            return;
        }

        if (await productCatalog.GetByIdAsync(product, cancellationToken).ConfigureAwait(false) is null)
        {
            throw new DomainException($"Product {product} is not in the product catalogue.");
        }

        var linked = application.Components.SingleOrDefault(c => c.Id == componentId)?.Placements.Where(p => p.InstalledSoftwareId is not null).ToList() ?? [];
        var vms = await virtualMachines.ListByIdsAsync(linked.Select(p => p.VirtualMachineId).ToList(), cancellationToken).ConfigureAwait(false);
        foreach (var placement in linked)
        {
            var vm = vms.SingleOrDefault(v => v.Id == placement.VirtualMachineId);
            if (vm?.InstalledSoftware.Any(s => s.Id == placement.InstalledSoftwareId && s.ProductId != product) == true)
            {
                throw new DomainException($"The component's placement on '{vm.Name}' is linked to a different product. Change that link first.");
            }
        }
    }

    /// <summary>The VM must exist in the application's zone, and any linked software must be installed on it and match the component's product.</summary>
    public async Task EnsurePlacementIsAllowedAsync(
        BusinessApplication application,
        ApplicationComponentId componentId,
        VirtualMachineId virtualMachineId,
        InstalledSoftwareId? installedSoftwareId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        var vm = await virtualMachines.GetByIdAsync(virtualMachineId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException($"Virtual machine {virtualMachineId} does not exist.");
        if (vm.AvailabilityZoneId != application.AvailabilityZoneId)
        {
            throw new DomainException($"Virtual machine '{vm.Name}' is in another availability zone. Components run only on machines in their application's zone.");
        }

        if (installedSoftwareId is not { } softwareId)
        {
            return;
        }

        var software = vm.InstalledSoftware.SingleOrDefault(s => s.Id == softwareId)
            ?? throw new DomainException($"Virtual machine '{vm.Name}' has no installed software with id {softwareId}.");
        var product = application.Components.SingleOrDefault(c => c.Id == componentId)?.ProductId;
        if (product is not null && product != software.ProductId)
        {
            throw new DomainException("The installed software is not the product this component uses.");
        }
    }

    /// <summary>
    /// A URL is used once within a zone, an External URL once in the whole CMDB, and External URLs must be on the
    /// zone's external domain when it has one. An External URL recorded before the zone had its domain may stay.
    /// </summary>
    /// <param name="application">The application the endpoint belongs to.</param>
    /// <param name="details">The proposed endpoint.</param>
    /// <param name="exceptId">The endpoint being checked, which may keep its own URL.</param>
    /// <param name="before">The endpoint before the change; null for a new one.</param>
    /// <param name="cancellationToken">Cancels the lookups.</param>
    public async Task EnsureUrlIsAllowedAsync(
        BusinessApplication application, EndpointDetails details, EndpointId? exceptId, EndpointDetails? before, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(details);
        var external = details.Exposure == Exposure.External;
        var alreadyRecorded = before is { Exposure: Exposure.External } && before.Url == details.Url;
        if (external && !alreadyRecorded)
        {
            var zone = await LoadZoneAsync(application.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);
            if (zone.ExternalDomain is { } domain && !domain.Covers(details.Url))
            {
                throw new DomainException($"External URLs in {zone.Name} must be on {domain}.");
            }
        }

        var uses = await applications.ListUsesOfUrlAsync(details.Url, cancellationToken).ConfigureAwait(false);
        var clash = uses.FirstOrDefault(u =>
            u.EndpointId != exceptId
            && (u.AvailabilityZoneId == application.AvailabilityZoneId || (external && u.Exposure == Exposure.External)));
        if (clash is not null)
        {
            var where = clash.AvailabilityZoneId == application.AvailabilityZoneId ? "in this availability zone" : "in another availability zone";
            throw new DomainConflictException($"{details.Url} is already used by '{clash.ApplicationName}' {where}.");
        }
    }

    public async Task EnsureDependencyIsAllowedAsync(BusinessApplication application, BusinessApplicationId dependsOnId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        var other = await applications.GetByIdAsync(dependsOnId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException($"Application {dependsOnId} does not exist.");
        if (other.AvailabilityZoneId != application.AvailabilityZoneId)
        {
            throw new DomainException($"'{other.Name}' is in another availability zone. Applications depend only on others in their own zone.");
        }
    }

    private async Task<AvailabilityZone> LoadZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken) =>
        await zones.GetByIdAsync(zoneId, cancellationToken).ConfigureAwait(false)
        ?? throw new DomainException($"Availability zone {zoneId} does not exist.");
}

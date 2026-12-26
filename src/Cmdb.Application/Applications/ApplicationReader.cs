using Cmdb.Application.Catalog;
using Cmdb.Application.VirtualMachines;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Applications;

/// <summary>Turns an application into its DTO, looking up the names of the VMs, products and applications it refers to.</summary>
public sealed class ApplicationReader(
    IVirtualMachineRepository virtualMachines,
    IAvailabilityZoneRepository zones,
    IProductCatalogRepository productCatalog,
    ITeamRepository teams,
    IApplicationGraphQuery graphs)
{
    public async Task<ApplicationDto> ReadAsync(BusinessApplication application, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        var zone = await zones.GetByIdAsync(application.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);
        var vmIds = application.Components.SelectMany(c => c.Placements).Select(p => p.VirtualMachineId).ToHashSet();
        var vms = (await virtualMachines.ListByIdsAsync(vmIds, cancellationToken).ConfigureAwait(false)).ToDictionary(v => v.Id);

        // The product catalogue is small reference data, so one list read beats a query per product.
        var products = (await productCatalog.ListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(p => p.Id);
        var graph = await graphs.GetZoneGraphAsync(application.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);

        return new ApplicationDto(
            application.Id.Value,
            application.Name.Value,
            new ZoneReferenceDto(application.AvailabilityZoneId.Value, zone?.Name.Value ?? application.AvailabilityZoneId.ToString()),
            await TeamReferenceDto.ReadAsync(teams, application.OwnerId, cancellationToken).ConfigureAwait(false),
            application.Description,
            application.Components
                .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Select(c => ToDto(c, vms, products))
                .ToList(),
            References(graph, application.Dependencies.Select(d => d.DependsOnId)),
            References(graph, graph.Dependencies.Where(e => e.DependsOn == application.Id).Select(e => e.From)),
            application.NeedsReview,
            application.ReviewReasons
                .OrderByDescending(r => r.At)
                .ThenByDescending(r => r.Id.Value)
                .Select(r => new ReviewReasonDto(r.Id.Value, r.At, r.By, r.What))
                .ToList());
    }

    private static List<ApplicationReferenceDto> References(ApplicationGraph graph, IEnumerable<BusinessApplicationId> ids) =>
        ids.Select(graph.Reference).OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();

    private static ComponentDto ToDto(
        ApplicationComponent component,
        Dictionary<VirtualMachineId, VirtualMachine> vms,
        Dictionary<ProductCatalogEntryId, ProductCatalogEntry> products)
    {
        var placements = component.Placements
            .Where(p => vms.ContainsKey(p.VirtualMachineId))
            .Select(p => ToDto(p, vms[p.VirtualMachineId], products))
            .OrderBy(p => p.VirtualMachineName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var endpoints = component.Endpoints
            .OrderBy(e => e.Url.Value, StringComparer.Ordinal)
            .Select(e => new EndpointDto(
                e.Id.Value,
                e.Url.Value,
                e.Exposure,
                e.Environment,
                e.SiteName,
                placements.Where(p => p.Environment == e.Environment).Select(p => new VirtualMachineReferenceDto(p.VirtualMachineId, p.VirtualMachineName)).ToList()))
            .ToList();
        var product = component.ProductId is { } id && products.TryGetValue(id, out var entry)
            ? new ComponentProductDto(entry.Id.Value, entry.Vendor, entry.Name, entry.Type)
            : null;
        return new ComponentDto(component.Id.Value, component.Name, component.Type, product, placements, endpoints);
    }

    private static PlacementDto ToDto(Placement placement, VirtualMachine vm, Dictionary<ProductCatalogEntryId, ProductCatalogEntry> products)
    {
        var software = vm.InstalledSoftware.SingleOrDefault(s => s.Id == placement.InstalledSoftwareId);
        return new PlacementDto(
            placement.Id.Value,
            vm.Id.Value,
            vm.Name.Value,
            vm.Environment,
            software is null
                ? null
                : new PlacementSoftwareDto(
                    software.Id.Value,
                    software.ProductId.Value,
                    products.GetValueOrDefault(software.ProductId)?.Name ?? software.ProductId.ToString(),
                    software.Version.Value));
    }
}

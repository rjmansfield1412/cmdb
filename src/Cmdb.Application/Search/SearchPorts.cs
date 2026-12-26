using Cmdb.Application.Applications;
using Cmdb.Application.Catalog;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Search;

/// <summary>What a VM list can be sorted by.</summary>
public enum VmSortField
{
    Name = 1,
    Zone = 2,
    Environment = 3,
    OperatingSystem = 4,
    Owner = 5,
}

/// <summary>
/// A resolved VM search for the search port. Every entry of <see cref="Terms"/> must match (AND); within
/// an entry any alternative may match (OR). Alternatives are upper case. Empty filter lists mean "any".
/// <see cref="VersionsOf"/> names the products whose installed versions each row should carry.
/// </summary>
public sealed record VirtualMachineSearchCriteria(
    IReadOnlyList<IReadOnlyList<string>> Terms,
    IReadOnlyList<AvailabilityZoneId> Zones,
    IReadOnlyList<DeploymentEnvironment> Environments,
    IReadOnlyList<TeamId> Owners,
    IReadOnlyList<OsCatalogEntryId> OperatingSystems,
    IReadOnlyList<ProductCatalogEntryId> Products,
    IReadOnlyList<ProductType> ProductTypes,
    IReadOnlyList<ProductCatalogEntryId> VersionsOf,
    VmSortField Sort,
    bool Descending,
    int Page,
    int PageSize);

/// <summary>
/// One row of a VM search result. <see cref="ProductVersions"/> has a key for each requested product, holding
/// every version of it installed on this VM: empty when it isn't installed, several when several are.
/// <see cref="Applications"/> are those with a component placed on this VM, by name.
/// </summary>
public sealed record VirtualMachineSummaryDto(
    Guid Id,
    string Name,
    Guid ZoneId,
    string ZoneName,
    DeploymentEnvironment Environment,
    Guid OperatingSystemId,
    string OperatingSystem,
    string? OperatingSystemBuild,
    TeamReferenceDto? Owner,
    int SoftwareCount,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>> ProductVersions,
    IReadOnlyList<ApplicationReferenceDto> Applications);

public sealed record SearchPage<T>(IReadOnlyList<T> Items, int TotalCount);

/// <summary>Runs VM searches. Implemented per database technology in Infrastructure.</summary>
public interface IVirtualMachineSearch
{
    Task<SearchPage<VirtualMachineSummaryDto>> SearchAsync(VirtualMachineSearchCriteria criteria, CancellationToken cancellationToken = default);
}

/// <summary>
/// Supplies every searchable value for typo tolerance. Implemented in Infrastructure.
/// </summary>
public interface ISearchVocabulary
{
    /// <summary>
    /// What a VM search looks at: machine names, owners, descriptions, OS and product names, builds and versions,
    /// and the names and URLs of applications.
    /// </summary>
    Task<IReadOnlyCollection<string>> GetValuesAsync(CancellationToken cancellationToken = default);

    /// <summary>What an application search looks at: names, owners, descriptions, components, products and URLs.</summary>
    Task<IReadOnlyCollection<string>> GetApplicationValuesAsync(CancellationToken cancellationToken = default);
}

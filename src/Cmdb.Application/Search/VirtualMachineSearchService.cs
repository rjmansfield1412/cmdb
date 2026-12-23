using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Search;

/// <summary>A VM search as the user asks for it.</summary>
public sealed record VirtualMachineSearchQuery(
    string? Q = null,
    IReadOnlyList<Guid>? Zones = null,
    IReadOnlyList<DeploymentEnvironment>? Environments = null,
    IReadOnlyList<Guid>? Owners = null,
    IReadOnlyList<Guid>? OperatingSystems = null,
    IReadOnlyList<Guid>? Products = null,
    IReadOnlyList<ProductType>? ProductTypes = null,
    IReadOnlyList<Guid>? VersionsOf = null,
    VmSortField Sort = VmSortField.Name,
    bool Descending = false,
    int Page = 1,
    int PageSize = VirtualMachineSearchService.DefaultPageSize);

/// <summary>A term (as typed) that had no exact match and was searched as its close look-alikes (upper case) instead.</summary>
public sealed record SearchCorrection(string Term, IReadOnlyList<string> Matches);

public sealed record VirtualMachineSearchResult(
    IReadOnlyList<VirtualMachineSummaryDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<SearchCorrection> Corrections);

/// <summary>Searches virtual machines by free text (with typo tolerance) and filters.</summary>
public sealed class VirtualMachineSearchService(IVirtualMachineSearch search, ISearchVocabulary vocabulary)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;
    public const int MaxTerms = 10;
    public const int MaxPage = 100_000;
    public const int MaxVersionColumns = 10;

    public async Task<VirtualMachineSearchResult> SearchAsync(VirtualMachineSearchQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        Paging.Validate(query.Page, query.PageSize);
        if (!Enum.IsDefined(query.Sort))
        {
            throw new RequestValidationException($"Sort '{query.Sort}' is not one of: {string.Join(", ", Enum.GetNames<VmSortField>())}.");
        }

        var versionsOf = (query.VersionsOf ?? []).Distinct().Select(id => new ProductCatalogEntryId(id)).ToList();
        if (versionsOf.Count > MaxVersionColumns)
        {
            throw new RequestValidationException($"Show the versions of at most {MaxVersionColumns} products at a time.");
        }

        var terms = await SearchTerms.ResolveAsync(query.Q, vocabulary.GetValuesAsync, cancellationToken).ConfigureAwait(false);
        var criteria = new VirtualMachineSearchCriteria(
            terms.Alternatives,
            (query.Zones ?? []).Select(id => new AvailabilityZoneId(id)).ToList(),
            query.Environments ?? [],
            (query.Owners ?? []).Select(id => new TeamId(id)).ToList(),
            (query.OperatingSystems ?? []).Select(id => new OsCatalogEntryId(id)).ToList(),
            (query.Products ?? []).Select(id => new ProductCatalogEntryId(id)).ToList(),
            query.ProductTypes ?? [],
            versionsOf,
            query.Sort,
            query.Descending,
            query.Page,
            query.PageSize);

        var page = await search.SearchAsync(criteria, cancellationToken).ConfigureAwait(false);
        return new VirtualMachineSearchResult(page.Items, page.TotalCount, query.Page, query.PageSize, terms.Corrections);
    }
}

using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Search;

/// <summary>A VM search as the user asks for it.</summary>
public sealed record VirtualMachineSearchQuery(
    string? Q = null,
    IReadOnlyList<Guid>? Zones = null,
    IReadOnlyList<DeploymentEnvironment>? Environments = null,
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
        if (query.Page is < 1 or > MaxPage)
        {
            throw new RequestValidationException($"Page must be between 1 and {MaxPage}.");
        }

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            throw new RequestValidationException($"Page size must be between 1 and {MaxPageSize}.");
        }

        if (!Enum.IsDefined(query.Sort))
        {
            throw new RequestValidationException($"Sort '{query.Sort}' is not one of: {string.Join(", ", Enum.GetNames<VmSortField>())}.");
        }

        var versionsOf = (query.VersionsOf ?? []).Distinct().Select(id => new ProductCatalogEntryId(id)).ToList();
        if (versionsOf.Count > MaxVersionColumns)
        {
            throw new RequestValidationException($"Show the versions of at most {MaxVersionColumns} products at a time.");
        }

        var terms = (query.Q ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (terms.Count > MaxTerms)
        {
            throw new RequestValidationException($"Search for at most {MaxTerms} words at a time.");
        }

        IReadOnlyList<ResolvedTerm> resolved = [];
        if (terms.Count > 0)
        {
            var values = await vocabulary.GetValuesAsync(cancellationToken).ConfigureAwait(false);
            resolved = terms.Select(t => FuzzyTermResolver.Resolve(t, values)).ToList();
        }

        var criteria = new VirtualMachineSearchCriteria(
            resolved.Select(r => r.Alternatives).ToList(),
            (query.Zones ?? []).Select(id => new AvailabilityZoneId(id)).ToList(),
            query.Environments ?? [],
            (query.OperatingSystems ?? []).Select(id => new OsCatalogEntryId(id)).ToList(),
            (query.Products ?? []).Select(id => new ProductCatalogEntryId(id)).ToList(),
            query.ProductTypes ?? [],
            versionsOf,
            query.Sort,
            query.Descending,
            query.Page,
            query.PageSize);

        var page = await search.SearchAsync(criteria, cancellationToken).ConfigureAwait(false);
        var corrections = terms.Zip(resolved)
            .Where(pair => pair.Second.IsCorrected)
            .Select(pair => new SearchCorrection(pair.First, pair.Second.Alternatives))
            .ToList();
        return new VirtualMachineSearchResult(page.Items, page.TotalCount, query.Page, query.PageSize, corrections);
    }
}

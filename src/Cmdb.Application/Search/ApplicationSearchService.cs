using Cmdb.Application.Catalog;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Search;

/// <summary>What an application list can be sorted by.</summary>
public enum ApplicationSortField
{
    Name = 1,
    Zone = 2,
    Owner = 3,
}

/// <summary>An application search as the user asks for it.</summary>
public sealed record ApplicationSearchQuery(
    string? Q = null,
    IReadOnlyList<Guid>? Zones = null,
    IReadOnlyList<DeploymentEnvironment>? Environments = null,
    IReadOnlyList<Guid>? Owners = null,
    bool? NeedsReview = null,
    ApplicationSortField Sort = ApplicationSortField.Name,
    bool Descending = false,
    int Page = 1,
    int PageSize = VirtualMachineSearchService.DefaultPageSize);

/// <summary>
/// A resolved application search for the search port. Terms work as in <see cref="VirtualMachineSearchCriteria"/>.
/// An environment matches an application with a placement or endpoint in it.
/// </summary>
public sealed record ApplicationSearchCriteria(
    IReadOnlyList<IReadOnlyList<string>> Terms,
    IReadOnlyList<AvailabilityZoneId> Zones,
    IReadOnlyList<DeploymentEnvironment> Environments,
    IReadOnlyList<TeamId> Owners,
    bool? NeedsReview,
    ApplicationSortField Sort,
    bool Descending,
    int Page,
    int PageSize);

/// <summary>One row of an application search result.</summary>
public sealed record ApplicationSummaryDto(
    Guid Id,
    string Name,
    Guid ZoneId,
    string ZoneName,
    TeamReferenceDto? Owner,
    string? Description,
    int ComponentCount,
    bool NeedsReview);

public sealed record ApplicationSearchResult(
    IReadOnlyList<ApplicationSummaryDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<SearchCorrection> Corrections);

/// <summary>Runs application searches. Implemented per database technology in Infrastructure.</summary>
public interface IApplicationSearch
{
    Task<SearchPage<ApplicationSummaryDto>> SearchAsync(ApplicationSearchCriteria criteria, CancellationToken cancellationToken = default);
}

/// <summary>Searches applications by free text (with typo tolerance) and filters.</summary>
public sealed class ApplicationSearchService(IApplicationSearch search, ISearchVocabulary vocabulary)
{
    public async Task<ApplicationSearchResult> SearchAsync(ApplicationSearchQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        Paging.Validate(query.Page, query.PageSize);
        if (!Enum.IsDefined(query.Sort))
        {
            throw new RequestValidationException($"Sort '{query.Sort}' is not one of: {string.Join(", ", Enum.GetNames<ApplicationSortField>())}.");
        }

        var terms = await SearchTerms.ResolveAsync(query.Q, vocabulary.GetApplicationValuesAsync, cancellationToken).ConfigureAwait(false);
        var page = await search.SearchAsync(
            new ApplicationSearchCriteria(
                terms.Alternatives,
                (query.Zones ?? []).Select(id => new AvailabilityZoneId(id)).ToList(),
                query.Environments ?? [],
                (query.Owners ?? []).Select(id => new TeamId(id)).ToList(),
                query.NeedsReview,
                query.Sort,
                query.Descending,
                query.Page,
                query.PageSize),
            cancellationToken).ConfigureAwait(false);
        return new ApplicationSearchResult(page.Items, page.TotalCount, query.Page, query.PageSize, terms.Corrections);
    }
}

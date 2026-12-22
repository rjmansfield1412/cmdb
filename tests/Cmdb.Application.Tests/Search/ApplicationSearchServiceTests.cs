using Cmdb.Application.Search;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Tests.Search;

public class ApplicationSearchServiceTests
{
    private readonly FakePorts _ports = new();

    private ApplicationSearchService Service => new(_ports, _ports);

    [Fact]
    public async Task Words_are_corrected_against_application_values_and_filters_pass_through()
    {
        var zone = Guid.NewGuid();
        var result = await Service.SearchAsync(new ApplicationSearchQuery(
            Q: "custmer", Zones: [zone], Environments: [DeploymentEnvironment.Test], NeedsReview: true, Sort: ApplicationSortField.Zone, Descending: true, Page: 2, PageSize: 10));

        var criteria = Assert.Single(_ports.Calls);
        Assert.Equal(["CUSTOMER"], criteria.Terms.Single());
        Assert.Equal("custmer", Assert.Single(result.Corrections).Term);
        Assert.Equal([new AvailabilityZoneId(zone)], criteria.Zones);
        Assert.Equal([DeploymentEnvironment.Test], criteria.Environments);
        Assert.Equal((true, ApplicationSortField.Zone, true, 2, 10), (criteria.NeedsReview, criteria.Sort, criteria.Descending, criteria.Page, criteria.PageSize));
    }

    [Fact]
    public async Task Bad_paging_sorting_and_too_many_words_are_rejected()
    {
        foreach (var query in new ApplicationSearchQuery[] { new(Page: 0), new(PageSize: 201), new(Sort: (ApplicationSortField)99), new(Q: "a b c d e f g h i j k") })
        {
            await Assert.ThrowsAsync<RequestValidationException>(() => Service.SearchAsync(query));
        }
    }

    private sealed class FakePorts : IApplicationSearch, ISearchVocabulary
    {
        public List<ApplicationSearchCriteria> Calls { get; } = [];

        public Task<SearchPage<ApplicationSummaryDto>> SearchAsync(ApplicationSearchCriteria criteria, CancellationToken cancellationToken = default)
        {
            Calls.Add(criteria);
            return Task.FromResult(new SearchPage<ApplicationSummaryDto>([], 0));
        }

        public Task<IReadOnlyCollection<string>> GetValuesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<string>> GetApplicationValuesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<string>>(["Customer Portal"]);
    }
}

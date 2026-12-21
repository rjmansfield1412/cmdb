using Cmdb.Application.Search;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Tests.Search;

public class VirtualMachineSearchServiceTests
{
    private readonly RecordingSearch _search = new();

    private VirtualMachineSearchService Service => new(_search, new FixedVocabulary(["Elasticsearch", "web-01"]));

    [Fact]
    public async Task Each_word_becomes_a_term_and_misspellings_are_reported()
    {
        var result = await Service.SearchAsync(new VirtualMachineSearchQuery(Q: "  web  elastcsearch "));

        var criteria = Assert.Single(_search.Calls);
        Assert.Equal(2, criteria.Terms.Count);
        Assert.Equal(["WEB"], criteria.Terms[0]);
        Assert.Equal(["ELASTICSEARCH"], criteria.Terms[1]);
        var correction = Assert.Single(result.Corrections);
        Assert.Equal("elastcsearch", correction.Term);
    }

    [Theory]
    [InlineData("https://DTA.eu.example.com/", "HTTPS://DTA.EU.EXAMPLE.COM")]
    [InlineData("https://dta.eu.example.com/orders?page=2#top", "HTTPS://DTA.EU.EXAMPLE.COM/ORDERS")]
    [InlineData("https://", "HTTPS://")]
    public async Task A_pasted_url_is_searched_in_the_form_it_is_stored(string typed, string expected)
    {
        await Service.SearchAsync(new VirtualMachineSearchQuery(Q: typed));

        Assert.Equal([expected], Assert.Single(_search.Calls).Terms.Single());
    }

    [Fact]
    public async Task A_url_written_in_a_description_is_still_found_as_typed()
    {
        var service = new VirtualMachineSearchService(_search, new FixedVocabulary(["See https://wiki/José", "https://wiki/Jos%C3%A9"]));

        await service.SearchAsync(new VirtualMachineSearchQuery(Q: "https://wiki/José"));

        Assert.Equal(["HTTPS://WIKI/JOSÉ", "HTTPS://WIKI/JOS%C3%A9"], Assert.Single(_search.Calls).Terms.Single());
    }

    [Fact]
    public async Task Filters_and_paging_pass_through()
    {
        var zone = Guid.NewGuid();

        var result = await Service.SearchAsync(new VirtualMachineSearchQuery(
            Zones: [zone], Environments: [DeploymentEnvironment.Test], Sort: VmSortField.Owner, Descending: true, Page: 3, PageSize: 10));

        var criteria = Assert.Single(_search.Calls);
        Assert.Empty(criteria.Terms);
        Assert.Equal([new AvailabilityZoneId(zone)], criteria.Zones);
        Assert.Equal([DeploymentEnvironment.Test], criteria.Environments);
        Assert.Equal((VmSortField.Owner, true, 3, 10), (criteria.Sort, criteria.Descending, criteria.Page, criteria.PageSize));
        Assert.Equal((3, 10), (result.Page, result.PageSize));
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(1, 0)]
    [InlineData(1, 201)]
    [InlineData(100_001, 200)]
    public async Task Out_of_range_paging_is_rejected(int page, int pageSize) =>
        await Assert.ThrowsAsync<RequestValidationException>(() => Service.SearchAsync(new VirtualMachineSearchQuery(Page: page, PageSize: pageSize)));

    [Fact]
    public async Task Versions_of_chosen_products_pass_through_and_are_capped_at_ten()
    {
        var redis = Guid.NewGuid();
        await Service.SearchAsync(new VirtualMachineSearchQuery(VersionsOf: [redis, redis]));
        Assert.Equal([new Cmdb.Domain.Catalog.ProductCatalogEntryId(redis)], Assert.Single(_search.Calls).VersionsOf);

        await Assert.ThrowsAsync<RequestValidationException>(() =>
            Service.SearchAsync(new VirtualMachineSearchQuery(VersionsOf: Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToList())));
    }

    [Fact]
    public async Task Too_many_words_are_rejected() =>
        await Assert.ThrowsAsync<RequestValidationException>(() => Service.SearchAsync(new VirtualMachineSearchQuery(Q: "a b c d e f g h i j k")));

    private sealed class RecordingSearch : IVirtualMachineSearch
    {
        public List<VirtualMachineSearchCriteria> Calls { get; } = [];

        public Task<SearchPage<VirtualMachineSummaryDto>> SearchAsync(VirtualMachineSearchCriteria criteria, CancellationToken cancellationToken = default)
        {
            Calls.Add(criteria);
            return Task.FromResult(new SearchPage<VirtualMachineSummaryDto>([], 0));
        }
    }

    private sealed class FixedVocabulary(IReadOnlyCollection<string> values) : ISearchVocabulary
    {
        public Task<IReadOnlyCollection<string>> GetValuesAsync(CancellationToken cancellationToken = default) => Task.FromResult(values);

        public Task<IReadOnlyCollection<string>> GetApplicationValuesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}

using System.Net;
using System.Text.Json;

namespace Cmdb.Api.Tests;

/// <summary>Search over HTTP, on a database of its own so the results are predictable.</summary>
public class SearchEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>, IAsyncLifetime
{
    private readonly ApiClient _api = new(factory.CreateClient());
    private string _ukZone = string.Empty;
    private string _rancher = string.Empty;

    public async Task InitializeAsync()
    {
        if ((await _api.GetAsync("/api/virtual-machines")).GetProperty("totalCount").GetInt32() > 0)
        {
            _ukZone = ApiClient.Id((await _api.GetAsync("/api/zones")).EnumerateArray().Single(z => z.GetProperty("name").GetString() == "UK South"));
            _rancher = ApiClient.Id((await _api.GetAsync("/api/catalog/products?type=ContainerPlatform"))[0]);
            return;
        }

        _ukZone = await _api.CreateZoneAsync("UK South");
        var usZone = await _api.CreateZoneAsync("US East");
        var rhel = await _api.CreateOsAsync("Red Hat Enterprise Linux");
        var elastic = await _api.CreateProductAsync("Elasticsearch", "Database", "Elastic");
        _rancher = await _api.CreateProductAsync("Rancher", "ContainerPlatform", "SUSE");

        var es = ApiClient.Id(await _api.RegisterVmAsync("es-01", usZone, rhel, "Test", await _api.CreateTeamAsync("Search team")));
        await _api.PostAsync($"/api/virtual-machines/{es}/software", new { productId = elastic, version = "8.15.0" });
        var k8s = ApiClient.Id(await _api.RegisterVmAsync("k8s-node-01", _ukZone, rhel, "Development", null));
        await _api.PostAsync($"/api/virtual-machines/{k8s}/software", new { productId = _rancher, version = "2.9.3" });
        await _api.RegisterVmAsync("web-01", _ukZone, rhel, "Production", await _api.CreateTeamAsync("Platform team"));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static string[] Names(JsonElement result) =>
        result.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToArray();

    [Fact]
    public async Task Free_text_search_matches_installed_software() =>
        Assert.Equal(["es-01"], Names(await _api.GetAsync("/api/virtual-machines?q=elastic")));

    [Fact]
    public async Task Misspelt_search_finds_the_vm_and_reports_the_correction()
    {
        var result = await _api.GetAsync("/api/virtual-machines?q=elastcsearch");

        Assert.Equal(["es-01"], Names(result));
        var correction = Assert.Single(result.GetProperty("corrections").EnumerateArray());
        Assert.Equal("elastcsearch", correction.GetProperty("term").GetString());
        Assert.Equal(["ELASTICSEARCH"], correction.GetProperty("matches").EnumerateArray().Select(m => m.GetString()));
    }

    [Theory]
    [InlineData("enterprise linux 9.4")]
    [InlineData("9.4")]
    public async Task Os_version_finds_the_vms_running_it(string q)
    {
        var result = await _api.GetAsync($"/api/virtual-machines?q={Uri.EscapeDataString(q)}");

        Assert.Equal(["es-01", "k8s-node-01", "web-01"], Names(result));
        Assert.Empty(result.GetProperty("corrections").EnumerateArray());
    }

    [Fact]
    public async Task Mistyped_os_version_finds_the_vms_and_reports_the_correction()
    {
        var result = await _api.GetAsync("/api/virtual-machines?q=9.44");

        Assert.Equal(["es-01", "k8s-node-01", "web-01"], Names(result));
        var correction = Assert.Single(result.GetProperty("corrections").EnumerateArray());
        Assert.Equal(["9.4"], correction.GetProperty("matches").EnumerateArray().Select(m => m.GetString()));
    }

    [Fact]
    public async Task Filters_combine_and_repeat()
    {
        Assert.Equal(["k8s-node-01", "web-01"], Names(await _api.GetAsync($"/api/virtual-machines?zone={_ukZone}")));
        Assert.Equal(["es-01", "k8s-node-01"], Names(await _api.GetAsync("/api/virtual-machines?environment=Test&environment=Development")));
        Assert.Equal(["k8s-node-01"], Names(await _api.GetAsync("/api/virtual-machines?productType=ContainerPlatform")));
        Assert.Equal(["k8s-node-01"], Names(await _api.GetAsync($"/api/virtual-machines?product={_rancher}&zone={_ukZone}")));
    }

    [Fact]
    public async Task Sort_and_paging()
    {
        var result = await _api.GetAsync("/api/virtual-machines?sort=Owner&descending=true&page=1&pageSize=2");

        Assert.Equal(["es-01", "web-01"], Names(result));
        Assert.Equal((3, 1, 2), (result.GetProperty("totalCount").GetInt32(), result.GetProperty("page").GetInt32(), result.GetProperty("pageSize").GetInt32()));
        var row = result.GetProperty("items")[0];
        Assert.Equal(("US East", "Test", 1), (row.GetProperty("zoneName").GetString(), row.GetProperty("environment").GetString(), row.GetProperty("softwareCount").GetInt32()));
    }

    [Fact]
    public async Task Out_of_range_page_size_is_a_400() =>
        await _api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Get, "/api/virtual-machines?pageSize=500");
}

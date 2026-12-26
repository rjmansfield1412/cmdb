using System.Net;
using System.Text.Json;

namespace Cmdb.Api.Tests;

/// <summary>The team catalogue over HTTP, and teams as the owners of VMs and applications.</summary>
public class TeamEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    private readonly ApiClient _api = new(factory.CreateClient());

    private static string? Text(JsonElement element, string property) => element.GetProperty(property).GetString();

    private static JsonElement[] Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToArray();

    [Fact]
    public async Task Teams_can_be_created_read_listed_edited_and_deleted_and_are_audited()
    {
        var name = ApiClient.Unique("Payments");
        var created = await _api.PostAsync("/api/catalog/teams", new { name, description = "Cards" });
        var id = ApiClient.Id(created);

        Assert.Equal((name, "Cards"), (Text(created, "name"), Text(created, "description")));
        Assert.Equal(name, Text(await _api.GetAsync($"/api/catalog/teams/{id}"), "name"));
        Assert.Contains((await _api.GetAsync("/api/catalog/teams")).EnumerateArray(), t => ApiClient.Id(t) == id);
        await _api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/api/catalog/teams", new { name = name.ToUpperInvariant() });
        await _api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/catalog/teams", new { name = " " });
        await _api.PutAsync($"/api/catalog/teams/{id}", new { name = name + " 2" });
        await _api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/catalog/teams/{id}");
        await _api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/catalog/teams/{id}");

        var log = Items(await _api.GetAsync("/api/audit?itemType=Team")).Where(e => Text(e, "itemId") == id).Select(e => Text(e, "summary"));
        Assert.Equal(["Deleted", $"Renamed from {name} to {name} 2", "Created"], log);
    }

    [Fact]
    public async Task Team_list_is_sorted_by_name_ignoring_case()
    {
        var prefix = ApiClient.Unique("sort");
        await _api.CreateTeamAsync($"{prefix}-b");
        await _api.CreateTeamAsync($"{prefix}-A");

        var names = (await _api.GetAsync("/api/catalog/teams")).EnumerateArray().Select(t => Text(t, "name")!).Where(n => n.StartsWith(prefix, StringComparison.Ordinal));
        Assert.Equal([$"{prefix}-A", $"{prefix}-b"], names);
    }

    [Fact]
    public async Task Owned_items_show_filter_and_protect_their_team()
    {
        var (zone, name) = (await _api.CreateZoneAsync(), ApiClient.Unique("Owners"));
        var team = await _api.CreateTeamAsync(name);
        var vm = await _api.RegisterVmAsync(ApiClient.Unique("vm"), zone, await _api.CreateOsAsync(), ownerId: team);
        var app = await _api.PostAsync("/api/applications", new { name = "DTA", zoneId = zone, ownerId = team });
        Assert.Equal((team, name), (Text(vm.GetProperty("owner"), "id"), Text(app.GetProperty("owner"), "name")));

        var refused = await _api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Delete, $"/api/catalog/teams/{team}");
        Assert.Contains("owns 1 virtual machine and 1 application", Text(refused, "detail"), StringComparison.Ordinal);

        var renamed = ApiClient.Unique("Renamed");
        await _api.PutAsync($"/api/catalog/teams/{team}", new { name = renamed });
        foreach (var path in new[] { "virtual-machines", "applications" })
        {
            var row = Assert.Single(Items(await _api.GetAsync($"/api/{path}?owner={team}")));
            Assert.Equal(renamed, Text(row.GetProperty("owner"), "name"));
            Assert.Single(Items(await _api.GetAsync($"/api/{path}?q={renamed}")));
            Assert.Empty(Items(await _api.GetAsync($"/api/{path}?owner={Guid.NewGuid()}")));
        }
    }

    [Fact]
    public async Task An_owner_must_be_a_known_team_and_never_text()
    {
        var (zone, os) = (await _api.CreateZoneAsync(), await _api.CreateOsAsync());
        var team = await _api.CreateTeamAsync();
        var vm = ApiClient.Id(await _api.RegisterVmAsync(ApiClient.Unique("vm"), zone, os, ownerId: team));
        var app = ApiClient.Id(await _api.PostAsync("/api/applications", new { name = "DTA", zoneId = zone, ownerId = team }));
        var newVm = new { name = ApiClient.Unique("vm"), zoneId = zone, environment = "Test", operatingSystemId = os };

        foreach (var url in new[] { $"/api/virtual-machines/{vm}/details", $"/api/applications/{app}/details" })
        {
            await _api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Put, url, new { ownerId = Guid.NewGuid(), description = "x" });
            await _api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Put, url, new { description = "x" });
            await _api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Put, url, new { ownerId = (string?)null, owner = "Payments", description = "x" });
        }

        await _api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/virtual-machines", new { newVm.name, newVm.zoneId, newVm.environment, newVm.operatingSystemId, owner = "Payments" });
        await _api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/applications", new { name = "Other", zoneId = zone, owner = "Payments" });

        Assert.Equal(team, Text((await _api.GetAsync($"/api/virtual-machines/{vm}")).GetProperty("owner"), "id"));
        Assert.Equal(JsonValueKind.Null, (await _api.PutAsync($"/api/virtual-machines/{vm}/details", new { ownerId = (string?)null })).GetProperty("owner").ValueKind);
        Assert.Equal(JsonValueKind.Null, (await _api.PutAsync($"/api/applications/{app}/details", new { ownerId = (string?)null })).GetProperty("owner").ValueKind);
    }

    [Fact]
    public async Task Catalogue_entries_report_their_usage()
    {
        var (os, product) = (await _api.CreateOsAsync(), await _api.CreateProductAsync());
        var vm = ApiClient.Id(await _api.RegisterVmAsync(ApiClient.Unique("vm"), await _api.CreateZoneAsync(), os));
        await _api.PostAsync($"/api/virtual-machines/{vm}/software", new { productId = product, version = "1" });

        foreach (var url in new[] { $"/api/catalog/operating-systems/{os}/usage", $"/api/catalog/products/{product}/usage" })
        {
            var usage = await _api.GetAsync(url);
            Assert.Equal((1, 0), (usage.GetProperty("virtualMachines").GetInt32(), usage.GetProperty("applications").GetInt32()));
        }

        await _api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/catalog/products/{Guid.NewGuid()}/usage");
    }
}

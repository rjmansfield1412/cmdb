using System.Net;
using System.Text.Json;

namespace Cmdb.Api.Tests;

public class ApplicationEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    private readonly ApiClient _api = new(factory.CreateClient(), "Rob");

    private static string Text(JsonElement element, string property) => element.GetProperty(property).GetString()!;

    private static JsonElement[] List(JsonElement element, string property) => element.GetProperty(property).EnumerateArray().ToArray();

    private async Task<string> AppAsync(string name, string zone) => ApiClient.Id(await _api.PostAsync("/api/applications", new { name, zoneId = zone }));

    private async Task<string> ComponentAsync(string app, string name = "Web", string? productId = null) =>
        ApiClient.Id(List(await _api.PostAsync($"/api/applications/{app}/components", new { name, type = "Web", productId }), "components").Single(c => Text(c, "name") == name));

    private async Task<string> VmAsync(string zone, string environment = "Production") =>
        ApiClient.Id(await _api.RegisterVmAsync(ApiClient.Unique("vm"), zone, await _api.CreateOsAsync(), environment));

    private static object Endpoint(string url, string exposure = "Internal", string environment = "Production") => new { url, exposure, environment };

    private Task<JsonElement> RefusedAsync(HttpStatusCode status, HttpMethod method, string url, object? body = null) => _api.ExpectAsync(status, method, url, body);

    [Fact]
    public async Task An_application_can_be_created_read_changed_and_deleted()
    {
        var zone = await _api.CreateZoneAsync();
        var name = ApiClient.Unique("DTA");
        using var response = await _api.SendAsync(HttpMethod.Post, "/api/applications", new { name, zoneId = zone, ownerId = (string?)null, description = "Tenant app" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = ApiClient.Id(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement);
        Assert.EndsWith($"/api/applications/{id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);

        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/api/applications", new { name = name.ToUpperInvariant(), zoneId = zone });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/applications", new { name = "X", zoneId = Guid.NewGuid() });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/applications", new { name = " ", zoneId = zone });

        Assert.Equal(name + "2", Text(await _api.PutAsync($"/api/applications/{id}/name", new { name = name + "2" }), "name"));
        var team = ApiClient.Unique("New");
        var details = await _api.PutAsync($"/api/applications/{id}/details", new { ownerId = await _api.CreateTeamAsync(team), description = (string?)null });
        Assert.Equal(team, Text(details.GetProperty("owner"), "name"));

        var history = List(await _api.GetAsync($"/api/applications/{id}/history"), "items");
        Assert.Equal(["Owner and description changed", "Renamed", "Created"], history.Select(e => Text(e, "summary")));
        Assert.All(history, e => Assert.Equal(("Application", "Rob"), (Text(e, "itemType"), Text(e, "userDisplayName"))));

        await _api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/applications/{id}");
        foreach (var url in new[] { "", "/impact" })
        {
            await RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/applications/{id}{url}");
        }

        Assert.Equal("Deleted", Text(List(await _api.GetAsync($"/api/applications/{id}/history"), "items")[0], "summary"));
        await RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/applications/{Guid.NewGuid()}/history");
    }

    [Fact]
    public async Task Components_placements_and_software_links()
    {
        var zone = await _api.CreateZoneAsync();
        var app = await AppAsync(ApiClient.Unique("app"), zone);
        var redis = await _api.CreateProductAsync();
        var other = await _api.CreateProductAsync();
        var cache = await ComponentAsync(app, "Cache", redis);
        var url = $"/api/applications/{app}/components/{cache}";
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"/api/applications/{app}/components", new { name = "CACHE", type = "Web" });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"/api/applications/{app}/components", new { name = "No type" });
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Delete, $"/api/catalog/products/{redis}");

        var vm = await VmAsync(zone);
        var software = List(await _api.PostAsync($"/api/virtual-machines/{vm}/software", new { productId = redis, version = "7.2" }), "software").Select(ApiClient.Id).Single();
        var wrong = List(await _api.PostAsync($"/api/virtual-machines/{vm}/software", new { productId = other, version = "1" }), "software").Select(ApiClient.Id).Single(s => s != software);
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"{url}/placements", new { virtualMachineId = vm, installedSoftwareId = wrong });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"{url}/placements", new { virtualMachineId = await VmAsync(await _api.CreateZoneAsync()) });

        var placed = List(await _api.PostAsync($"{url}/placements", new { virtualMachineId = vm, installedSoftwareId = software }), "components").Single();
        var placement = List(placed, "placements").Single();
        Assert.Equal("7.2", Text(placement.GetProperty("software"), "version"));
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"{url}/placements", new { virtualMachineId = vm });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, url, new { name = "Cache", type = "Cache", productId = other });

        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"{url}/placements/{ApiClient.Id(placement)}", new { });
        var unlinked = await _api.PutAsync($"{url}/placements/{ApiClient.Id(placement)}", new { installedSoftwareId = (string?)null });
        Assert.Equal(JsonValueKind.Null, List(List(unlinked, "components").Single(), "placements").Single().GetProperty("software").ValueKind);
        Assert.Equal("Cache 2", Text(List(await _api.PutAsync(url, new { name = "Cache 2", type = "Cache", productId = other }), "components").Single(), "name"));

        var removed = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Delete, $"{url}/placements/{ApiClient.Id(placement)}");
        Assert.Empty(List(List(removed, "components").Single(), "placements"));
        await RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Delete, $"{url}/placements/{ApiClient.Id(placement)}");
        Assert.Empty(List(await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Delete, url), "components"));
        await RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Put, url, new { name = "x", type = "Web" });
    }

    [Fact]
    public async Task The_same_application_runs_in_three_zones_each_on_its_own_domain()
    {
        var name = ApiClient.Unique("DTA");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var zoneNames = new List<string>();
        foreach (var region in new[] { "eu", "uswest", "useast" })
        {
            var zoneName = $"{region}-{suffix}";
            zoneNames.Add(zoneName);
            var zone = await _api.CreateZoneAsync(zoneName);
            var domain = $"{region}{suffix}.example.com";
            Assert.Equal(domain, Text(await _api.PutAsync($"/api/zones/{zone}/external-domain", new { externalDomain = domain.ToUpperInvariant() }), "externalDomain"));
            var app = await AppAsync(name, zone);
            var endpoints = $"/api/applications/{app}/components/{await ComponentAsync(app)}/endpoints";

            await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, endpoints, Endpoint($"https://dta.not{domain}", "External"));
            await _api.PostAsync(endpoints, Endpoint($"https://dta.{domain}", "External"));
            await _api.PostAsync(endpoints, Endpoint("https://orders.internal/api"));
        }

        var found = List(await _api.GetAsync($"/api/applications?q={name}&sort=Zone"), "items");
        Assert.Equal(zoneNames.Order(StringComparer.Ordinal), found.Select(a => Text(a, "zoneName")));
        Assert.All(found, a => Assert.Equal(name, Text(a, "name")));

        var clash = await _api.CreateZoneAsync();
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Put, $"/api/zones/{clash}/external-domain", new { externalDomain = $"eu{suffix}.example.com" });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"/api/zones/{clash}/external-domain", new { externalDomain = "https://x.example.com" });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"/api/zones/{clash}/external-domain", new { });

        // An External URL recorded before its zone had a domain can still have its other details changed.
        var older = await AppAsync("Older", clash);
        var endpoint = $"/api/applications/{older}/components/{await ComponentAsync(older)}/endpoints";
        var recorded = List(List(await _api.PostAsync(endpoint, Endpoint($"https://{suffix}.test", "External")), "components").Single(), "endpoints").Single();
        await _api.PutAsync($"/api/zones/{clash}/external-domain", new { externalDomain = $"late{suffix}.example.com" });
        await _api.PutAsync($"{endpoint}/{ApiClient.Id(recorded)}", Endpoint($"https://{suffix}.test", "External", "Test"));
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"{endpoint}/{ApiClient.Id(recorded)}", Endpoint($"https://new{suffix}.test", "External"));

        Assert.Equal(JsonValueKind.Null, (await _api.PutAsync($"/api/zones/{clash}/external-domain", new { externalDomain = (string?)null })).GetProperty("externalDomain").ValueKind);
    }

    [Fact]
    public async Task Endpoint_urls_are_checked_and_list_the_vms_in_their_environment()
    {
        var zone = await _api.CreateZoneAsync();
        var app = await AppAsync(ApiClient.Unique("app"), zone);
        var component = $"/api/applications/{app}/components/{await ComponentAsync(app)}";
        var (production, test) = (await VmAsync(zone), await VmAsync(zone, "Test"));
        await _api.PostAsync($"{component}/placements", new { virtualMachineId = production });
        await _api.PostAsync($"{component}/placements", new { virtualMachineId = test });
        var host = $"{Guid.NewGuid():N}.example.com";

        var added = await _api.PostAsync($"{component}/endpoints", Endpoint($"https://{host.ToUpperInvariant()}:443/orders/", "External"));
        var endpoint = List(List(added, "components").Single(), "endpoints").Single();
        Assert.Equal($"https://{host}/orders", Text(endpoint, "url"));
        Assert.Equal([production], List(endpoint, "virtualMachines").Select(ApiClient.Id));

        await _api.PostAsync($"{component}/endpoints", Endpoint($"https://{host}/billing"));
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"{component}/endpoints", Endpoint($"https://{host}/orders", environment: "Test"));
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"{component}/endpoints", Endpoint($"https://user:pw@{host}"));
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"{component}/endpoints", new { url = $"https://{host}/x", environment = "Test" });

        var elsewhere = await AppAsync("Other", await _api.CreateZoneAsync());
        var elsewhereEndpoints = $"/api/applications/{elsewhere}/components/{await ComponentAsync(elsewhere)}/endpoints";
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, elsewhereEndpoints, Endpoint($"https://{host}/orders", "External"));
        await _api.PostAsync(elsewhereEndpoints, Endpoint($"https://{host}/billing"));

        var url = $"{component}/endpoints/{ApiClient.Id(endpoint)}";
        var changed = await _api.PutAsync(url, Endpoint($"https://{host}/orders", "External", "Test"));
        Assert.Equal([test], List(List(List(changed, "components").Single(), "endpoints").Single(e => ApiClient.Id(e) == ApiClient.Id(endpoint)), "virtualMachines").Select(ApiClient.Id));

        var vms = List(await _api.GetAsync($"/api/virtual-machines?q=https://{host}/orders"), "items");
        Assert.Equal([test], vms.Select(ApiClient.Id));
        Assert.Equal([app], List(vms.Single(), "applications").Select(ApiClient.Id));

        await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Delete, url);
        await RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Delete, url);
    }

    [Fact]
    public async Task Dependencies_impact_and_deleting_a_vm_end_to_end()
    {
        var zone = await _api.CreateZoneAsync();
        var (elastic, portal, billing) = (await AppAsync("Elastic", zone), await AppAsync("Portal", zone), await AppAsync("Billing", zone));
        await _api.PostAsync($"/api/applications/{portal}/dependencies", new { applicationId = elastic });
        await _api.PostAsync($"/api/applications/{billing}/dependencies", new { applicationId = portal });
        await _api.PostAsync($"/api/applications/{elastic}/dependencies", new { applicationId = billing });
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"/api/applications/{portal}/dependencies", new { applicationId = elastic });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"/api/applications/{portal}/dependencies", new { applicationId = portal });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"/api/applications/{portal}/dependencies", new { applicationId = await AppAsync("Elastic", await _api.CreateZoneAsync()) });

        var vm = await VmAsync(zone);
        await _api.PostAsync($"/api/applications/{elastic}/components/{await ComponentAsync(elastic, "Node")}/placements", new { virtualMachineId = vm });
        var impact = await _api.GetAsync($"/api/virtual-machines/{vm}/impact");
        Assert.Equal("Production", Text(impact, "environment"));
        Assert.Equal([elastic], List(impact, "placed").Select(ApiClient.Id));
        Assert.Equal(["Portal", "Billing"], List(impact, "indirect").Select(a => Text(a, "name")));
        Assert.Equal(["Portal", "Elastic"], List(List(impact, "indirect")[1], "through").Select(a => Text(a, "name")));
        Assert.Equal(["Billing", "Elastic"], List(await _api.GetAsync($"/api/applications/{portal}/impact"), "affected").Select(a => Text(a, "name")));

        await _api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/virtual-machines/{vm}");
        var flagged = await _api.GetAsync($"/api/applications/{elastic}");
        Assert.True(flagged.GetProperty("needsReview").GetBoolean());
        var reason = List(flagged, "reviewReasons").Single();
        Assert.EndsWith("was deleted. Node has no VMs left in Production.", Text(reason, "what"), StringComparison.Ordinal);
        Assert.Equal("Rob", Text(reason, "by"));
        Assert.StartsWith("Needs review: ", Text(List(await _api.GetAsync($"/api/applications/{elastic}/history"), "items")[0], "summary"), StringComparison.Ordinal);
        Assert.Equal([elastic], List(await _api.GetAsync($"/api/applications?zone={zone}&needsReview=true"), "items").Select(ApiClient.Id));

        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"/api/applications/{elastic}/review", new { reasonIds = Array.Empty<string>() });
        var reviewed = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Post, $"/api/applications/{elastic}/review", new { reasonIds = new[] { ApiClient.Id(reason) } });
        Assert.False(reviewed.GetProperty("needsReview").GetBoolean());

        await _api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/applications/{portal}");
        Assert.Empty(List(await _api.GetAsync($"/api/applications/{billing}"), "dependsOn"));
        await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Delete, $"/api/applications/{elastic}/dependencies/{billing}");
        await RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Delete, $"/api/applications/{elastic}/dependencies/{billing}");
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Delete, $"/api/zones/{zone}");
    }

    [Fact]
    public async Task Copying_reports_what_was_left_out()
    {
        var (from, to) = (await _api.CreateZoneAsync(), await _api.CreateZoneAsync());
        var app = await AppAsync("DTA", from);
        await _api.PostAsync($"/api/applications/{app}/dependencies", new { applicationId = await AppAsync("Elastic", from) });
        await _api.PostAsync($"/api/applications/{app}/components/{await ComponentAsync(app)}/endpoints", Endpoint($"https://{Guid.NewGuid():N}.example.com", "External"));

        var copy = await _api.PostAsync($"/api/applications/{app}/copies", new { zoneId = to });

        Assert.Equal(to, ApiClient.Id(copy.GetProperty("application").GetProperty("zone")));
        Assert.Equal(["Elastic"], List(copy, "dependenciesLeftOut").Select(d => d.GetString()));
        Assert.Equal("External", Text(List(copy, "urlsLeftOut").Single(), "reason"));
        await RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"/api/applications/{app}/copies", new { zoneId = to });
        await RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Post, $"/api/applications/{Guid.NewGuid()}/copies", new { zoneId = to });
    }

    [Fact]
    public async Task Everything_needs_a_signed_in_user()
    {
        var anonymous = new ApiClient(factory.CreateClient(), username: null);
        foreach (var url in new[] { "/api/applications", $"/api/applications/{Guid.NewGuid()}", $"/api/applications/{Guid.NewGuid()}/impact", $"/api/virtual-machines/{Guid.NewGuid()}/impact" })
        {
            await anonymous.ExpectAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, url);
        }

        await anonymous.ExpectAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "/api/applications", new { name = "x" });
        await RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Get, "/api/applications?pageSize=0");
    }
}

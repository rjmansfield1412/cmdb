using System.Net;
using System.Text.Json;

namespace Cmdb.Api.Tests;

public class AuditEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    /// <summary>Leaves out sign-ins, which an administrator would otherwise see.</summary>
    private const string Changes = "&action=Created&action=Updated&action=Deleted";

    private static JsonElement[] Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToArray();

    private ApiClient As(string username) => new(factory.CreateClient(), username);

    [Fact]
    public async Task Each_change_is_in_the_audit_log_with_who_made_it()
    {
        var name = ApiClient.Unique("auditor");
        var api = As(name);
        var me = ApiClient.Id(await api.GetAsync("/api/session"));
        var zoneName = ApiClient.Unique("zone");

        var zone = await api.CreateZoneAsync(zoneName);
        await api.PutAsync($"/api/zones/{zone}", new { name = zoneName, description = "Edited" });
        var product = await api.CreateProductAsync();
        var os = await api.CreateOsAsync();

        var mine = Items(await api.GetAsync($"/api/audit?user={me}{Changes}"));
        Assert.Equal(["Created OsCatalogEntry", "Created ProductCatalogEntry", "Updated AvailabilityZone", "Created AvailabilityZone"],
            mine.Select(e => $"{e.GetProperty("action").GetString()} {e.GetProperty("itemType").GetString()}"));
        Assert.All(mine, e => Assert.Equal(name, e.GetProperty("userDisplayName").GetString()));
        Assert.Equal((zone, zoneName), (mine[3].GetProperty("itemId").GetString(), mine[3].GetProperty("itemName").GetString()));
        Assert.Equal(product, mine[1].GetProperty("itemId").GetString());
        Assert.Equal(os, mine[0].GetProperty("itemId").GetString());
    }

    [Fact]
    public async Task A_failed_change_leaves_no_entry()
    {
        var api = As(ApiClient.Unique("failer"));
        var me = ApiClient.Id(await api.GetAsync("/api/session"));
        var name = ApiClient.Unique("dup");
        await api.CreateZoneAsync(name);

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/api/zones", new { name });
        await api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/zones", new { name = " " });
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Delete, $"/api/zones/{Guid.NewGuid()}");

        Assert.Single(Items(await api.GetAsync($"/api/audit?user={me}{Changes}")));
    }

    [Fact]
    public async Task Vm_history_shows_its_own_and_its_software_changes_and_outlives_the_vm()
    {
        var api = As(ApiClient.Unique("vm-admin"));
        var vmName = ApiClient.Unique("vm");
        var vm = ApiClient.Id(await api.RegisterVmAsync(vmName, await api.CreateZoneAsync(), await api.CreateOsAsync()));
        var redis = await api.CreateProductAsync("Redis " + Guid.NewGuid().ToString("N")[..6]);
        await api.PostAsync($"/api/virtual-machines/{vm}/software", new { productId = redis, version = "7.2.4" });
        await api.PutAsync($"/api/virtual-machines/{vm}/environment", new { environment = "Test" });

        var history = Items(await api.GetAsync($"/api/virtual-machines/{vm}/history"));
        var summaries = history.Select(e => e.GetProperty("summary").GetString()!).ToList();
        Assert.Equal(3, summaries.Count);
        Assert.Equal("Environment changed", summaries[0]);
        Assert.StartsWith("Installed Redis ", summaries[1], StringComparison.Ordinal);
        Assert.Equal("Registered", summaries[2]);
        Assert.All(history, e => Assert.Equal(vm, e.GetProperty("virtualMachineId").GetString()));

        await api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/virtual-machines/{vm}");

        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/virtual-machines/{vm}");
        var after = Items(await api.GetAsync($"/api/virtual-machines/{vm}/history"));
        Assert.Equal((4, "Deleted", vmName), (after.Length, after[0].GetProperty("action").GetString(), after[0].GetProperty("itemName").GetString()));
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/virtual-machines/{Guid.NewGuid()}/history");
        var deleted = Items(await api.GetAsync("/api/audit?action=Deleted&itemType=VirtualMachine"));
        Assert.Contains(deleted, e => e.GetProperty("itemName").GetString() == vmName && e.GetProperty("itemId").GetString() == vm);
    }

    [Fact]
    public async Task Application_history_outlives_the_application_but_other_ids_are_not_found()
    {
        var api = As(ApiClient.Unique("app-admin"));
        var zone = await api.CreateZoneAsync();
        var app = ApiClient.Id(await api.PostAsync("/api/applications", new { name = "DTA", zoneId = zone }));
        await api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/applications/{app}");

        Assert.Equal(["Deleted", "Created"], Items(await api.GetAsync($"/api/applications/{app}/history")).Select(e => e.GetProperty("summary").GetString()));
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/applications/{Guid.NewGuid()}/history");
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/applications/{zone}/history");
    }

    [Fact]
    public async Task Sign_ins_are_listed_for_an_administrator()
    {
        // Who may not see them is tested per role in SignIn/RoleTests.
        var api = As(ApiClient.Unique("quiet"));
        var me = ApiClient.Id(await api.GetAsync("/api/session"));

        var entry = Assert.Single(Items(await api.GetAsync($"/api/audit?user={me}")));

        Assert.Equal(("SignedIn", false), (entry.GetProperty("action").GetString(), entry.GetProperty("isVerified").GetBoolean()));
    }

    [Fact]
    public async Task Date_filters_and_paging_work_over_http()
    {
        var api = As(ApiClient.Unique("pager"));
        var me = ApiClient.Id(await api.GetAsync("/api/session"));
        static string Day(int offset) => DateTime.UtcNow.AddDays(offset).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        await api.CreateZoneAsync();
        await api.CreateZoneAsync();

        // From yesterday to tomorrow, so a run that crosses midnight UTC still finds both entries.
        var page = await api.GetAsync($"/api/audit?user={me}{Changes}&from={Day(-1)}&to={Day(1)}&page=2&pageSize=1");
        Assert.Equal((2, 2, 1), (page.GetProperty("totalCount").GetInt32(), page.GetProperty("page").GetInt32(), Items(page).Length));
        Assert.Empty(Items(await api.GetAsync($"/api/audit?user={me}&to=2000-01-01")));
        await api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Get, "/api/audit?from=2026-12-21&to=2026-12-01");
    }

    [Fact]
    public async Task Search_rows_carry_versions_of_chosen_products()
    {
        var api = As(ApiClient.Unique("versions"));
        var vmName = ApiClient.Unique("cache");
        var vm = ApiClient.Id(await api.RegisterVmAsync(vmName, await api.CreateZoneAsync(), await api.CreateOsAsync()));
        var redis = await api.CreateProductAsync("Redis " + Guid.NewGuid().ToString("N")[..6]);
        var other = await api.CreateProductAsync();
        await api.PostAsync($"/api/virtual-machines/{vm}/software", new { productId = redis, version = "7.2.4" });
        await api.PostAsync($"/api/virtual-machines/{vm}/software", new { productId = redis, version = "6.2" });

        var row = Items(await api.GetAsync($"/api/virtual-machines?q={vmName}&versionsOf={redis}&versionsOf={other}")).Single();
        var versions = row.GetProperty("productVersions");

        Assert.Equal(["6.2", "7.2.4"], versions.GetProperty(redis).EnumerateArray().Select(v => v.GetString()));
        Assert.Equal(0, versions.GetProperty(other).GetArrayLength());
        var tooMany = string.Concat(Enumerable.Range(0, 11).Select(_ => $"&versionsOf={Guid.NewGuid()}"));
        await api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Get, $"/api/virtual-machines?pageSize=1{tooMany}");
    }

    [Fact]
    public async Task Products_with_the_same_name_from_different_vendors_are_a_409()
    {
        var api = As(ApiClient.Unique("catalogue"));
        var name = ApiClient.Unique("Redis");
        await api.CreateProductAsync(name, vendor: "Redis Ltd");

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/api/catalog/products", new { vendor = "Someone else", name = name.ToUpperInvariant(), type = "Database" });
    }
}

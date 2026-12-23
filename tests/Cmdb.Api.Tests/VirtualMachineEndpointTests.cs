using System.Net;
using System.Text.Json;

namespace Cmdb.Api.Tests;

public class VirtualMachineEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    private ApiClient Api => new(factory.CreateClient());

    [Fact]
    public async Task Registered_vm_is_returned_with_display_names()
    {
        var api = Api;
        var zoneName = ApiClient.Unique("zone");
        var zone = await api.CreateZoneAsync(zoneName);
        var os = await api.CreateOsAsync("Red Hat Enterprise Linux " + Guid.NewGuid().ToString("N")[..6]);
        var name = ApiClient.Unique("vm");

        var created = await api.RegisterVmAsync(name, zone, os, "Staging");
        var fetched = await api.GetAsync($"/api/virtual-machines/{ApiClient.Id(created)}");

        Assert.Equal(name, fetched.GetProperty("name").GetString());
        Assert.Equal(zoneName, fetched.GetProperty("zone").GetProperty("name").GetString());
        Assert.Equal("Staging", fetched.GetProperty("environment").GetString());
        var osJson = fetched.GetProperty("operatingSystem");
        Assert.Equal(("Linux", "5.14.0-427.el9"), (osJson.GetProperty("family").GetString(), osJson.GetProperty("build").GetString()));
        Assert.EndsWith("Server 9.4", osJson.GetProperty("displayName").GetString(), StringComparison.Ordinal);
        Assert.Equal(0, fetched.GetProperty("software").GetArrayLength());
    }

    [Fact]
    public async Task Each_change_endpoint_applies_its_change()
    {
        var api = Api;
        var vm = await NewVmAsync(api);
        var id = ApiClient.Id(vm);
        var newName = ApiClient.Unique("renamed");
        var otherOs = await api.CreateOsAsync();

        Assert.Equal(newName, (await api.PutAsync($"/api/virtual-machines/{id}/name", new { name = newName })).GetProperty("name").GetString());
        Assert.Equal("Test", (await api.PutAsync($"/api/virtual-machines/{id}/environment", new { environment = "Test" })).GetProperty("environment").GetString());

        var os = (await api.PutAsync($"/api/virtual-machines/{id}/operating-system", new { operatingSystemId = otherOs, build = "5.14.0-503" })).GetProperty("operatingSystem");
        Assert.Equal((otherOs, "5.14.0-503"), (ApiClient.Id(os), os.GetProperty("build").GetString()));

        var team = ApiClient.Unique("Data team");
        var details = await api.PutAsync($"/api/virtual-machines/{id}/details", new { ownerId = await api.CreateTeamAsync(team), description = (string?)null });
        Assert.Equal(team, details.GetProperty("owner").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, details.GetProperty("description").ValueKind);
    }

    [Fact]
    public async Task The_zone_cannot_be_changed()
    {
        var api = Api;
        var id = ApiClient.Id(await NewVmAsync(api));

        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Put, $"/api/virtual-machines/{id}/zone", new { zoneId = await api.CreateZoneAsync() });
    }

    [Fact]
    public async Task Software_can_be_installed_updated_and_uninstalled()
    {
        var api = Api;
        var vm = await NewVmAsync(api);
        var id = ApiClient.Id(vm);
        var redis = await api.CreateProductAsync("Redis " + Guid.NewGuid().ToString("N")[..6], "Database", "Redis Ltd");

        using var response = await api.SendAsync(HttpMethod.Post, $"/api/virtual-machines/{id}/software", new { productId = redis, version = "7.2.4", installPath = "/opt/redis" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var afterInstall = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var software = Assert.Single(afterInstall.GetProperty("software").EnumerateArray());
        var softwareId = ApiClient.Id(software);
        Assert.EndsWith($"/software/{softwareId}", response.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Equal(("Redis Ltd", "Database", "7.2.4"), (software.GetProperty("vendor").GetString(), software.GetProperty("productType").GetString(), software.GetProperty("version").GetString()));

        var afterUpdate = await api.PutAsync($"/api/virtual-machines/{id}/software/{softwareId}", new { version = "7.4.0", installPath = (string?)null });
        Assert.Equal("7.4.0", afterUpdate.GetProperty("software")[0].GetProperty("version").GetString());

        var afterUninstall = await api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Delete, $"/api/virtual-machines/{id}/software/{softwareId}");
        Assert.Equal(0, afterUninstall.GetProperty("software").GetArrayLength());
    }

    [Fact]
    public async Task Installing_the_same_version_twice_is_a_400()
    {
        var api = Api;
        var id = ApiClient.Id(await NewVmAsync(api));
        var product = await api.CreateProductAsync();
        await api.PostAsync($"/api/virtual-machines/{id}/software", new { productId = product, version = "1.0" });

        await api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"/api/virtual-machines/{id}/software", new { productId = product, version = "1.0" });
        await api.PostAsync($"/api/virtual-machines/{id}/software", new { productId = product, version = "2.0" });
    }

    [Fact]
    public async Task Search_ignores_case_of_accented_letters()
    {
        var api = Api;
        var owner = $"José Müller {Guid.NewGuid():N}";
        var vm = await api.RegisterVmAsync(ApiClient.Unique("hr"), await api.CreateZoneAsync(), await api.CreateOsAsync(), ownerId: await api.CreateTeamAsync(owner));

        var result = await api.GetAsync($"/api/virtual-machines?q=müller%20{owner[^32..].ToUpperInvariant()}");

        Assert.Equal([ApiClient.Id(vm)], result.GetProperty("items").EnumerateArray().Select(ApiClient.Id));
    }

    [Fact]
    public async Task Vm_can_be_deleted()
    {
        var api = Api;
        var id = ApiClient.Id(await NewVmAsync(api));

        await api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/virtual-machines/{id}");
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/virtual-machines/{id}");
    }

    [Fact]
    public async Task Missing_zone_reference_is_a_400()
    {
        var api = Api;
        var os = await api.CreateOsAsync();

        var problem = await api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/virtual-machines",
            new { name = ApiClient.Unique("vm"), zoneId = Guid.NewGuid(), environment = "Test", operatingSystemId = os });
        Assert.Contains("zone", problem.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Missing_os_reference_is_a_400()
    {
        var api = Api;
        var zone = await api.CreateZoneAsync();

        await api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/virtual-machines",
            new { name = ApiClient.Unique("vm"), zoneId = zone, environment = "Test", operatingSystemId = Guid.NewGuid() });
    }

    [Fact]
    public async Task Missing_product_reference_is_a_400()
    {
        var api = Api;
        var id = ApiClient.Id(await NewVmAsync(api));

        await api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"/api/virtual-machines/{id}/software", new { productId = Guid.NewGuid(), version = "1.0" });
    }

    [Fact]
    public async Task Unknown_vm_or_software_is_a_404()
    {
        var api = Api;
        var id = ApiClient.Id(await NewVmAsync(api));

        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Put, $"/api/virtual-machines/{Guid.NewGuid()}/name", new { name = "x" });
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Put, $"/api/virtual-machines/{id}/software/{Guid.NewGuid()}", new { version = "1" });
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Delete, $"/api/virtual-machines/{id}/software/{Guid.NewGuid()}");
    }

    [Fact]
    public async Task Duplicate_machine_name_is_a_409()
    {
        var api = Api;
        var vm = await NewVmAsync(api);
        var name = vm.GetProperty("name").GetString()!;

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/api/virtual-machines",
            new { name = name.ToUpperInvariant(), zoneId = ApiClient.Id(vm.GetProperty("zone")), environment = "Test", operatingSystemId = ApiClient.Id(vm.GetProperty("operatingSystem")) });
    }

    [Fact]
    public async Task Renaming_to_a_taken_name_is_a_409()
    {
        var api = Api;
        var first = await NewVmAsync(api);
        var second = await NewVmAsync(api);

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Put, $"/api/virtual-machines/{ApiClient.Id(second)}/name", new { name = first.GetProperty("name").GetString() });
    }

    [Fact]
    public async Task Deleting_a_zone_in_use_is_a_409_naming_the_count()
    {
        var api = Api;
        var vm = await NewVmAsync(api);

        var problem = await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Delete, $"/api/zones/{ApiClient.Id(vm.GetProperty("zone"))}");
        Assert.Contains("1 virtual machine", problem.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleting_an_os_entry_in_use_is_a_409()
    {
        var api = Api;
        var vm = await NewVmAsync(api);

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Delete, $"/api/catalog/operating-systems/{ApiClient.Id(vm.GetProperty("operatingSystem"))}");
    }

    [Fact]
    public async Task Deleting_a_product_in_use_is_a_409()
    {
        var api = Api;
        var id = ApiClient.Id(await NewVmAsync(api));
        var product = await api.CreateProductAsync();
        await api.PostAsync($"/api/virtual-machines/{id}/software", new { productId = product, version = "1.0" });

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Delete, $"/api/catalog/products/{product}");
    }

    private static async Task<JsonElement> NewVmAsync(ApiClient api) =>
        await api.RegisterVmAsync(ApiClient.Unique("vm"), await api.CreateZoneAsync(), await api.CreateOsAsync());
}

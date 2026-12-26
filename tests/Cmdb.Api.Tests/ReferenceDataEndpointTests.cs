using System.Net;

namespace Cmdb.Api.Tests;

public class ReferenceDataEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    private ApiClient Api => new(factory.CreateClient());

    [Fact]
    public async Task Zones_can_be_created_read_listed_edited_and_deleted()
    {
        var api = Api;
        var name = ApiClient.Unique("zone");
        var created = await api.PostAsync("/api/zones", new { name, description = "First" });
        var id = ApiClient.Id(created);

        Assert.Equal(name, (await api.GetAsync($"/api/zones/{id}")).GetProperty("name").GetString());
        var updated = await api.PutAsync($"/api/zones/{id}", new { name = name.ToUpperInvariant(), description = "Second" });
        Assert.Equal(("Second", name.ToUpperInvariant()), (updated.GetProperty("description").GetString(), updated.GetProperty("name").GetString()));
        Assert.Contains((await api.GetAsync("/api/zones")).EnumerateArray(), z => ApiClient.Id(z) == id);

        await api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/zones/{id}");
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/zones/{id}");
    }

    [Fact]
    public async Task Zone_list_is_sorted_by_name()
    {
        var api = Api;
        var prefix = ApiClient.Unique("sort");
        await api.CreateZoneAsync($"{prefix}-b");
        await api.CreateZoneAsync($"{prefix}-A");

        var names = (await api.GetAsync("/api/zones")).EnumerateArray().Select(z => z.GetProperty("name").GetString()!).Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).ToList();

        Assert.Equal([$"{prefix}-A", $"{prefix}-b"], names);
    }

    [Fact]
    public async Task Os_entries_can_be_created_edited_and_deleted_with_enums_as_strings()
    {
        var api = Api;
        var created = await api.PostAsync("/api/catalog/operating-systems", new
        {
            family = "Windows", vendor = "Microsoft", name = ApiClient.Unique("Windows Server"), edition = "Datacenter", majorVersion = "10", minorVersion = "0", eolDate = "2031-10-14",
        });
        var id = ApiClient.Id(created);
        Assert.Equal(("Windows", "2031-10-14"), (created.GetProperty("family").GetString(), created.GetProperty("eolDate").GetString()));
        Assert.EndsWith("Datacenter 10.0", created.GetProperty("displayName").GetString(), StringComparison.Ordinal);

        var updated = await api.PutAsync($"/api/catalog/operating-systems/{id}", new
        {
            family = "Windows", vendor = "Microsoft", name = created.GetProperty("name").GetString(), edition = "Standard", majorVersion = "10", minorVersion = "0",
        });
        Assert.Equal("Standard", updated.GetProperty("edition").GetString());

        await api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/catalog/operating-systems/{id}");
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/catalog/operating-systems/{id}");
    }

    [Fact]
    public async Task Os_list_sorts_versions_numerically()
    {
        var api = Api;
        var name = ApiClient.Unique("Linux");
        await api.CreateOsAsync(name, major: "10", minor: null);
        await api.CreateOsAsync(name, major: "9", minor: "4");

        var majors = (await api.GetAsync("/api/catalog/operating-systems")).EnumerateArray()
            .Where(o => o.GetProperty("name").GetString() == name)
            .Select(o => o.GetProperty("majorVersion").GetString())
            .ToList();

        Assert.Equal(["9", "10"], majors);
    }

    [Fact]
    public async Task Os_list_is_sorted_by_family_then_vendor_then_name()
    {
        var api = Api;
        var tag = Guid.NewGuid().ToString("N")[..8];
        await api.PostAsync("/api/catalog/operating-systems", new { family = "Linux", vendor = $"{tag} Vendor B", name = "Alpha", majorVersion = "1" });
        await api.PostAsync("/api/catalog/operating-systems", new { family = "Windows", vendor = $"{tag} Vendor 0", name = "Alpha", majorVersion = "1" });
        await api.PostAsync("/api/catalog/operating-systems", new { family = "Linux", vendor = $"{tag} Vendor A", name = "Beta", majorVersion = "1" });
        await api.PostAsync("/api/catalog/operating-systems", new { family = "Linux", vendor = $"{tag} Vendor A", name = "Alpha", majorVersion = "1" });

        var order = (await api.GetAsync("/api/catalog/operating-systems")).EnumerateArray()
            .Where(o => o.GetProperty("vendor").GetString()!.StartsWith(tag, StringComparison.Ordinal))
            .Select(o => $"{o.GetProperty("family").GetString()}/{o.GetProperty("vendor").GetString()![9..]}/{o.GetProperty("name").GetString()}")
            .ToList();

        // Families in their listed order (Windows, Linux, Unix), so Windows comes first despite its vendor.
        Assert.Equal(["Windows/Vendor 0/Alpha", "Linux/Vendor A/Alpha", "Linux/Vendor A/Beta", "Linux/Vendor B/Alpha"], order);
    }

    [Fact]
    public async Task Product_list_is_sorted_by_vendor_then_name()
    {
        var api = Api;
        var tag = Guid.NewGuid().ToString("N")[..8];
        await api.CreateProductAsync($"{tag} Zeta", vendor: "AAA");
        await api.CreateProductAsync($"{tag} Beta", vendor: "BBB");
        await api.CreateProductAsync($"{tag} Alpha", vendor: "BBB");

        var names = (await api.GetAsync("/api/catalog/products")).EnumerateArray()
            .Select(p => p.GetProperty("name").GetString()!)
            .Where(n => n.StartsWith(tag, StringComparison.Ordinal))
            .ToList();

        Assert.Equal([$"{tag} Zeta", $"{tag} Alpha", $"{tag} Beta"], names);
    }

    [Fact]
    public async Task Enum_numbers_are_rejected() =>
        await Api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/catalog/products", new { name = ApiClient.Unique("p"), type = 6 });

    [Fact]
    public async Task Products_can_be_created_filtered_by_type_edited_and_deleted()
    {
        var api = Api;
        var rancher = await api.PostAsync("/api/catalog/products", new { vendor = "SUSE", name = ApiClient.Unique("Rancher"), type = "ContainerPlatform" });
        var id = ApiClient.Id(rancher);
        await api.CreateProductAsync(type: "Middleware");

        var platforms = await api.GetAsync("/api/catalog/products?type=ContainerPlatform");
        Assert.Contains(platforms.EnumerateArray(), p => ApiClient.Id(p) == id);
        Assert.All(platforms.EnumerateArray(), p => Assert.Equal("ContainerPlatform", p.GetProperty("type").GetString()));

        var updated = await api.PutAsync($"/api/catalog/products/{id}", new { vendor = "SUSE", name = "Rancher " + id[..8], type = "ContainerPlatform" });
        Assert.StartsWith("Rancher ", updated.GetProperty("name").GetString(), StringComparison.Ordinal);

        await api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/catalog/products/{id}");
    }

    [Fact]
    public async Task Invalid_input_is_a_400_problem()
    {
        var problem = await Api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/zones", new { name = "  " });

        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Contains("required", problem.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unknown_enum_value_is_a_400() =>
        await Api.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/catalog/products", new { name = "X", type = "Spaceship" });

    [Fact]
    public async Task Unknown_ids_are_404_problems()
    {
        var api = Api;
        var missing = Guid.NewGuid();

        var problem = await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/zones/{missing}");
        Assert.Contains(missing.ToString(), problem.GetProperty("detail").GetString(), StringComparison.Ordinal);
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Put, $"/api/catalog/products/{missing}", new { name = "X", type = "Other" });
        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Delete, $"/api/catalog/operating-systems/{missing}");
    }

    [Fact]
    public async Task Duplicate_zone_name_is_a_409()
    {
        var api = Api;
        var name = ApiClient.Unique("dup");
        await api.CreateZoneAsync(name);

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/api/zones", new { name = name.ToUpperInvariant() });
    }

    [Fact]
    public async Task Duplicate_os_entry_is_a_409()
    {
        var api = Api;
        var name = ApiClient.Unique("os");
        await api.CreateOsAsync(name);

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/api/catalog/operating-systems",
            new { family = "Linux", vendor = "RED HAT", name = name.ToUpperInvariant(), edition = "server", majorVersion = "9", minorVersion = "4" });
    }

    [Fact]
    public async Task Duplicate_product_is_a_409()
    {
        var api = Api;
        var name = ApiClient.Unique("product");
        await api.CreateProductAsync(name);

        await api.ExpectAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/api/catalog/products", new { vendor = "vendor", name = name.ToUpperInvariant(), type = "Other" });
    }

    [Fact]
    public async Task Openapi_document_lists_every_route()
    {
        var document = await Api.GetAsync("/openapi/v1.json");
        var paths = document.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToHashSet();

        Assert.Superset(
            new HashSet<string>
            {
                "/api/zones", "/api/zones/{id}", "/api/zones/{id}/external-domain",
                "/api/catalog/operating-systems", "/api/catalog/operating-systems/{id}", "/api/catalog/operating-systems/{id}/usage",
                "/api/catalog/teams", "/api/catalog/teams/{id}",
                "/api/catalog/products", "/api/catalog/products/{id}", "/api/catalog/products/{id}/usage",
                "/api/virtual-machines", "/api/virtual-machines/{id}",
                "/api/virtual-machines/{id}/name", "/api/virtual-machines/{id}/environment",
                "/api/virtual-machines/{id}/operating-system", "/api/virtual-machines/{id}/details",
                "/api/virtual-machines/{id}/software", "/api/virtual-machines/{id}/software/{softwareId}",
                "/api/virtual-machines/{id}/history", "/api/virtual-machines/{id}/impact",
                "/api/applications", "/api/applications/{id}", "/api/applications/{id}/name", "/api/applications/{id}/details",
                "/api/applications/{id}/dependencies", "/api/applications/{id}/dependencies/{dependsOnId}",
                "/api/applications/{id}/review", "/api/applications/{id}/copies", "/api/applications/{id}/impact", "/api/applications/{id}/history",
                "/api/applications/{id}/components", "/api/applications/{id}/components/{componentId}",
                "/api/applications/{id}/components/{componentId}/placements", "/api/applications/{id}/components/{componentId}/placements/{placementId}",
                "/api/applications/{id}/components/{componentId}/endpoints", "/api/applications/{id}/components/{componentId}/endpoints/{endpointId}",
                "/api/session", "/api/audit", "/api/users",
            },
            paths);
    }
}

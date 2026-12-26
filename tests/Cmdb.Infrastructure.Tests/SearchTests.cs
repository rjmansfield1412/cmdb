using Cmdb.Application.Catalog;
using Cmdb.Application.Search;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Tests;

/// <summary>The EF Core search port and vocabulary against in-memory SQLite with a small, fixed inventory.</summary>
public sealed class SearchTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();
    private readonly AvailabilityZone _uk = AvailabilityZone.Create(AvailabilityZoneName.Create("UK South"), null);
    private readonly AvailabilityZone _us = AvailabilityZone.Create(AvailabilityZoneName.Create("US East"), null);
    private readonly OsCatalogEntry _windows = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Windows, "Microsoft", "Windows Server 2022", "Datacenter", "10", "0", null));
    private readonly OsCatalogEntry _rhel = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Linux, "Red Hat", "Red Hat Enterprise Linux", "Server", "9", "4", null));
    private readonly ProductCatalogEntry _iis = ProductCatalogEntry.Create(new ProductDetails("Microsoft", "IIS", ProductType.Middleware));
    private readonly ProductCatalogEntry _redis = ProductCatalogEntry.Create(new ProductDetails("Redis Ltd", "Redis", ProductType.Database));
    private readonly ProductCatalogEntry _elastic = ProductCatalogEntry.Create(new ProductDetails("Elastic", "Elasticsearch", ProductType.Database));
    private readonly ProductCatalogEntry _rancher = ProductCatalogEntry.Create(new ProductDetails("SUSE", "Rancher", ProductType.ContainerPlatform));

    private readonly Team _platform = Team.Create(TeamName.Create("Platform team"), null);
    private readonly Team _cache = Team.Create(TeamName.Create("cache team"), null);
    private readonly Team _search = Team.Create(TeamName.Create("Search team"), null);

    public SearchTests()
    {
        using var db = _database.NewContext();
        db.AddRange(_platform, _cache, _search, Team.Create(TeamName.Create("Idle team"), null));
        db.AddRange(_uk, _us, _windows, _rhel, _iis, _redis, _elastic, _rancher);
        db.AddRange(
            Vm("web-01", _uk, DeploymentEnvironment.Production, _windows, "20348.2849", _platform, "Public web server", (_iis, "10.0")),
            Vm("redis-01", _us, DeploymentEnvironment.Production, _rhel, "5.14.0-427.el9", _cache, null, (_redis, "7.2.4")),
            Vm("es-01", _us, DeploymentEnvironment.Test, _rhel, null, _search, "Log search", (_elastic, "8.15.0")),
            Vm("k8s-node-01", _uk, DeploymentEnvironment.Development, _rhel, null, null, null, (_rancher, "2.9.3"), (_redis, "7.0")));
        db.SaveChanges();
    }

    public void Dispose() => _database.Dispose();

    private static VirtualMachine Vm(
        string name, AvailabilityZone zone, DeploymentEnvironment environment, OsCatalogEntry os, string? build, Team? owner, string? description,
        params (ProductCatalogEntry Product, string Version)[] software)
    {
        var vm = VirtualMachine.Register(MachineName.Create(name), zone.Id, environment, os.Id, build, owner?.Id, description);
        foreach (var (product, version) in software)
        {
            vm.InstallSoftware(new SoftwareInstallation(product.Id, SoftwareVersion.Create(version), null));
        }

        return vm;
    }

    private static VirtualMachineSearchCriteria Criteria(
        string[][]? terms = null,
        AvailabilityZoneId[]? zones = null,
        DeploymentEnvironment[]? environments = null,
        TeamId[]? owners = null,
        OsCatalogEntryId[]? os = null,
        ProductCatalogEntryId[]? products = null,
        ProductType[]? productTypes = null,
        ProductCatalogEntryId[]? versionsOf = null,
        VmSortField sort = VmSortField.Name,
        bool descending = false,
        int page = 1,
        int pageSize = 50) =>
        new(terms ?? [], zones ?? [], environments ?? [], owners ?? [], os ?? [], products ?? [], productTypes ?? [], versionsOf ?? [], sort, descending, page, pageSize);

    private async Task<string[]> NamesAsync(VirtualMachineSearchCriteria criteria)
    {
        await using var db = _database.NewContext();
        var page = await new EfVirtualMachineSearch(db).SearchAsync(criteria);
        return page.Items.Select(i => i.Name).ToArray();
    }

    private Task<string[]> FindAsync(params string[] terms) => NamesAsync(Criteria(terms: terms.Select(t => new[] { t }).ToArray()));

    [Fact]
    public async Task No_criteria_returns_everything_sorted_by_name() =>
        Assert.Equal(["es-01", "k8s-node-01", "redis-01", "web-01"], await NamesAsync(Criteria()));

    [Theory]
    [InlineData("WEB-0", "web-01")]
    [InlineData("PLATFORM", "web-01")]
    [InlineData("LOG SEARCH", "es-01")]
    [InlineData("WINDOWS SERVER", "web-01")]
    [InlineData("DATACENTER", "web-01")]
    [InlineData("20348", "web-01")]
    [InlineData("ELASTIC", "es-01")]
    [InlineData("SUSE", "k8s-node-01")]
    [InlineData("8.15", "es-01")]
    public async Task A_term_matches_each_searchable_field(string term, string expected) =>
        Assert.Equal([expected], await FindAsync(term));

    [Theory]
    [InlineData("9.4")]
    [InlineData("9.")]
    public async Task An_os_version_matches_as_it_is_shown(string term) =>
        Assert.Equal(["es-01", "k8s-node-01", "redis-01"], await FindAsync("ENTERPRISE", "LINUX", term));

    [Theory]
    [InlineData("41", "fedora-01")]
    [InlineData("R2.SP1", "legacy-01")]
    [InlineData("41.", null)]
    public async Task An_os_version_may_lack_a_minor_part_or_contain_letters(string term, string? expected)
    {
        var fedora = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Linux, "Fedora Project", "Fedora", null, "41", null, null));
        var legacy = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Windows, "Microsoft", "Windows Server 2008", null, "r2", "sp1", null));
        await AddVmAsync(Vm("fedora-01", _uk, DeploymentEnvironment.Test, fedora, null, null, null), fedora);
        await AddVmAsync(Vm("legacy-01", _uk, DeploymentEnvironment.Test, legacy, null, null, null), legacy);

        Assert.Equal(expected is null ? [] : [expected], await FindAsync(term));
    }

    [Fact]
    public async Task A_term_can_match_several_vms() =>
        Assert.Equal(["k8s-node-01", "redis-01"], await FindAsync("REDIS"));

    [Fact]
    public async Task Matching_ignores_case_of_stored_values() =>
        Assert.Equal(["es-01"], await FindAsync("SEARCH TEAM"));

    [Fact]
    public async Task Every_term_must_match() =>
        Assert.Equal(["redis-01"], await FindAsync("REDIS", "CACHE"));

    [Fact]
    public async Task Any_alternative_of_a_term_may_match() =>
        Assert.Equal(["es-01", "web-01"], await NamesAsync(Criteria(terms: [["IIS", "ELASTICSEARCH"]])));

    [Fact]
    public async Task Filter_by_zone() =>
        Assert.Equal(["k8s-node-01", "web-01"], await NamesAsync(Criteria(zones: [_uk.Id])));

    [Fact]
    public async Task Filter_by_environment_any_of() =>
        Assert.Equal(["es-01", "k8s-node-01"], await NamesAsync(Criteria(environments: [DeploymentEnvironment.Test, DeploymentEnvironment.Development])));

    [Fact]
    public async Task Filter_by_operating_system() =>
        Assert.Equal(["web-01"], await NamesAsync(Criteria(os: [_windows.Id])));

    [Fact]
    public async Task Filter_by_installed_product() =>
        Assert.Equal(["k8s-node-01", "redis-01"], await NamesAsync(Criteria(products: [_redis.Id])));

    [Fact]
    public async Task Filter_by_product_type_finds_container_platforms() =>
        Assert.Equal(["k8s-node-01"], await NamesAsync(Criteria(productTypes: [ProductType.ContainerPlatform])));

    [Fact]
    public async Task Filter_by_owner_and_rows_carry_the_team()
    {
        Assert.Equal(["es-01", "web-01"], await NamesAsync(Criteria(owners: [_platform.Id, _search.Id])));

        await using var db = _database.NewContext();
        var rows = (await new EfVirtualMachineSearch(db).SearchAsync(Criteria())).Items;
        Assert.Equal(new TeamReferenceDto(_platform.Id.Value, "Platform team"), rows.Single(r => r.Name == "web-01").Owner);
        Assert.Null(rows.Single(r => r.Name == "k8s-node-01").Owner);
    }

    [Fact]
    public async Task Only_teams_that_own_a_vm_are_in_the_vocabulary()
    {
        await using var db = _database.NewContext();
        var values = await new EfSearchVocabulary(db).GetValuesAsync();
        Assert.Contains("Platform team", values);
        Assert.DoesNotContain("Idle team", values);
    }

    [Fact]
    public async Task Filters_and_terms_combine() =>
        Assert.Equal(["redis-01"], await NamesAsync(Criteria(terms: [["REDIS"]], zones: [_us.Id], environments: [DeploymentEnvironment.Production])));

    [Theory]
    [InlineData(VmSortField.Name, true, new[] { "web-01", "redis-01", "k8s-node-01", "es-01" })]
    [InlineData(VmSortField.Zone, false, new[] { "k8s-node-01", "web-01", "es-01", "redis-01" })]
    [InlineData(VmSortField.Environment, false, new[] { "redis-01", "web-01", "es-01", "k8s-node-01" })]
    [InlineData(VmSortField.OperatingSystem, false, new[] { "es-01", "k8s-node-01", "redis-01", "web-01" })]
    [InlineData(VmSortField.Owner, false, new[] { "k8s-node-01", "redis-01", "web-01", "es-01" })]
    public async Task Sorts_with_name_as_tie_breaker(VmSortField sort, bool descending, string[] expected) =>
        Assert.Equal(expected, await NamesAsync(Criteria(sort: sort, descending: descending)));

    [Fact]
    public async Task Pages_carry_the_total_count()
    {
        await using var db = _database.NewContext();
        var page = await new EfVirtualMachineSearch(db).SearchAsync(Criteria(page: 2, pageSize: 3));

        Assert.Equal(4, page.TotalCount);
        Assert.Equal(["web-01"], page.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task Rows_carry_display_names_and_software_count()
    {
        await using var db = _database.NewContext();
        var row = Assert.Single((await new EfVirtualMachineSearch(db).SearchAsync(Criteria(terms: [["K8S"]]))).Items);

        Assert.Equal(("UK South", "Red Hat Enterprise Linux Server 9.4", DeploymentEnvironment.Development, 2), (row.ZoneName, row.OperatingSystem, row.Environment, row.SoftwareCount));
        Assert.Equal((_uk.Id.Value, _rhel.Id.Value), (row.ZoneId, row.OperatingSystemId));
    }

    [Fact]
    public async Task Vocabulary_holds_every_searchable_value()
    {
        await using var db = _database.NewContext();
        var values = await new EfSearchVocabulary(db).GetValuesAsync();

        Assert.Superset(
            new HashSet<string> { "web-01", "Platform team", "Public web server", "20348.2849", "Microsoft", "Windows Server 2022", "Datacenter", "9.4", "Redis Ltd", "Elasticsearch", "8.15.0", "SUSE" },
            values.ToHashSet());
    }

    [Fact]
    public async Task Misspelt_term_resolved_against_the_vocabulary_finds_the_vm()
    {
        await using var db = _database.NewContext();
        var service = new VirtualMachineSearchService(new EfVirtualMachineSearch(db), new EfSearchVocabulary(db));

        var result = await service.SearchAsync(new VirtualMachineSearchQuery(Q: "elastcsearch"));

        Assert.Equal(["es-01"], result.Items.Select(i => i.Name));
        Assert.Equal("elastcsearch", Assert.Single(result.Corrections).Term);
    }

    private async Task AddVmAsync(VirtualMachine vm, params object[] reference)
    {
        await using var db = _database.NewContext();
        db.AddRange(reference);
        db.Add(vm);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Matching_ignores_case_of_accented_letters()
    {
        var jose = Team.Create(TeamName.Create("José Müller"), null);
        await using (var db = _database.NewContext())
        {
            db.Add(jose);
            await db.SaveChangesAsync();
        }

        await AddVmAsync(Vm("hr-01", _uk, DeploymentEnvironment.Production, _windows, null, jose, "Gehälter und Lohn", (_iis, "10.0")));

        Assert.Equal(["hr-01"], await FindAsync("MÜLLER"));
        Assert.Equal(["hr-01"], await FindAsync("GEHÄLTER"));
    }

    [Fact]
    public async Task A_term_can_match_the_os_vendor_alone()
    {
        var ubuntu = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Linux, "Canonical", "Ubuntu", null, "24", "04", null));
        await AddVmAsync(Vm("app-01", _uk, DeploymentEnvironment.Test, ubuntu, null, null, null), ubuntu);

        Assert.Equal(["app-01"], await FindAsync("CANONICAL"));
    }

    [Fact]
    public async Task Sorting_by_os_uses_edition_and_version_after_the_name()
    {
        var rhel8 = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Linux, "Red Hat", "Red Hat Enterprise Linux", "Server", "8", "10", null));
        var rhel10 = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Linux, "Red Hat", "Red Hat Enterprise Linux", "Server", "10", "0", null));
        await AddVmAsync(Vm("zz-01", _uk, DeploymentEnvironment.Test, rhel8, null, null, null), rhel8);
        await AddVmAsync(Vm("aa-01", _uk, DeploymentEnvironment.Test, rhel10, null, null, null), rhel10);

        // 8.10, then 9.4, then 10.0: versions compare as numbers, not text.
        Assert.Equal(["zz-01", "es-01", "k8s-node-01", "redis-01", "aa-01", "web-01"], await NamesAsync(Criteria(sort: VmSortField.OperatingSystem)));
    }

    [Fact]
    public async Task Rows_carry_every_installed_version_of_each_requested_product()
    {
        await using var db = _database.NewContext();
        var page = await new EfVirtualMachineSearch(db).SearchAsync(Criteria(versionsOf: [_redis.Id, _rancher.Id]));
        var byName = page.Items.ToDictionary(i => i.Name);

        Assert.Equal(["7.2.4"], byName["redis-01"].ProductVersions[_redis.Id.Value]);
        Assert.Empty(byName["redis-01"].ProductVersions[_rancher.Id.Value]);
        Assert.Equal(["7.0"], byName["k8s-node-01"].ProductVersions[_redis.Id.Value]);
        Assert.Equal(["2.9.3"], byName["k8s-node-01"].ProductVersions[_rancher.Id.Value]);
        Assert.Empty(byName["web-01"].ProductVersions[_redis.Id.Value]);
    }

    [Fact]
    public async Task Several_versions_of_one_product_share_a_cell()
    {
        await using (var db = _database.NewContext())
        {
            var vm = (await db.VirtualMachines.Include(v => v.InstalledSoftware).SingleAsync(v => v.Name == MachineName.Create("redis-01")));
            vm.InstallSoftware(new SoftwareInstallation(_redis.Id, SoftwareVersion.Create("6.2"), null));
            await db.SaveChangesAsync();
        }

        await using var read = _database.NewContext();
        var row = (await new EfVirtualMachineSearch(read).SearchAsync(Criteria(terms: [["REDIS-01"]], versionsOf: [_redis.Id]))).Items.Single();

        Assert.Equal(["6.2", "7.2.4"], row.ProductVersions[_redis.Id.Value]);
    }

    [Fact]
    public async Task Rows_carry_no_versions_when_none_are_requested()
    {
        await using var db = _database.NewContext();
        var page = await new EfVirtualMachineSearch(db).SearchAsync(Criteria());

        Assert.All(page.Items, row => Assert.Empty(row.ProductVersions));
    }
}

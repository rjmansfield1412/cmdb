using Cmdb.Application.Catalog;
using Cmdb.Application.Search;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence;
using Cmdb.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cmdb.Infrastructure.Tests;

/// <summary>
/// Searching applications, and finding VMs through them. DTA runs in EU and US West; in EU its web component has a
/// Production VM and a Test VM, each behind its own URL.
/// </summary>
public sealed class ApplicationSearchTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();
    private readonly AvailabilityZone _eu = AvailabilityZone.Create(AvailabilityZoneName.Create("EU"), null);
    private readonly AvailabilityZone _us = AvailabilityZone.Create(AvailabilityZoneName.Create("US West"), null);

    private readonly Team _jose = Team.Create(TeamName.Create("José Müller"), null);
    private readonly Team _platform = Team.Create(TeamName.Create("Platform"), null);

    public ApplicationSearchTests()
    {
        var os = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Linux, "Red Hat", "RHEL", null, "9", null, null));
        var redis = ProductCatalogEntry.Create(new ProductDetails("Redis Ltd", "Redis", ProductType.Database));
        VirtualMachine Vm(string name, AvailabilityZone zone, DeploymentEnvironment environment) =>
            VirtualMachine.Register(MachineName.Create(name), zone.Id, environment, os.Id, null, null, null);
        var (prod, test, usVm, idle) = (
            Vm("eu-prod", _eu, DeploymentEnvironment.Production), Vm("eu-test", _eu, DeploymentEnvironment.Test),
            Vm("us-prod", _us, DeploymentEnvironment.Production), Vm("idle", _eu, DeploymentEnvironment.Production));

        BusinessApplication App(string name, AvailabilityZone zone, Team? owner = null, string? description = null) =>
            BusinessApplication.Create(ApplicationName.Create(name), zone.Id, owner?.Id, description);
        var elastic = App("Elastic", _eu, _platform, "Shared search");
        var dta = App("DTA", _eu, _jose);
        var web = dta.AddComponent("Front end", ComponentType.Web, redis.Id);
        dta.PlaceComponent(web, prod.Id, null);
        dta.PlaceComponent(web, test.Id, null);
        dta.AddEndpoint(web, new EndpointDetails(EndpointUrl.Create("https://dta.eu.example.com"), Exposure.External, DeploymentEnvironment.Production, null));
        dta.AddEndpoint(web, new EndpointDetails(EndpointUrl.Create("https://test-dta.eu.example.com"), Exposure.External, DeploymentEnvironment.Test, null));
        dta.NeedReviewForTest();
        var usDta = App("DTA", _us);
        usDta.PlaceComponent(usDta.AddComponent("Gehälter", ComponentType.Web, null), usVm.Id, null);

        using var db = _database.NewContext();
        db.AddRange(_jose, _platform, _eu, _us, os, redis, prod, test, usVm, idle, elastic, dta, usDta);
        db.SaveChanges();
    }

    public void Dispose() => _database.Dispose();

    private async Task<string[]> AppsAsync(ApplicationSearchQuery query)
    {
        await using var db = _database.NewContext();
        var result = await new ApplicationSearchService(new EfApplicationSearch(db), new EfSearchVocabulary(db)).SearchAsync(query);
        return result.Items.Select(i => $"{i.Name} ({i.ZoneName})").ToArray();
    }

    private async Task<VirtualMachineSearchResult> VmsAsync(string q)
    {
        await using var db = _database.NewContext();
        return await new VirtualMachineSearchService(new EfVirtualMachineSearch(db), new EfSearchVocabulary(db)).SearchAsync(new VirtualMachineSearchQuery(Q: q));
    }

    [Theory]
    [InlineData("dta", "DTA (EU)", "DTA (US West)")]
    [InlineData("müller", "DTA (EU)")]
    [InlineData("shared", "Elastic (EU)")]
    [InlineData("GEHÄLTER", "DTA (US West)")]
    [InlineData("redis ltd", "DTA (EU)")]
    [InlineData("https://DTA.eu.example.com/", "DTA (EU)")]
    [InlineData("elastik", "Elastic (EU)")]
    [InlineData("dta platform")]
    [InlineData("eu-prod")]
    public async Task Search_matches_every_application_field(string q, params string[] expected) =>
        Assert.Equal(expected, await AppsAsync(new ApplicationSearchQuery(Q: q)));

    [Fact]
    public async Task Filters_sorting_and_paging()
    {
        Assert.Equal(["DTA (EU)", "DTA (US West)", "Elastic (EU)"], await AppsAsync(new ApplicationSearchQuery()));
        Assert.Equal(["DTA (US West)"], await AppsAsync(new ApplicationSearchQuery(Zones: [_us.Id.Value])));
        Assert.Equal(["DTA (EU)"], await AppsAsync(new ApplicationSearchQuery(Environments: [DeploymentEnvironment.Test])));
        Assert.Equal(["DTA (EU)", "DTA (US West)"], await AppsAsync(new ApplicationSearchQuery(Environments: [DeploymentEnvironment.Production])));
        Assert.Equal(["Elastic (EU)"], await AppsAsync(new ApplicationSearchQuery(Owners: [_platform.Id.Value])));
        Assert.Equal(["DTA (EU)"], await AppsAsync(new ApplicationSearchQuery(NeedsReview: true)));
        Assert.Equal(["DTA (US West)", "Elastic (EU)"], await AppsAsync(new ApplicationSearchQuery(NeedsReview: false)));
        Assert.Equal(["DTA (EU)", "Elastic (EU)", "DTA (US West)"], await AppsAsync(new ApplicationSearchQuery(Sort: ApplicationSortField.Zone)));
        Assert.Equal(["Elastic (EU)", "DTA (EU)", "DTA (US West)"], await AppsAsync(new ApplicationSearchQuery(Sort: ApplicationSortField.Owner, Descending: true)));
        Assert.Equal(["Elastic (EU)"], await AppsAsync(new ApplicationSearchQuery(Page: 2, PageSize: 2)));
    }

    [Fact]
    public async Task Rows_carry_what_a_list_shows()
    {
        await using var db = _database.NewContext();
        var row = (await new EfApplicationSearch(db).SearchAsync(new ApplicationSearchCriteria([["MÜLLER"]], [], [], [], null, ApplicationSortField.Name, false, 1, 50))).Items.Single();

        Assert.Equal(("DTA", "EU", new TeamReferenceDto(_jose.Id.Value, "José Müller"), 1, true), (row.Name, row.ZoneName, row.Owner, row.ComponentCount, row.NeedsReview));
    }

    [Theory]
    [InlineData("dta", "eu-prod", "eu-test", "us-prod")]
    [InlineData("https://dta.eu.example.com", "eu-prod")]
    [InlineData("test-dta.eu", "eu-test")]
    [InlineData("https://dta.eu.example.com/?from=mail", "eu-prod")]
    public async Task Vms_are_found_by_application_name_and_by_url_in_its_environment(string q, params string[] expected) =>
        Assert.Equal(expected, (await VmsAsync(q)).Items.Select(v => v.Name));

    [Fact]
    public async Task Applications_with_no_vm_behind_them_do_not_stop_a_vm_search_from_correcting_typos()
    {
        var idle = BusinessApplication.Create(ApplicationName.Create("Unplaced"), _us.Id, null, null);
        idle.AddEndpoint(idle.AddComponent("Web", ComponentType.Web, null), new EndpointDetails(EndpointUrl.Create("https://unplaced.test"), Exposure.Internal, DeploymentEnvironment.Test, null));
        await using var db = _database.NewContext();
        db.Add(idle);
        await db.SaveChangesAsync();

        var vocabulary = new EfSearchVocabulary(db);
        Assert.DoesNotContain(await vocabulary.GetValuesAsync(), v => v.Contains("unplaced", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Unplaced", await vocabulary.GetApplicationValuesAsync());
    }

    [Fact]
    public async Task Vm_rows_list_their_applications()
    {
        Assert.Equal(["DTA"], (await VmsAsync("eu-prod")).Items.Single().Applications.Select(a => a.Name));
        Assert.Empty((await VmsAsync("idle")).Items.Single().Applications);
    }

    [Fact]
    public async Task Upgrading_an_existing_database_keeps_its_vms_and_zones()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        Persistence.Sqlite.SqliteFunctions.Register(connection);
        Persistence.Sqlite.SqliteCmdbDbContext Open() => new(new DbContextOptionsBuilder<Persistence.Sqlite.SqliteCmdbDbContext>().UseSqlite(connection).Options);
        var (zone, os, vm) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var db = Open())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261221204751_UsersAuditAndProductNames");
            await db.Database.ExecuteSqlAsync($"INSERT INTO AvailabilityZones (Id, Name, NormalizedName) VALUES ({zone}, 'EU', 'EU')");
            await db.Database.ExecuteSqlAsync($"INSERT INTO OsCatalog (Id, Family, Vendor, Name, MajorVersion, NormalizedKey) VALUES ({os}, 'Linux', 'Red Hat', 'RHEL', '9', 'K')");
            await db.Database.ExecuteSqlAsync($"INSERT INTO VirtualMachines (Id, Name, NormalizedName, AvailabilityZoneId, Environment, OperatingSystemId) VALUES ({vm}, 'vm-1', 'VM-1', {zone}, 'Test', {os})");
            await db.Database.MigrateAsync();
        }

        await using var read = Open();
        Assert.Equal((new VirtualMachineId(vm), new AvailabilityZoneId(zone)), await read.VirtualMachines.Select(v => ValueTuple.Create(v.Id, v.AvailabilityZoneId)).SingleAsync());
        Assert.Null((await read.AvailabilityZones.SingleAsync()).ExternalDomain);
    }
}

internal static class ReviewSample
{
    /// <summary>Gives the application a review reason.</summary>
    public static void NeedReviewForTest(this BusinessApplication application)
    {
        var gone = BusinessApplicationId.New();
        application.DependOn(gone);
        application.LoseDependency(gone, ApplicationName.Create("Gone"), new ChangeStamp(DateTimeOffset.UnixEpoch, "Rob"));
    }
}

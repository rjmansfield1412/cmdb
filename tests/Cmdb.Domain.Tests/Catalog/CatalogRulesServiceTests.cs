using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using static Cmdb.Domain.Tests.TestData;

namespace Cmdb.Domain.Tests.Catalog;

public class CatalogRulesServiceTests
{
    private readonly FakeRepositories _db = new();

    private CatalogRulesService Rules => new(_db, _db, _db);

    [Fact]
    public async Task Duplicate_os_entry_is_a_conflict_ignoring_case()
    {
        var os = OsCatalogEntry.Create(Windows2022());
        _db.Os.Add(os);

        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureOsEntryIsUniqueAsync(Windows2022() with { Name = "WINDOWS SERVER 2022" }, null));
        await Rules.EnsureOsEntryIsUniqueAsync(Windows2022(), os.Id);
        await Rules.EnsureOsEntryIsUniqueAsync(Windows2022("Standard"), null);
    }

    [Fact]
    public async Task Duplicate_team_is_a_conflict_ignoring_case()
    {
        var team = Team.Create(TeamName.Create("Payments"), null);
        _db.Teams.Add(team);

        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureTeamNameIsAvailableAsync(TeamName.Create("PAYMENTS"), null));
        await Rules.EnsureTeamNameIsAvailableAsync(TeamName.Create("PAYMENTS"), team.Id);
        await Rules.EnsureTeamNameIsAvailableAsync(TeamName.Create("Payments team"), null);
    }

    [Fact]
    public async Task Duplicate_product_is_a_conflict_ignoring_case()
    {
        var iis = ProductCatalogEntry.Create(Iis());
        _db.Products.Add(iis);

        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureProductIsUniqueAsync(new ProductDetails("microsoft", "iis", ProductType.Middleware), null));
        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureProductIsUniqueAsync(new ProductDetails("Another vendor", "IIS", ProductType.Middleware), null));
        await Rules.EnsureProductIsUniqueAsync(Iis(), iis.Id);
        await Rules.EnsureProductIsUniqueAsync(new ProductDetails("SUSE", "Rancher", ProductType.ContainerPlatform), null);
    }
}

using Cmdb.Application.Audit;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Identity;
using Cmdb.Infrastructure.Persistence.Repositories;
using Cmdb.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Tests;

public sealed class IdentityAndAuditTests : IDisposable
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Day2 = new(2026, 12, 21, 23, 30, 0, TimeSpan.Zero);

    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private async Task<User> SaveUserAsync(string name)
    {
        await using var db = _database.NewContext();
        var user = User.Create(Username.Create(name));
        new UserRepository(db).Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<AuditEntry> SaveEntryAsync(
        User user, AuditAction action, AuditItemType type, DateTimeOffset at, Guid? vmId = null, string name = "item", Guid? itemId = null)
    {
        await using var db = _database.NewContext();
        var entry = AuditEntry.Record(at, user.Id, isVerified: false, action, type, itemId ?? Guid.NewGuid(), name, vmId, $"{action} {name}");
        new AuditLogRepository(db).Add(entry);
        await db.SaveChangesAsync();
        return entry;
    }

    private async Task<IReadOnlyList<AuditEntryDto>> QueryAsync(
        UserId[]? users = null, AuditAction[]? actions = null, AuditItemType[]? types = null, DateOnly? from = null, DateOnly? to = null,
        Guid? vmId = null, Guid? itemId = null, AuditAction[]? excluded = null, int page = 1, int pageSize = 50)
    {
        await using var db = _database.NewContext();
        var result = await new EfAuditLogQuery(db).QueryAsync(new AuditLogCriteria(users ?? [], actions ?? [], types ?? [], from, to, vmId, itemId, excluded ?? [], page, pageSize));
        return result.Items;
    }

    [Fact]
    public async Task User_round_trips_and_is_found_by_username_ignoring_case_and_accents()
    {
        var saved = await SaveUserAsync("José");

        await using var db = _database.NewContext();
        var repository = new UserRepository(db);
        var byId = await repository.GetByIdAsync(saved.Id);
        var byName = await repository.GetByUsernameAsync(Username.Create("JOSÉ"));

        Assert.Equal(("José", "José"), (byId!.Username.Value, byId.DisplayName));
        Assert.Equal(saved.Id, byName!.Id);
    }

    [Fact]
    public async Task Database_rejects_a_second_user_with_the_same_name_in_another_case()
    {
        await SaveUserAsync("josé");

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveUserAsync("JOSÉ"));
    }

    private async Task<User> SaveProviderUserAsync(string subject, string username, string issuer = "https://login.example.com")
    {
        await using var db = _database.NewContext();
        var user = User.CreateFromProvider(ExternalIdentity.Create(issuer, subject), username, null);
        new UserRepository(db).Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task Single_sign_on_user_round_trips_and_is_found_only_by_its_exact_identity()
    {
        var saved = await SaveProviderUserAsync("abC", "rob");

        await using var db = _database.NewContext();
        var repository = new UserRepository(db);

        Assert.Equal(saved.Id, (await repository.GetByExternalIdentityAsync(ExternalIdentity.Create("https://login.example.com", "abC")))!.Id);
        Assert.Null(await repository.GetByExternalIdentityAsync(ExternalIdentity.Create("https://login.example.com", "abc")));
        Assert.Null(await repository.GetByExternalIdentityAsync(ExternalIdentity.Create("https://other.example.com", "abC")));
        Assert.Null(await repository.GetByUsernameAsync(Username.Create("rob")));
        Assert.True((await repository.GetByIdAsync(saved.Id))!.IsVerified);
    }

    [Fact]
    public async Task New_names_from_the_provider_are_saved_even_when_only_the_case_changes()
    {
        var saved = await SaveProviderUserAsync("1", "rob");
        await using (var db = _database.NewContext())
        {
            (await new UserRepository(db).GetByIdAsync(saved.Id))!.UpdateFromProvider("ROB", "Rob M");
            await db.SaveChangesAsync();
        }

        await using var read = _database.NewContext();
        var user = (await new UserRepository(read).GetByIdAsync(saved.Id))!;
        Assert.Equal(("ROB", "Rob M", saved.ExternalIdentity), (user.Username.Value, user.DisplayName, user.ExternalIdentity));
    }

    [Fact]
    public async Task Database_rejects_a_second_user_with_the_same_external_identity()
    {
        await SaveProviderUserAsync("1", "rob");

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveProviderUserAsync("1", "someone-else"));
    }

    [Fact]
    public async Task Single_sign_on_users_may_share_a_username_with_each_other_and_with_a_username_only_user()
    {
        await SaveUserAsync("rob");
        await SaveProviderUserAsync("1", "rob");
        await SaveProviderUserAsync("2", "ROB");
        await SaveProviderUserAsync("1", "rob", "https://other.example.com");

        await using var db = _database.NewContext();
        Assert.Equal(4, await db.Users.CountAsync());
        Assert.False((await new UserRepository(db).GetByUsernameAsync(Username.Create("Rob")))!.IsVerified);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Audit_entry_keeps_whether_the_sign_in_was_verified(bool verified)
    {
        var rob = await SaveUserAsync("rob");
        await using (var db = _database.NewContext())
        {
            db.Add(AuditEntry.Record(Day1, rob.Id, verified, AuditAction.Created, AuditItemType.Team, Guid.NewGuid(), "x", null, "x"));
            await db.SaveChangesAsync();
        }

        Assert.Equal(verified, Assert.Single(await QueryAsync()).IsVerified);
    }

    [Fact]
    public async Task Database_rejects_two_products_with_the_same_name_from_different_vendors()
    {
        await using (var db = _database.NewContext())
        {
            db.Add(ProductCatalogEntry.Create(new ProductDetails("Redis Ltd", "Redis", ProductType.Database)));
            await db.SaveChangesAsync();
        }

        await using var second = _database.NewContext();
        second.Add(ProductCatalogEntry.Create(new ProductDetails("Someone else", "REDIS", ProductType.Database)));
        await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task Audit_entry_round_trips_with_the_users_display_name()
    {
        var rob = await SaveUserAsync("rob");
        var vmId = Guid.NewGuid();
        var saved = await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.VirtualMachine, Day1, vmId, "web-01", vmId);

        var entry = Assert.Single(await QueryAsync());

        Assert.Equal((saved.Id.Value, Day1, rob.Id.Value, "rob"), (entry.Id, entry.At, entry.UserId, entry.UserDisplayName));
        Assert.Equal((AuditAction.Created, AuditItemType.VirtualMachine, vmId, "web-01", (Guid?)vmId, "Created web-01"),
            (entry.Action, entry.ItemType, entry.ItemId, entry.ItemName, entry.VirtualMachineId, entry.Summary));
    }

    [Fact]
    public async Task Newest_entries_come_first_and_pages_carry_the_total()
    {
        var rob = await SaveUserAsync("rob");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.AvailabilityZone, Day1, name: "old");
        await SaveEntryAsync(rob, AuditAction.Updated, AuditItemType.AvailabilityZone, Day2, name: "new");
        await SaveEntryAsync(rob, AuditAction.Deleted, AuditItemType.AvailabilityZone, Day1.AddHours(1), name: "middle");

        Assert.Equal(["new", "middle", "old"], (await QueryAsync()).Select(e => e.ItemName));

        await using var db = _database.NewContext();
        var page = await new EfAuditLogQuery(db).QueryAsync(new AuditLogCriteria([], [], [], null, null, null, null, [], 2, 2));
        Assert.Equal((3, "old"), (page.TotalCount, Assert.Single(page.Items).ItemName));
    }

    [Fact]
    public async Task Filter_by_user()
    {
        var rob = await SaveUserAsync("rob");
        var ann = await SaveUserAsync("ann");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.AvailabilityZone, Day1, name: "by rob");
        await SaveEntryAsync(ann, AuditAction.Created, AuditItemType.AvailabilityZone, Day1, name: "by ann");

        Assert.Equal(["by ann"], (await QueryAsync(users: [ann.Id])).Select(e => e.ItemName));
    }

    [Fact]
    public async Task Filter_by_action()
    {
        var rob = await SaveUserAsync("rob");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.AvailabilityZone, Day1, name: "created");
        await SaveEntryAsync(rob, AuditAction.Deleted, AuditItemType.AvailabilityZone, Day1, name: "deleted");

        Assert.Equal(["deleted"], (await QueryAsync(actions: [AuditAction.Deleted])).Select(e => e.ItemName));
    }

    [Fact]
    public async Task Filter_by_item_type()
    {
        var rob = await SaveUserAsync("rob");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.AvailabilityZone, Day1, name: "zone");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.ProductCatalogEntry, Day1, name: "product");

        Assert.Equal(["product"], (await QueryAsync(types: [AuditItemType.ProductCatalogEntry])).Select(e => e.ItemName));
    }

    [Fact]
    public async Task Filter_by_inclusive_date_range()
    {
        var rob = await SaveUserAsync("rob");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.AvailabilityZone, Day1, name: "day 1");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.AvailabilityZone, Day2, name: "day 2 late");

        Assert.Equal(["day 2 late"], (await QueryAsync(from: DateOnly.FromDateTime(Day2.UtcDateTime))).Select(e => e.ItemName));
        Assert.Equal(["day 1"], (await QueryAsync(to: DateOnly.FromDateTime(Day1.UtcDateTime))).Select(e => e.ItemName));
        Assert.Equal(2, (await QueryAsync(from: DateOnly.FromDateTime(Day1.UtcDateTime), to: DateOnly.FromDateTime(Day2.UtcDateTime))).Count);
    }

    [Fact]
    public async Task Filters_combine()
    {
        var rob = await SaveUserAsync("rob");
        var ann = await SaveUserAsync("ann");
        await SaveEntryAsync(rob, AuditAction.Deleted, AuditItemType.VirtualMachine, Day2, name: "match");
        await SaveEntryAsync(ann, AuditAction.Deleted, AuditItemType.VirtualMachine, Day2, name: "other user");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.VirtualMachine, Day2, name: "other action");
        await SaveEntryAsync(rob, AuditAction.Deleted, AuditItemType.VirtualMachine, Day1, name: "other day");

        var found = await QueryAsync(users: [rob.Id], actions: [AuditAction.Deleted], types: [AuditItemType.VirtualMachine], from: DateOnly.FromDateTime(Day2.UtcDateTime));

        Assert.Equal(["match"], found.Select(e => e.ItemName));
    }

    [Fact]
    public async Task Excluded_actions_are_left_out()
    {
        var rob = await SaveUserAsync("rob");
        await SaveEntryAsync(rob, AuditAction.SignedIn, AuditItemType.User, Day1, name: "rob");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.AvailabilityZone, Day1, name: "zone");

        Assert.Equal(["zone"], (await QueryAsync(excluded: [AuditAction.SignedIn, AuditAction.SignedOut])).Select(e => e.ItemName));
    }

    [Fact]
    public async Task Vm_history_includes_its_software_entries_only()
    {
        var rob = await SaveUserAsync("rob");
        var vmId = Guid.NewGuid();
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.VirtualMachine, Day1, vmId, "web-01", vmId);
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.InstalledSoftware, Day2, vmId, "IIS 10.0");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.VirtualMachine, Day2, Guid.NewGuid(), "other-vm");

        Assert.Equal(["IIS 10.0", "web-01"], (await QueryAsync(vmId: vmId)).Select(e => e.ItemName));
    }

    [Fact]
    public async Task Database_rejects_an_audit_entry_for_an_unknown_user()
    {
        await using var db = _database.NewContext();
        db.Add(AuditEntry.Record(Day1, UserId.New(), isVerified: false, AuditAction.Created, AuditItemType.AvailabilityZone, Guid.NewGuid(), "x", null, "x"));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task The_last_possible_date_is_a_valid_upper_bound()
    {
        var rob = await SaveUserAsync("rob");
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.AvailabilityZone, Day1, name: "zone");

        Assert.Single(await QueryAsync(to: DateOnly.MaxValue));
    }

    [Fact]
    public async Task All_users_can_be_listed()
    {
        await SaveUserAsync("rob");
        await SaveUserAsync("ann");

        await using var db = _database.NewContext();
        var users = await new UserRepository(db).ListAsync();

        Assert.Equal(["ann", "rob"], users.Select(u => u.Username.Value).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Filter_by_item_returns_only_that_items_entries()
    {
        var rob = await SaveUserAsync("rob");
        var app = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.Application, at, name: "DTA", itemId: app);
        await SaveEntryAsync(rob, AuditAction.Created, AuditItemType.Application, at, name: "Elastic");

        Assert.Equal("DTA", Assert.Single(await QueryAsync(itemId: app)).ItemName);
    }
}

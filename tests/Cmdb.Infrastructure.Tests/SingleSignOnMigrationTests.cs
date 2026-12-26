using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;
using Cmdb.Infrastructure.Persistence.Repositories;
using Cmdb.Infrastructure.Persistence.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cmdb.Infrastructure.Tests;

/// <summary>The single sign-on migration keeps users and audit entries, and marks both as unverified.</summary>
public sealed class SingleSignOnMigrationTests : IDisposable
{
    private const string Previous = "20261223100329_TeamsAsOwners";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly Guid _rob = Guid.NewGuid();

    public SingleSignOnMigrationTests()
    {
        _connection.Open();
        SqliteFunctions.Register(_connection);
    }

    public void Dispose() => _connection.Dispose();

    private SqliteCmdbDbContext NewContext() => new(new DbContextOptionsBuilder<SqliteCmdbDbContext>().UseSqlite(_connection).Options);

    private async Task MigrateFromPreviousWithDataAsync()
    {
        await using var db = NewContext();
        await db.GetService<IMigrator>().MigrateAsync(Previous);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO Users (Id, Username, NormalizedName, DisplayName) VALUES ({_rob}, 'rob', 'ROB', 'rob');
            INSERT INTO AuditLog (Id, At, UserId, Action, ItemType, ItemId, ItemName, Summary)
                VALUES ({Guid.NewGuid()}, 0, {_rob}, 'Created', 'Team', {Guid.NewGuid()}, 'Payments', 'Created');
            """);
        await db.Database.MigrateAsync();
    }

    [Fact]
    public async Task Existing_users_and_audit_entries_are_kept_as_unverified()
    {
        await MigrateFromPreviousWithDataAsync();

        await using var db = NewContext();
        var rob = (await new UserRepository(db).GetByUsernameAsync(Username.Create("Rob")))!;
        Assert.Equal((_rob, false), (rob.Id.Value, rob.IsVerified));
        var entry = await db.AuditLog.SingleAsync();
        Assert.Equal((_rob, "Payments", false), (entry.UserId.Value, entry.ItemName, entry.IsVerified));
    }

    [Fact]
    public async Task The_migration_can_be_undone_when_single_sign_on_users_share_a_username()
    {
        await MigrateFromPreviousWithDataAsync();
        await using var db = NewContext();
        db.Add(User.CreateFromProvider(ExternalIdentity.Create("https://login.example.com", "1"), "rob", "Rob M"));
        db.Add(User.CreateFromProvider(ExternalIdentity.Create("https://login.example.com", "2"), "rob", "Rob N"));
        await db.SaveChangesAsync();

        await db.GetService<IMigrator>().MigrateAsync(Previous);

        // Everyone is kept, because the audit log refers to them, but only the username-only "rob" can be signed in to.
        Assert.Equal(3, await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM Users WHERE Username = 'rob'").SingleAsync());
        Assert.Equal(_rob, await db.Database.SqlQuery<Guid>($"SELECT Id AS Value FROM Users WHERE NormalizedName = 'ROB'").SingleAsync());
        var names = await db.Database.SqlQuery<string>($"SELECT NormalizedName AS Value FROM Users WHERE NormalizedName <> 'ROB'").ToListAsync();
        Assert.All(names, name => Assert.Throws<DomainException>(() => Username.Create(name)));
        Assert.Equal(1, await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM AuditLog").SingleAsync());
    }
}

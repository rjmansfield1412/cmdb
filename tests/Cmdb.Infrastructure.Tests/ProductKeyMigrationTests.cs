using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cmdb.Infrastructure.Tests;

/// <summary>The migration that makes product names unique on their own recomputes the keys of existing products.</summary>
public sealed class ProductKeyMigrationTests : IDisposable
{
    private const string Previous = "20261221195106_ProductTypeLength";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ProductKeyMigrationTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    private Persistence.Sqlite.SqliteCmdbDbContext NewContext() =>
        new(new DbContextOptionsBuilder<Persistence.Sqlite.SqliteCmdbDbContext>().UseSqlite(_connection).Options);

    private async Task SeedOldProductAsync(string vendor, string name)
    {
        await using var db = NewContext();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO ProductCatalog (Id, Vendor, Name, Type, NormalizedKey) VALUES ({Guid.NewGuid()}, {vendor}, {name}, 'Database', {vendor.ToUpperInvariant() + "\u001f" + name.ToUpperInvariant()})");
    }

    [Fact]
    public async Task Existing_product_keys_become_the_name_alone()
    {
        Persistence.Sqlite.SqliteFunctions.Register(_connection);
        await using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(Previous);
        }

        await SeedOldProductAsync("Elastic", "Élasticsearch");

        await using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
        }

        await using var read = NewContext();
        var key = await read.Database.SqlQuery<string>($"SELECT NormalizedKey AS Value FROM ProductCatalog").SingleAsync();
        Assert.Equal("ÉLASTICSEARCH", key);
    }

    [Fact]
    public async Task Migration_stops_when_two_existing_products_share_a_name()
    {
        Persistence.Sqlite.SqliteFunctions.Register(_connection);
        await using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(Previous);
        }

        await SeedOldProductAsync("Redis Ltd", "Redis");
        await SeedOldProductAsync("Someone else", "redis");

        await using var migrate = NewContext();
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => migrate.Database.MigrateAsync());
        Assert.Contains("UNIQUE", ex.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}

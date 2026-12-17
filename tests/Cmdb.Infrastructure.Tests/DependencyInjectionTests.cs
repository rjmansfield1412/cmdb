using Cmdb.Application;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence;
using Cmdb.Infrastructure.Persistence.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cmdb.Infrastructure.Tests;

public sealed class DependencyInjectionTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cmdb-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    [Fact]
    public async Task Sqlite_is_the_default_provider_and_the_database_file_is_created_with_migrations()
    {
        var file = Path.Combine(_directory, "nested", "cmdb.db");
        var services = new ServiceCollection()
            .AddCmdbPersistence(Config(("ConnectionStrings:Cmdb", $"Data Source={file}")))
            .BuildServiceProvider();

        await services.InitializeCmdbDatabaseAsync();

        Assert.True(File.Exists(file));
        await using var scope = services.CreateAsyncScope();
        Assert.IsType<SqliteCmdbDbContext>(scope.ServiceProvider.GetRequiredService<CmdbDbContext>());
        Assert.Same(scope.ServiceProvider.GetRequiredService<CmdbDbContext>(), scope.ServiceProvider.GetRequiredService<IUnitOfWork>());

        var zones = scope.ServiceProvider.GetRequiredService<IAvailabilityZoneRepository>();
        zones.Add(AvailabilityZone.Create(AvailabilityZoneName.Create("UK South"), null));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        Assert.Single(await zones.ListAsync());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<InventoryUniquenessService>());
    }

    [Fact]
    public void Unknown_provider_is_rejected_with_a_clear_message()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddCmdbPersistence(Config(("Database:Provider", "Oracle"), ("ConnectionStrings:Cmdb", "x"))));

        Assert.Contains("Oracle", ex.Message, StringComparison.Ordinal);
        Assert.Contains("Sqlite", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_connection_string_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddCmdbPersistence(Config()));
}

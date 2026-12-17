using Cmdb.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cmdb.Api.Tests;

public class DatabaseStartupTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    [Fact]
    public async Task Startup_creates_the_database_and_applies_migrations()
    {
        using var client = factory.CreateClient(); // forces the host to start

        Assert.True(File.Exists(factory.DatabasePath));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CmdbDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(0, await db.VirtualMachines.CountAsync());
    }
}

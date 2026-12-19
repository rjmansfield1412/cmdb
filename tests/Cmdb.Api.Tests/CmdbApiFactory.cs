using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Cmdb.Api.Tests;

/// <summary>Runs the API against a throwaway SQLite file in a temp folder.</summary>
public sealed class CmdbApiFactory : WebApplicationFactory<Program>
{
    public string DatabaseDirectory { get; } = Path.Combine(Path.GetTempPath(), "cmdb-api-tests", Guid.NewGuid().ToString("N"));

    public string DatabasePath => Path.Combine(DatabaseDirectory, "cmdb.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Cmdb", $"Data Source={DatabasePath}");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(DatabaseDirectory))
        {
            Directory.Delete(DatabaseDirectory, recursive: true);
        }
    }
}

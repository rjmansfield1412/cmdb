using Cmdb.Infrastructure.Persistence.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Tests;

/// <summary>
/// An in-memory SQLite database with migrations applied, kept alive by one open connection.
/// Each <see cref="NewContext"/> call returns a fresh context, so tests see what was really persisted.
/// </summary>
public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public SqliteTestDatabase()
    {
        _connection.Open();
        SqliteFunctions.Register(_connection); // EF Core doesn't see this already-open connection being opened.
        using var db = NewContext();
        db.Database.Migrate();
    }

    public SqliteCmdbDbContext NewContext() =>
        new(new DbContextOptionsBuilder<SqliteCmdbDbContext>().UseSqlite(_connection).Options);

    public void Dispose() => _connection.Dispose();
}

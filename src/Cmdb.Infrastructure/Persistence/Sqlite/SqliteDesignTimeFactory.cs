using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Cmdb.Infrastructure.Persistence.Sqlite;

/// <summary>Lets <c>dotnet ef migrations add</c> build the SQLite context without starting the API.</summary>
internal sealed class SqliteDesignTimeFactory : IDesignTimeDbContextFactory<SqliteCmdbDbContext>
{
    public SqliteCmdbDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqliteCmdbDbContext>().UseSqlite("Data Source=design-time.db").Options);
}

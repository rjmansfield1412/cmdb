using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite flavour of the model. Its migrations live in <c>Persistence/Sqlite/Migrations</c>.</summary>
public sealed class SqliteCmdbDbContext(DbContextOptions<SqliteCmdbDbContext> options) : CmdbDbContext(options)
{
    // Extended result codes for the constraints a racing request can hit. NOT NULL and CHECK failures are
    // programming errors and should fail loudly rather than be reported as a conflict.
    private const int ConstraintPrimaryKey = 1555;
    private const int ConstraintUnique = 2067;
    private const int ConstraintForeignKey = 787;

    protected override bool IsConstraintViolation(DbUpdateException exception) =>
        exception?.InnerException is SqliteException { SqliteExtendedErrorCode: ConstraintPrimaryKey or ConstraintUnique or ConstraintForeignKey };

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        optionsBuilder.AddInterceptors(SqliteFunctions.Interceptor.Instance);
        base.OnConfiguring(optionsBuilder);
    }
}

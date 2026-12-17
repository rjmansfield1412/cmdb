using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite flavour of the model. Its migrations live in <c>Persistence/Sqlite/Migrations</c>.</summary>
public sealed class SqliteCmdbDbContext(DbContextOptions<SqliteCmdbDbContext> options) : CmdbDbContext(options);

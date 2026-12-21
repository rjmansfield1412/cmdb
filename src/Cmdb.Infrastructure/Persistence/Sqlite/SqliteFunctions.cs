using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cmdb.Infrastructure.Persistence.Sqlite;

/// <summary>
/// SQLite's built-in <c>upper()</c> only changes ASCII letters, so "José" would not match "JOSÉ". This replaces it on
/// every connection with .NET's invariant upper-casing, the same rule the domain uses for its normalized columns.
/// </summary>
public static class SqliteFunctions
{
    public static void Register(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        connection.CreateFunction("upper", (string? value) => value?.ToUpperInvariant(), isDeterministic: true);
    }

    /// <summary>Registers the functions whenever EF Core opens a connection.</summary>
    internal sealed class Interceptor : DbConnectionInterceptor
    {
        public static Interceptor Instance { get; } = new();

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            if (connection is SqliteConnection sqlite)
            {
                Register(sqlite);
            }
        }

        public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            ConnectionOpened(connection, eventData);
            return Task.CompletedTask;
        }
    }
}

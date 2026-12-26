using Cmdb.Application;
using Cmdb.Application.Applications;
using Cmdb.Application.Audit;
using Cmdb.Application.Search;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence;
using Cmdb.Infrastructure.Persistence.Repositories;
using Cmdb.Infrastructure.Persistence.Sqlite;
using Cmdb.Infrastructure.Search;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cmdb.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Cmdb";
    public const string ProviderSetting = "Database:Provider";

    /// <summary>
    /// Registers the database chosen by <c>Database:Provider</c> (default <c>Sqlite</c>) with the
    /// connection string <c>ConnectionStrings:Cmdb</c>, plus the repositories and unit of work.
    /// </summary>
    public static IServiceCollection AddCmdbPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var providerName = configuration[ProviderSetting] ?? nameof(DatabaseProvider.Sqlite);
        if (!Enum.TryParse<DatabaseProvider>(providerName, ignoreCase: true, out var provider))
        {
            throw new InvalidOperationException(
                $"Unsupported {ProviderSetting} '{providerName}'. Supported: {string.Join(", ", Enum.GetNames<DatabaseProvider>())}.");
        }

        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string 'ConnectionStrings:{ConnectionStringName}' is missing.");

        switch (provider)
        {
            case DatabaseProvider.Sqlite:
                services.AddDbContext<SqliteCmdbDbContext>(options => options.UseSqlite(connectionString));
                services.AddScoped<CmdbDbContext>(sp => sp.GetRequiredService<SqliteCmdbDbContext>());
                break;
            default:
                throw new InvalidOperationException($"No registration for database provider {provider}.");
        }

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<CmdbDbContext>());
        services.AddScoped<IVirtualMachineRepository, VirtualMachineRepository>();
        services.AddScoped<IAvailabilityZoneRepository, AvailabilityZoneRepository>();
        services.AddScoped<IOsCatalogRepository, OsCatalogRepository>();
        services.AddScoped<IProductCatalogRepository, ProductCatalogRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<IApplicationRepository, ApplicationRepository>();
        services.AddScoped<InventoryRulesService>();
        services.AddScoped<ApplicationRulesService>();
        services.AddScoped<CatalogRulesService>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IAuditLogQuery, EfAuditLogQuery>();
        services.AddScoped<IVirtualMachineSearch, EfVirtualMachineSearch>();
        services.AddScoped<IApplicationSearch, EfApplicationSearch>();
        services.AddScoped<IApplicationGraphQuery, EfApplicationGraphQuery>();
        services.AddScoped<ISearchVocabulary, EfSearchVocabulary>();

        return services;
    }

    /// <summary>Creates the database if needed and applies any pending migrations.</summary>
    public static async Task InitializeCmdbDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CmdbDbContext>();

        if (db.Database.IsSqlite())
        {
            EnsureSqliteDirectoryExists(db.Database.GetConnectionString());
        }

        await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void EnsureSqliteDirectoryExists(string? connectionString)
    {
        var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;
        if (string.IsNullOrEmpty(dataSource) || dataSource == ":memory:")
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}

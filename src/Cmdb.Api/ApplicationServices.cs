using Cmdb.Api.Identity;
using Cmdb.Application.Applications;
using Cmdb.Application.Audit;
using Cmdb.Application.Catalog;
using Cmdb.Application.Identity;
using Cmdb.Application.Search;
using Cmdb.Application.VirtualMachines;
using Cmdb.Application.Zones;

namespace Cmdb.Api;

/// <summary>Registers the application layer's use cases. Kept in the composition root so Application needs no DI package.</summary>
internal static class ApplicationServices
{
    public static IServiceCollection AddCmdbApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<AuditRecorder>();
        services.AddScoped<SessionService>();
        services.AddScoped<UserService>();
        services.AddScoped<AuditLogService>();
        services.AddScoped<ZoneService>();
        services.AddScoped<OsCatalogService>();
        services.AddScoped<ProductCatalogService>();
        services.AddScoped<TeamCatalogService>();
        services.AddScoped<VirtualMachineService>();
        services.AddScoped<VirtualMachineSearchService>();
        services.AddScoped<ApplicationReader>();
        services.AddScoped<AffectedApplications>();
        services.AddScoped<ApplicationService>();
        services.AddScoped<ApplicationCopyService>();
        services.AddScoped<ApplicationImpactService>();
        services.AddScoped<ApplicationSearchService>();
        return services;
    }
}

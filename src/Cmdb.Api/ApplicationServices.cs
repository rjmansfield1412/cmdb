using Cmdb.Application.Catalog;
using Cmdb.Application.Search;
using Cmdb.Application.VirtualMachines;
using Cmdb.Application.Zones;

namespace Cmdb.Api;

/// <summary>Registers the application layer's use cases. Kept in the composition root so Application needs no DI package.</summary>
internal static class ApplicationServices
{
    public static IServiceCollection AddCmdbApplication(this IServiceCollection services)
    {
        services.AddScoped<ZoneService>();
        services.AddScoped<OsCatalogService>();
        services.AddScoped<ProductCatalogService>();
        services.AddScoped<VirtualMachineService>();
        services.AddScoped<VirtualMachineSearchService>();
        return services;
    }
}

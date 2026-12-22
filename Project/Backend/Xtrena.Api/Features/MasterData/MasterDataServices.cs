using System;
using Microsoft.Extensions.DependencyInjection;
using Xtrena.Api.Features.MasterData.Common;

namespace Xtrena.Api.Features.MasterData;

public static class MasterDataServices
{
    public static IServiceCollection AddMasterDataFeature(this IServiceCollection services)
    {
        services.AddScoped<CatalogService>();
        services.AddScoped<IProductCatalog>(sp => sp.GetRequiredService<CatalogService>());
        services.AddScoped<ILocationCatalog>(sp => sp.GetRequiredService<CatalogService>());
        services.AddSingleton<ICartCapacityChecker, CartCapacityChecker>();
        return services;
    }
}

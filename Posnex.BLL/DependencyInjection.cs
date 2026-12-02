using Microsoft.Extensions.DependencyInjection;
using Posnex.BLL.Businesses;
using Posnex.BLL.Catalog;
using Posnex.BLL.Sync;
using Posnex.BLL.UberDirect;

namespace Posnex.BLL;

public static class DependencyInjection
{
    public static IServiceCollection AddBusinessLogic(this IServiceCollection services)
    {
        services.AddScoped<IBusinessService, BusinessService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IStockMovementService, StockMovementService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<ISyncService, SyncService>();
        services.AddScoped<IUberDirectService, UberDirectService>();
        return services;
    }
}

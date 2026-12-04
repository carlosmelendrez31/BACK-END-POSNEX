using Microsoft.Extensions.DependencyInjection;
using Posnex.BLL.Businesses;
using Posnex.BLL.Catalog;
using Posnex.BLL.Purchases;
using Posnex.BLL.Sync;
using Posnex.BLL.UberDirect;
using Posnex.BLL.Sales;
using Posnex.BLL.Restaurant;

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
        services.AddScoped<ISaleService, SaleService>();
        services.AddScoped<IRestaurantService, RestaurantService>();
        services.AddScoped<IPurchaseService, PurchaseService>();
        return services;
    }
}

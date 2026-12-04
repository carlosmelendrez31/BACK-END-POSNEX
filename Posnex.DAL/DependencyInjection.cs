using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Posnex.BLL.Businesses;
using Posnex.BLL.Catalog;
using Posnex.BLL.CustomerOrders;
using Posnex.BLL.Notifications;
using Posnex.BLL.Purchases;
using Posnex.BLL.Sync;
using Posnex.BLL.UberDirect;
using Posnex.DAL.Businesses;
using Posnex.DAL.Catalog;
using Posnex.DAL.CustomerOrders;
using Posnex.DAL.Notifications;
using Posnex.DAL.Persistence;
using Posnex.DAL.Purchases;
using Posnex.DAL.Sync;
using Posnex.DAL.UberDirect;
using Posnex.BLL.Sales;
using Posnex.BLL.Restaurant;
using Posnex.DAL.Sales;
using Posnex.DAL.Restaurant;

namespace Posnex.DAL;

public static class DependencyInjection
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Posnex");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Falta configurar ConnectionStrings:Posnex. Configúrala con User Secrets o con la variable ConnectionStrings__Posnex.");

        services.AddDbContext<PosnexDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IBusinessRepository, BusinessRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IStockMovementRepository, StockMovementRepository>();
        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddScoped<ISyncRepository, SyncRepository>();
        services.AddScoped<IUberDirectRepository, UberDirectRepository>();
        services.AddScoped<ISaleRepository, SaleRepository>();
        services.AddScoped<IRestaurantRepository, RestaurantRepository>();
        services.AddScoped<IPurchaseRepository, PurchaseRepository>();
        services.AddScoped<ICustomerOrderRepository, CustomerOrderRepository>();
        services.AddScoped<IPushSubscriptionRepository, PushSubscriptionRepository>();
        return services;
    }
}

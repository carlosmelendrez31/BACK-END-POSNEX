using Microsoft.Extensions.DependencyInjection;
using Posnex.BLL.Businesses;
using Posnex.BLL.Catalog;

namespace Posnex.BLL;

public static class DependencyInjection
{
    public static IServiceCollection AddBusinessLogic(this IServiceCollection services)
    {
        services.AddScoped<IBusinessService, BusinessService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IStockMovementService, StockMovementService>();
        return services;
    }
}

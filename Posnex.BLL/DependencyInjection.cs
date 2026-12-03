
using Microsoft.Extensions.DependencyInjection;
using Posnex.BLL.Businesses;
using Posnex.BLL.Products;
using Posnex.BLL.Restaurant;
using Posnex.BLL.Sales;

namespace Posnex.BLL;

public static class DependencyInjection
{
    public static IServiceCollection AddBusinessLogic(
        this IServiceCollection services)
    {
        services.AddScoped<IBusinessService, BusinessService>();
        services.AddScoped<ISaleService, SaleService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IRestaurantService, RestaurantService>();

        return services;
    }
}


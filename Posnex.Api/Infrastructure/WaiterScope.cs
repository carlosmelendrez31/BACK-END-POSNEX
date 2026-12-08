using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Posnex.BLL.Restaurant;

namespace Posnex.Api.Infrastructure;

/// <summary>Rutas a las que sí entra un mesero con su cuenta.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWaiterAttribute : Attribute;

/// <summary>Un mesero solo usa las rutas de comandas; todo lo demás del negocio le responde 403.</summary>
public sealed class WaiterScopeFilter : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!context.HttpContext.User.HasClaim(claim => claim.Type == WaiterAccounts.ClaimType)) return;
        if (context.ActionDescriptor.EndpointMetadata.OfType<AllowWaiterAttribute>().Any()) return;

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Solo comandas",
            Detail = "Con la cuenta de mesero solo puedes tomar comandas."
        }) { StatusCode = StatusCodes.Status403Forbidden };
    }
}

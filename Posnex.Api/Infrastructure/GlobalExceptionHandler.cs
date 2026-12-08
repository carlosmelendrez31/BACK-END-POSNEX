using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Posnex.BLL.Businesses;
using Posnex.BLL.Catalog;
using Posnex.BLL.Common;

namespace Posnex.Api.Infrastructure;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var isValidationError = exception is BusinessValidationException or CatalogValidationException;
        var isNotFound = exception is PosnexResourceNotFoundException;
        var isForbidden = exception is BusinessAccessDeniedException;
        if (isForbidden)
        {
            httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
        }
        else if (isValidationError)
        {
            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        }
        else if (isNotFound)
        {
            httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
        }
        else
        {
            logger.LogError(exception, "Unhandled API exception. TraceId: {TraceId}", httpContext.TraceIdentifier);
            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        }

        var problem = new ProblemDetails
        {
            Status = httpContext.Response.StatusCode,
            Title = isForbidden ? "Sin acceso" : isValidationError ? "Solicitud inválida" : isNotFound ? "No encontrado" : "Error interno",
            Detail = isForbidden || isValidationError || isNotFound ? exception.Message : "Ocurrió un error. Comparte el identificador de seguimiento con soporte."
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}

using System.Reflection;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Posnex.BLL.Observability;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Posnex.Api.Infrastructure;

/// <summary>
/// Registros con Serilog y trazas y métricas con OpenTelemetry.
/// Los registros llevan el TraceId de la traza para unir las tres señales.
/// </summary>
public static class Observability
{
    public const string ServiceName = "posnex-api";

    private static readonly string Version =
        typeof(Observability).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "dev";

    public static void AddPosnexObservability(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        var environment = builder.Environment;
        var isDevelopment = environment.IsDevelopment();

        builder.Services.AddSerilog((services, logger) =>
        {
            logger
                .ReadFrom.Configuration(configuration)
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", ServiceName)
                .Enrich.WithProperty("Environment", environment.EnvironmentName)
                .Enrich.With<WithoutRawPath>();

            if (isDevelopment)
                logger.WriteTo.Console(outputTemplate:
                    "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} | traza {TraceId}{NewLine}{Exception}");
            else
                logger.WriteTo.Console(new RenderedCompactJsonFormatter());

            // En producción Railway guarda la salida de la consola; el archivo solo se usa si se configura.
            var file = configuration["Telemetry:LogFile"] ?? (isDevelopment ? "logs/posnex-.json" : null);
            if (!string.IsNullOrWhiteSpace(file))
                logger.WriteTo.File(new RenderedCompactJsonFormatter(), file,
                    rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7);
        });

        var otlpEndpoint = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var consoleTraces = configuration.GetValue("Telemetry:ConsoleTraces", isDevelopment);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(ServiceName, serviceVersion: Version)
                .AddAttributes([new("deployment.environment.name", environment.EnvironmentName)]))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(PosnexTelemetry.Name)
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        options.Filter = context => !IsInfrastructure(context.Request.Path);
                        // La ruta real puede llevar el código del menú o la llave del pedido; se guarda la plantilla.
                        options.EnrichWithHttpResponse = (activity, response) =>
                            activity.SetTag("url.path", RouteOf(response.HttpContext));
                    })
                    .AddHttpClientInstrumentation(options =>
                        // Las direcciones de los avisos push son llaves privadas del navegador; solo queda el servidor.
                        options.EnrichWithHttpRequestMessage = (activity, request) =>
                            activity.SetTag("url.full", request.RequestUri is { } uri ? $"{uri.Scheme}://{uri.Authority}/…" : null))
                    .AddNpgsql();
                if (consoleTraces) tracing.AddConsoleExporter();
                if (!string.IsNullOrWhiteSpace(otlpEndpoint)) tracing.AddOtlpExporter();
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(PosnexTelemetry.Name)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddPrometheusExporter();
                if (!string.IsNullOrWhiteSpace(otlpEndpoint)) metrics.AddOtlpExporter();
            });
    }

    public static void UsePosnexRequestLogging(this WebApplication app) =>
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {Route} respondió {StatusCode} en {Elapsed:0.0} ms";
            options.GetMessageTemplateProperties = (context, _, elapsed, statusCode) =>
            [
                new LogEventProperty("RequestMethod", new ScalarValue(context.Request.Method)),
                new LogEventProperty("Route", new ScalarValue(RouteOf(context))),
                new LogEventProperty("StatusCode", new ScalarValue(statusCode)),
                new LogEventProperty("Elapsed", new ScalarValue(elapsed))
            ];
            options.GetLevel = (context, elapsed, exception) =>
                exception is not null || context.Response.StatusCode >= 500 ? LogEventLevel.Error
                : IsInfrastructure(context.Request.Path) ? LogEventLevel.Verbose
                : context.Response.StatusCode >= 400 || elapsed > 1000 ? LogEventLevel.Warning
                : LogEventLevel.Information;
        });

    /// <summary>Publica /metrics para Prometheus solo donde se permite (por defecto, en desarrollo).</summary>
    public static void MapPosnexMetrics(this WebApplication app)
    {
        if (app.Configuration.GetValue("Telemetry:ExposeMetrics", app.Environment.IsDevelopment()))
            app.MapPrometheusScrapingEndpoint().AllowAnonymous();
    }

    public static string RouteOf(HttpContext context) =>
        // Tras un error, el manejador de excepciones limpia el endpoint; su característica guarda el original.
        (context.GetEndpoint() ?? context.Features.Get<IExceptionHandlerFeature>()?.Endpoint) is RouteEndpoint
            { RoutePattern.RawText: { } route }
            ? "/" + route.TrimStart('/')
            : "(sin ruta)";

    /// <summary>
    /// ASP.NET agrega la ruta real a cada registro y puede traer el código del menú o la llave del pedido.
    /// Se quita; los registros de peticiones ya llevan la plantilla en Route.
    /// </summary>
    private sealed class WithoutRawPath : ILogEventEnricher
    {
        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory) =>
            logEvent.RemovePropertyIfPresent("RequestPath");
    }

    private static bool IsInfrastructure(PathString path) =>
        path.StartsWithSegments("/health") || path.StartsWithSegments("/metrics");
}

using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Posnex.Api.Infrastructure;
using Posnex.BLL;
using Posnex.BLL.Notifications;
using Posnex.BLL.Observability;
using Posnex.BLL.Restaurant;
using Posnex.BLL.UberDirect;
using Posnex.DAL;
using Posnex.DAL.Persistence;

var applyMigrations = args.Contains("--migrate", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != "--migrate").ToArray());

if (applyMigrations)
{
    builder.Services.AddDataAccess(builder.Configuration);
    await using var migrationHost = builder.Build();
    await using var scope = migrationHost.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<PosnexDbContext>();
    await dbContext.Database.MigrateAsync();
    return;
}

if (builder.Environment.IsDevelopment())
{
    var keyDirectory = Path.Combine(builder.Environment.ContentRootPath, ".data-protection-keys");
    Directory.CreateDirectory(keyDirectory);
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
}

if (!builder.Environment.IsDevelopment()
    && builder.Configuration["DataProtection:KeyDirectory"] is { Length: > 0 } keyDirectoryPath)
{
    Directory.CreateDirectory(keyDirectoryPath);
    builder.Services.AddDataProtection()
        .SetApplicationName("POSNEX")
        .PersistKeysToFileSystem(new DirectoryInfo(keyDirectoryPath));
}

builder.AddPosnexObservability();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers(options => options.Filters.Add<WaiterScopeFilter>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "POSNEX API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "Identity access token",
        In = ParameterLocation.Header,
        Description = "Usa el token devuelto por POST /api/v1/auth/login."
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

builder.Services.AddBusinessLogic();
builder.Services.AddDataAccess(builder.Configuration);
builder.Services.Configure<UberDirectOptions>(builder.Configuration.GetSection("UberDirect"));
builder.Services.AddHttpClient("UberDirectApi", client =>
    client.BaseAddress = new Uri("https://api.uber.com/"));
builder.Services.AddHttpClient("UberDirectAuth");
builder.Services.AddSingleton<IUberDirectProvider, UberDirectProvider>();
builder.Services.AddScoped<IWaiterAccountService, WaiterAccountService>();

builder.Services.Configure<PushOptions>(builder.Configuration.GetSection("Push"));
// Sin redirecciones: los avisos solo salen hacia los servicios permitidos en PushSubscriptionService.
builder.Services.AddSingleton(services => new PushSender(
    new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(10) })
    {
        Timeout = TimeSpan.FromSeconds(10)
    },
    services.GetRequiredService<IOptions<PushOptions>>(),
    services.GetRequiredService<ILogger<PushSender>>()));
builder.Services.AddSingleton<PushNotificationWorker>();
builder.Services.AddSingleton<INotificationPublisher>(services => services.GetRequiredService<PushNotificationWorker>());
builder.Services.AddHostedService(services => services.GetRequiredService<PushNotificationWorker>());

builder.Services
    .AddIdentityApiEndpoints<IdentityUser<Guid>>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
        // Solo se comprueba al crear la cuenta o cambiar la contraseña; las cuentas anteriores siguen entrando.
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<PosnexDbContext>();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Length == 0)
    throw new InvalidOperationException("Configura al menos un origen en Cors:AllowedOrigins.");

builder.Services.AddCors(options => options.AddPolicy("frontend", policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        var route = Observability.RouteOf(context.HttpContext);
        PosnexTelemetry.RejectedRequests.Add(1, new KeyValuePair<string, object?>("ruta", route));
        context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>()
            .LogWarning("Límite de peticiones alcanzado en {Route}", route);
        return ValueTask.CompletedTask;
    };
    AddPolicyPerAddress("auth", 10);
    AddPolicyPerAddress("guest", 120);
    AddPolicyPerAddress("guest-order", 6);
    AddPolicyPerAddress("guest-receipt", 10);

    void AddPolicyPerAddress(string name, int requestsPerMinute) =>
        options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = requestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();

app.UsePosnexRequestLogging();
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseCors("frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous();
}

app.MapGroup("/api/v1/auth")
    .MapIdentityApi<IdentityUser<Guid>>()
    .RequireRateLimiting("auth");

app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapGet("/health/ready", async (PosnexDbContext dbContext, CancellationToken cancellationToken) =>
    await dbContext.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok(new { status = "ready" })
        : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Database unavailable"))
    .AllowAnonymous();
app.MapPosnexMetrics();

app.Run();

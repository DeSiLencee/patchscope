using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using PatchScope.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;
using PatchScope.Infrastructure.Inventory;
using PatchScope.Infrastructure;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Fatal)
    .Filter.ByExcluding(logEvent => logEvent.Exception is not null)
    .WriteTo.Console()
    .CreateLogger();

try
{
    // Keep ASP.NET Core's developer exception page disabled in the local simulation.
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
        Args = args,
        EnvironmentName = "Simulation"
    });
    var requestedEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    RuntimePolicy.RequireSimulation(requestedEnvironment, builder.Configuration["PatchScope:Mode"]);

    var webRoot = builder.Environment.WebRootPath ??
        Path.Combine(builder.Environment.ContentRootPath, "wwwroot");
    var storage = StoragePaths.ForSimulation(builder.Configuration["PatchScope:StorageRoot"],
        builder.Environment.ContentRootPath, webRoot);

    builder.WebHost.UseKestrel(options =>
    {
        options.Configure(new ConfigurationBuilder().Build());
        options.Listen(IPAddress.Loopback, 5080);
        options.AddServerHeader = false;
        options.Limits.MaxRequestBodySize = CsvServerImport.MaxBytes + 65536;
    });
    var actor = SimulationAuthentication.ReadConfiguration(builder.Configuration);
    builder.Services.AddSingleton(actor);
    builder.Services.AddAuthentication("LocalSimulation")
        .AddScheme<AuthenticationSchemeOptions, SimulationAuthentication>("LocalSimulation", _ => { });
    builder.Services.AddAuthorization(options =>
    {
        foreach (var permission in Enum.GetNames<Permission>())
            options.AddPolicy(permission, policy => policy.RequireAuthenticatedUser().RequireClaim("permission", permission));
    });
    builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AuditAuthorizationDenial>();
    builder.Services.AddScoped<AuditLog>();
    builder.Services.AddScoped<CatalogService>();
    builder.Services.AddScoped<InventoryScanner>();
    builder.Services.AddScoped<InventoryReadService>();
    builder.Services.AddSingleton<ScanGate>();
    builder.Services.AddSingleton<ISoftwareInventoryProvider, SimulationInventoryProvider>();
    builder.Services.AddScoped<ServerManagementService>();
    builder.Services.AddScoped<CsvServerImport>();
    builder.Services.AddSingleton<ImportPreviews>();
    builder.Services.Configure<FormOptions>(options =>
    {
        options.MultipartBodyLengthLimit = CsvServerImport.MaxBytes + 65536;
        options.MemoryBufferThreshold = CsvServerImport.MaxBytes + 65536;
        options.ValueLengthLimit = 4096;
        options.ValueCountLimit = 64;
    });
    builder.Services.AddSerilog();
    builder.Services.AddRazorPages();
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
    builder.Services.AddDbContext<PatchScopeDbContext>(
        options => options.UseSqlite(storage.CreateConnectionString()));

    await using var app = builder.Build();
    app.UseExceptionHandler("/Error");
    app.Use(async (context, next) =>
    {
        var host = context.Request.Host.Host;
        if (!host.Equals("localhost", StringComparison.OrdinalIgnoreCase) && host != "127.0.0.1")
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        await next(context);
    });
    app.UseStaticFiles();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapRazorPages();

    storage.Initialize();
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var database = scope.ServiceProvider.GetRequiredService<PatchScopeDbContext>();
        await database.Database.MigrateAsync();
        await CatalogService.SeedAsync(database);
        if (builder.Configuration.GetValue<bool>("PatchScope:SeedSamples"))
            await SampleServers.InitializeAsync(database);
    }

    await app.StartAsync();
    Log.Information("PatchScope Web is running in local simulation mode at http://127.0.0.1:5080");
    await app.WaitForShutdownAsync();
    return 0;
}
catch (Exception exception)
{
    Log.Fatal("PatchScope Web stopped during startup or hosting ({FailureType}). " +
        "Development and explicit Simulation mode are required", exception.GetType().Name);
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

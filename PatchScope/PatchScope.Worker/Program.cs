using PatchScope.Core;
using PatchScope.Worker;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Fatal)
    .Filter.ByExcluding(logEvent => logEvent.Exception is not null)
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);
    RuntimePolicy.RequireSimulation(builder.Environment.EnvironmentName, builder.Configuration["PatchScope:Mode"]);
    builder.Services.AddSerilog();
    builder.Services.AddHostedService<SimulationWorker>();
    using var host = builder.Build();
    await host.RunAsync();
    return 0;
}
catch (Exception exception)
{
    Log.Fatal("PatchScope Worker stopped during startup or hosting ({FailureType}). " +
        "Development and explicit Simulation mode are required", exception.GetType().Name);
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

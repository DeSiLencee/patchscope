namespace PatchScope.Worker;

internal sealed class SimulationWorker(ILogger<SimulationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("PatchScope Worker is idle in simulation mode");
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}

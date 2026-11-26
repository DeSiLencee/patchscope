using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;

namespace PatchScope.Infrastructure.Inventory;

public sealed class ScanGate : IDisposable
{
    internal SemaphoreSlim Slot { get; } = new(1, 1);
    public void Dispose() => Slot.Dispose();
}

public sealed class InventoryScanner(PatchScopeDbContext database, AuditLog audit,
    ISoftwareInventoryProvider provider, ScanGate gate)
{
    public const int MaximumTargets = 25;

    public async Task<long> RunAsync(Operator actor, string correlation, long applicationId, IReadOnlyList<long> ids)
    {
        await audit.RequireAsync(actor, Permission.ScanServers, correlation);
        if (ids.Count is < 1 or > MaximumTargets || ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Count)
            throw new ValidationFailure("Select between 1 and 25 distinct registered servers.");
        if (!await gate.Slot.WaitAsync(0))
            throw new ValidationFailure("An inventory scan is already running. Retry after it completes.");

        try
        {
            await using var transaction = await database.Database.BeginTransactionAsync();
            var app = await database.ApplicationDefinitions.AsNoTracking().Include(item => item.Rules)
                .SingleOrDefaultAsync(item => item.Id == applicationId && item.Enabled)
                ?? throw new ValidationFailure("Select an enabled catalog application.");
            var validIds = await database.Servers.Where(item => ids.Contains(item.Id) && item.IsEnabled && !item.IsArchived)
                .Select(item => item.Id).ToListAsync();
            if (validIds.Count != ids.Count)
                throw new ValidationFailure("All selected servers must be registered, enabled and unarchived.");

            var scan = new InventoryScan
            {
                ApplicationId = applicationId, RequestedBy = actor.Identifier, CorrelationId = correlation,
                RequestedAtUtc = DateTime.UtcNow, StartedAtUtc = DateTime.UtcNow, Status = ScanStatus.Running,
                Provenance = ResultProvenance.Simulation
            };
            database.InventoryScans.Add(scan);
            foreach (var id in validIds.Order())
                scan.Targets.Add(Collect(app, id));

            var successes = scan.Targets.Count(target => InventoryOutcomes.Successful(target.Outcome));
            scan.Status = successes == validIds.Count ? ScanStatus.Completed : successes == 0
                ? ScanStatus.Failed : ScanStatus.PartiallyCompleted;
            scan.CompletedAtUtc = DateTime.UtcNow;
            await database.SaveChangesAsync();
            audit.Add(actor, correlation, "Inventory scan requested", "InventoryScan", scan.Id);
            audit.Add(actor, correlation, scan.Status == ScanStatus.Failed ? "Inventory scan failed" : "Inventory scan completed",
                "InventoryScan", scan.Id, details: $"Successful detections: {successes}/{validIds.Count}", outcome: scan.Status == ScanStatus.Failed ? "Failed" : scan.Status == ScanStatus.Completed ? "Succeeded" : "Partial");
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
            return scan.Id;
        }
        finally { gate.Slot.Release(); }
    }

    private InventoryScanTarget Collect(ApplicationDefinition app, long id)
    {
        var start = DateTime.UtcNow;
        InventoryFixture result;
        try { result = provider.Collect(app, id); }
        catch (Exception error) when (error is not OutOfMemoryException)
        { result = new InventoryFixture(ScanOutcome.ScanFailed, []); }

        if (!Enum.IsDefined(result.Outcome) || result.Outcome == ScanOutcome.NotScanned ||
            (result.Outcome == ScanOutcome.Installed ? result.Installations.Count != 1
                : result.Outcome == ScanOutcome.MultipleVersionsDetected ? result.Installations.Count is < 2 or > 16
                : result.Installations.Count != 0))
            result = new InventoryFixture(ScanOutcome.ScanFailed, []);

        var target = new InventoryScanTarget
        {
            ServerId = id, StartedAtUtc = start, CompletedAtUtc = DateTime.UtcNow, Outcome = result.Outcome,
            Coverage = InventoryOutcomes.Successful(result.Outcome) ? DetectionCoverage.ConfiguredRules
                : result.Outcome == ScanOutcome.IncompleteDetection ? DetectionCoverage.Partial : DetectionCoverage.None
        };
        if (!InventoryOutcomes.Successful(result.Outcome))
        {
            target.ErrorCode = result.Outcome.ToString();
            target.ErrorDescription = "The simulated detection did not establish a complete result.";
        }
        foreach (var item in result.Installations)
        {
            target.Instances.Add(new InstalledSoftwareInstance
            {
                ServerId = id, ApplicationId = app.Id, Product = item.Product, Publisher = item.Publisher,
                RawVersion = item.Version, NormalizedVersion = InventoryVersions.Parse(item.Version, app.Strategy)?.Normalized,
                Architecture = item.Architecture, Source = item.Source,
                DetectedAtUtc = target.CompletedAtUtc, Provenance = ResultProvenance.Simulation
            });
        }
        return target;
    }
}

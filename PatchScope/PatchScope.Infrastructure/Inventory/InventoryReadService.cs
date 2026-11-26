using System.Text;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;

namespace PatchScope.Infrastructure.Inventory;

public sealed record InventoryRow(ManagedServer Server, ApplicationDefinition Application, InventoryScanTarget? Latest,
    InventoryScanTarget? Snapshot)
{
    public ScanOutcome Outcome => Latest?.Outcome ?? ScanOutcome.NotScanned;
    public bool Stale => Snapshot is not null && Snapshot.Id != Latest?.Id;
    public IReadOnlyList<InstalledSoftwareInstance> Instances => Snapshot?.Instances ?? [];
    public Assessment VersionAssessment
    {
        get
        {
            if (Instances.Count == 0) return Assessment.NotApplicable;
            var values = Instances.Select(instance => InventoryVersions.Assess(instance, Application)).Distinct().ToList();
            return values.Count == 1 ? values[0] : Assessment.TargetMismatch;
        }
    }
    public bool BelowTarget => Instances.Any(item => InventoryVersions.Assess(item, Application) == Assessment.BelowTarget);
}

public sealed record InventoryFilter(string? Search, long? GroupId, ServerEnvironment? Environment, bool? Protected,
    ScanOutcome? Outcome, Assessment? Version);
public sealed record InventoryResult(List<InventoryRow> Rows, bool Limited);
public sealed record InventoryMetrics(int Applications, int Scanned, int NotScanned, int BelowTarget, int Errors,
    DateTime? LastScan, bool AssessmentLimited);

public sealed class InventoryReadService(PatchScopeDbContext database, AuditLog audit)
{
    public const int MaximumFleetRows = 2000;
    public const int MaximumExportRows = 500;

    public async Task<InventoryResult> ReadAsync(ApplicationDefinition app, InventoryFilter filter)
    {
        var query = database.Servers.AsNoTracking().Where(item => !item.IsArchived);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            var term = search[..Math.Min(search.Length, 120)].ToUpperInvariant();
            query = query.Where(item => item.Name.ToUpper().Contains(term) ||
                (item.DisplayName != null && item.DisplayName.ToUpper().Contains(term)) ||
                (item.ManagementAddress != null && item.ManagementAddress.ToUpper().Contains(term)));
        }
        if (filter.GroupId is { } group) query = query.Where(item => item.GroupId == group);
        if (filter.Environment is { } environment) query = query.Where(item => item.Environment == environment);
        if (filter.Protected is { } protection) query = query.Where(item => item.IsProtected == protection);

        var servers = await query.Include(item => item.Group).OrderBy(item => item.DisplayName ?? item.Name)
            .ThenBy(item => item.Id).Take(MaximumFleetRows + 1).ToListAsync();
        var limited = servers.Count > MaximumFleetRows;
        if (limited) servers.RemoveAt(MaximumFleetRows);
        var rows = await BuildRowsAsync(servers, [app]);
        if (filter.Outcome is { } outcome) rows = rows.Where(item => item.Outcome == outcome).ToList();
        if (filter.Version is { } version) rows = rows.Where(item => item.VersionAssessment == version).ToList();
        return new InventoryResult(rows, limited);
    }

    public async Task<List<InventoryRow>> ForServerAsync(ManagedServer server)
    {
        var apps = await database.ApplicationDefinitions.AsNoTracking().Include(item => item.Targets)
            .Where(app => database.InventoryScans.Any(scan => scan.ApplicationId == app.Id &&
                scan.Targets.Any(target => target.ServerId == server.Id))).OrderBy(item => item.Name).ToListAsync();
        return await BuildRowsAsync([server], apps);
    }

    private async Task<List<InventoryRow>> BuildRowsAsync(IReadOnlyList<ManagedServer> servers, IReadOnlyList<ApplicationDefinition> apps)
    {
        if (servers.Count == 0 || apps.Count == 0) return [];
        var serverIds = servers.Select(item => item.Id).ToArray();
        var appIds = apps.Select(item => item.Id).ToArray();
        var history = database.InventoryScanTargets.AsNoTracking().Where(target =>
            serverIds.Contains(target.ServerId) && appIds.Contains(target.Scan.ApplicationId));
        var pairs = await history.GroupBy(target => new { target.ServerId, target.Scan.ApplicationId })
            .Select(group => new
            {
                group.Key.ServerId, group.Key.ApplicationId, Latest = group.Max(item => item.Id),
                Snapshot = group.Max(item => item.Outcome == ScanOutcome.Installed || item.Outcome == ScanOutcome.NotInstalled ||
                    item.Outcome == ScanOutcome.MultipleVersionsDetected ? (long?)item.Id : null)
            }).ToListAsync();
        var ids = pairs.SelectMany(pair => new[] { pair.Latest, pair.Snapshot ?? pair.Latest }).Distinct().ToArray();
        var targets = await database.InventoryScanTargets.AsNoTracking().Where(item => ids.Contains(item.Id))
            .Include(item => item.Instances).ToDictionaryAsync(item => item.Id);
        var lookup = pairs.ToDictionary(pair => (pair.ServerId, pair.ApplicationId));
        return (from server in servers
                from app in apps
                let found = lookup.GetValueOrDefault((server.Id, app.Id))
                select new InventoryRow(server, app, found is null ? null : targets[found.Latest],
                    found?.Snapshot is long snapshot ? targets[snapshot] : null)).ToList();
    }

    public async Task<InventoryMetrics> MetricsAsync()
    {
        var current = database.InventoryScanTargets.Where(item => !item.Server.IsArchived);
        var scanned = await current.Select(item => item.ServerId).Distinct().CountAsync();
        var servers = await database.Servers.CountAsync(item => !item.IsArchived);
        var newest = current.GroupBy(item => new { item.ServerId, item.Scan.ApplicationId })
            .Select(items => items.Max(item => item.Id));
        var errors = await current.CountAsync(item => newest.Contains(item.Id) &&
            item.Outcome != ScanOutcome.Installed && item.Outcome != ScanOutcome.NotInstalled &&
            item.Outcome != ScanOutcome.MultipleVersionsDetected);
        var latestSuccess = current.Where(item => item.Outcome == ScanOutcome.Installed ||
            item.Outcome == ScanOutcome.NotInstalled || item.Outcome == ScanOutcome.MultipleVersionsDetected)
            .GroupBy(item => new { item.ServerId, item.Scan.ApplicationId }).Select(items => items.Max(item => item.Id));
        var installations = await database.InstalledSoftwareInstances.AsNoTracking()
            .Where(item => latestSuccess.Contains(item.ScanTargetId)).OrderBy(item => item.Id)
            .Take(MaximumFleetRows + 1).ToListAsync();
        var limited = installations.Count > MaximumFleetRows;
        if (limited) installations.RemoveAt(MaximumFleetRows);
        var appIds = installations.Select(item => item.ApplicationId).Distinct().ToArray();
        var tracked = await database.ApplicationDefinitions.AsNoTracking().Where(app => appIds.Contains(app.Id))
            .Include(app => app.Targets).ToDictionaryAsync(app => app.Id);
        var below = installations.Count(item => InventoryVersions.Assess(item, tracked[item.ApplicationId]) == Assessment.BelowTarget);
        return new InventoryMetrics(await database.ApplicationDefinitions.CountAsync(app => app.Enabled),
            scanned, Math.Max(0, servers - scanned), below, errors,
            await database.InventoryScans.MaxAsync(item => item.CompletedAtUtc), limited);
    }

    public async Task<byte[]> ExportAsync(Operator actor, string correlation, ApplicationDefinition app, InventoryFilter filter)
    {
        await audit.RequireAsync(actor, Permission.ViewSoftwareInventory, correlation);
        await audit.RequireAsync(actor, Permission.ExportInventory, correlation);
        var result = await ReadAsync(app, filter);
        if (result.Limited || result.Rows.Count > MaximumExportRows)
            throw new ValidationFailure("Narrow the filters before exporting. An export supports at most 500 servers.");

        var output = new StringBuilder("Server,ManagementAddress,Application,Product,Publisher,Version,Architecture,Outcome,Assessment,LatestScanUtc,SnapshotUtc,Stale,Provenance\r\n");
        foreach (var row in result.Rows)
        {
            foreach (var item in row.Instances.Cast<InstalledSoftwareInstance?>().DefaultIfEmpty())
            {
                string?[] fields = [row.Server.DisplayName ?? row.Server.Hostname, row.Server.ManagementAddress,
                    app.Name, item?.Product, item?.Publisher, item?.RawVersion, item?.Architecture.ToString(),
                    row.Outcome.ToString(), (item is null ? row.VersionAssessment : InventoryVersions.Assess(item, app)).ToString(),
                    row.Latest?.CompletedAtUtc.ToString("O"), row.Snapshot?.CompletedAtUtc.ToString("O"),
                    row.Stale.ToString(), row.Latest is null ? null : ResultProvenance.Simulation.ToString()];
                output.AppendJoin(',', fields.Select(SafeCell)).Append("\r\n");
            }
        }
        audit.Add(actor, correlation, "Inventory exported", "Application", app.Id, details: $"Server rows: {result.Rows.Count}");
        await database.SaveChangesAsync();
        return Encoding.UTF8.GetBytes(output.ToString());
    }

    public static string SafeCell(string? input)
    {
        var cell = input ?? "";
        var trimmed = cell.AsSpan().TrimStart();
        if (cell.Length > 0 && (cell[0] is '\t' or '\r' or '\n' ||
            (!trimmed.IsEmpty && trimmed[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠')))
            cell = "'" + cell;
        return "\"" + cell.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}

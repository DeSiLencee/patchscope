using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;
using PatchScope.Infrastructure;
using PatchScope.Infrastructure.Inventory;
using Xunit;

namespace PatchScope.Tests;

public sealed class InventoryTests
{
    private static readonly Operator Operator = new("inventory-test", Enum.GetValues<Permission>().ToHashSet());
    private static readonly Operator Viewer = new("viewer", new HashSet<Permission> { Permission.ViewSoftwareInventory });
    private static readonly CatalogInput Custom = new("Sample Product", "Sample Publisher", null,
        ApplicationCategory.Other, VersionStrategy.Numeric, "Sample Product", "Sample Publisher",
        null, DetectionSource.Uninstall64, Architecture.Any);

    [Theory]
    [InlineData(VersionStrategy.Numeric, "1.10", "1.2", 0, Assessment.AboveTarget)]
    [InlineData(VersionStrategy.Browser, "124.0.10.1", "124.0.20.1", 0, Assessment.BelowTarget)]
    [InlineData(VersionStrategy.Browser, "124.0.20.1", "124.0.20.1", 0, Assessment.TargetMatch)]
    [InlineData(VersionStrategy.Java, "1.8.0_401", "8u401", 8, Assessment.TargetMatch)]
    [InlineData(VersionStrategy.Java, "17.0.10+7", "17.0.10+8", 17, Assessment.BelowTarget)]
    [InlineData(VersionStrategy.Java, "21.0.2+13", "17.0.10+7", 17, Assessment.NotApplicable)]
    [InlineData(VersionStrategy.Java, "17-ea", "17.0.10+7", 17, Assessment.UnsupportedVersionFormat)]
    public void VersionsUseNumericComponentsAndExplicitTracks(VersionStrategy strategy, string raw, string target,
        int track, Assessment expected)
    {
        var app = new ApplicationDefinition { Strategy = strategy,
            Targets = [new ApplicationTargetVersion { Product = "Product", Publisher = "Vendor", RawVersion = target, ReleaseTrack = track }] };
        var item = new InstalledSoftwareInstance { Product = "Product", Publisher = "Vendor", RawVersion = raw };
        Assert.Equal(expected, InventoryVersions.Assess(item, app));
        item.Publisher = "Other Vendor";
        if (expected != Assessment.UnsupportedVersionFormat)
            Assert.Equal(Assessment.NotApplicable, InventoryVersions.Assess(item, app));
    }

    [Theory]
    [InlineData("powershell -c $(Run)", null, DetectionSource.Uninstall64)]
    [InlineData("Product", "C:\\script.ps1", DetectionSource.ApprovedExecutableVersion)]
    [InlineData("Product", null, (DetectionSource)88)]
    public void CatalogRejectsScriptsPathsAndUnknownDetectionTypes(string display, string? identifier, DetectionSource source) =>
        Assert.Throws<ValidationFailure>(() =>
            (Custom with { RuleName = display, ProductIdentifier = identifier, Source = source }).Validate());

    [Fact]
    public async Task CatalogAndTargetsAreAuthorizedVersionedAndAudited()
    {
        await using var fixture = await Fixture.OpenAsync();
        Assert.Equal(4, await fixture.Db.ApplicationDefinitions.CountAsync());
        var id = await fixture.Catalog.SaveAsync(Operator, "create", null, Guid.Empty, Custom);
        var definition = await fixture.Db.ApplicationDefinitions.SingleAsync(item => item.Id == id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            fixture.Catalog.SaveAsync(Viewer, "denied", id, definition.Version, Custom));
        await Assert.ThrowsAsync<ValidationFailure>(() =>
            fixture.Catalog.SetTargetAsync(Operator, "invalid", id, definition.Version,
                new("Sample Product", "Sample Publisher", "nonsense", 0, Architecture.Any)));
        await fixture.Catalog.SetTargetAsync(Operator, "target", id, definition.Version,
            new("Sample Product", "Sample Publisher", "1.10.0", 0, Architecture.Any));
        Assert.Equal("1.10.0", (await fixture.Db.ApplicationTargetVersions.SingleAsync()).RawVersion);
        await fixture.Catalog.DisableAsync(Operator, "disable", id, definition.Version);
        Assert.False(definition.Enabled);
        Assert.Contains(await fixture.Db.AuditEvents.ToListAsync(), item => item.Action == "Detection rules changed");
        Assert.Contains(await fixture.Db.AuditEvents.ToListAsync(), item => item.Action == "Target version changed");
        Assert.Contains(await fixture.Db.AuditEvents.ToListAsync(), item => item.Action == "Authorization denied");
    }

    [Fact]
    public async Task MixedScanKeepsDistinctOutcomesAndAllInstallationsInHistory()
    {
        await using var fixture = await Fixture.OpenAsync();
        var jdk = await fixture.Db.ApplicationDefinitions.SingleAsync(app => app.Name == "Java Development Kit");
        for (var i = 1; i <= 10; i++) await fixture.ServerAsync(i);
        var id = await fixture.Scanner.RunAsync(Operator, "scan", jdk.Id, [1, 2, 3, 7, 8, 9, 10]);
        fixture.Db.ChangeTracker.Clear();
        var scan = await fixture.Db.InventoryScans.Include(item => item.Targets)
            .ThenInclude(item => item.Instances).SingleAsync(item => item.Id == id);
        Assert.Equal(ScanStatus.PartiallyCompleted, scan.Status);
        Assert.Equal(ResultProvenance.Simulation, scan.Provenance);
        var targets = scan.Targets.ToDictionary(item => item.ServerId);
        Assert.Equal(ScanOutcome.NotInstalled, targets[2].Outcome);
        Assert.Equal(DetectionCoverage.ConfiguredRules, targets[2].Coverage);
        Assert.Equal(ScanOutcome.MultipleVersionsDetected, targets[3].Outcome);
        Assert.Equal(2, targets[3].Instances.Select(item => item.Architecture).Distinct().Count());
        Assert.Equal(2, targets[3].Instances.Select(item => item.Publisher).Distinct().Count());
        Assert.All(targets[3].Instances, item => Assert.Equal(ResultProvenance.Simulation, item.Provenance));
        Assert.Equal(ScanOutcome.Unreachable, targets[7].Outcome);
        Assert.Equal(ScanOutcome.AccessDenied, targets[8].Outcome);
        Assert.Equal(ScanOutcome.IncompleteDetection, targets[9].Outcome);
        Assert.Equal(ScanOutcome.ScanFailed, targets[10].Outcome);
        Assert.All(await fixture.Db.Servers.ToListAsync(), item =>
        {
            Assert.True(item.IsProtected);
            Assert.Equal(ConnectivityStatus.Unknown, item.Connectivity);
            Assert.Null(item.LastScanUtc);
        });
        Assert.Equal(2, await fixture.Db.AuditEvents.CountAsync(item => item.TargetType == "InventoryScan"));
    }

    [Fact]
    public async Task NewFailureDoesNotEraseSuccessfulSnapshotAndExportIsAuthorized()
    {
        await using var fixture = await Fixture.OpenAsync();
        var server = await fixture.ServerAsync(1, " =2+2");
        var app = await fixture.Db.ApplicationDefinitions.SingleAsync(item => item.Name == "Google Chrome");
        await fixture.Scanner.RunAsync(Operator, "initial", app.Id, [server.Id]);
        var failed = new InventoryScanner(fixture.Db, fixture.Audit, new FailedProvider(), fixture.Gate);
        await failed.RunAsync(Operator, "fail", app.Id, [server.Id]);
        var read = new InventoryReadService(fixture.Db, fixture.Audit);
        var filter = new InventoryFilter(null, null, null, null, null, null);
        var row = Assert.Single((await read.ReadAsync(app, filter)).Rows);
        Assert.True(row.Stale);
        Assert.Single(row.Instances);
        Assert.Equal(ScanOutcome.ScanFailed, row.Outcome);
        Assert.Equal(2, await fixture.Db.InventoryScans.CountAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => read.ExportAsync(Viewer, "denied", app, filter));
        var output = System.Text.Encoding.UTF8.GetString(await read.ExportAsync(Operator, "success", app, filter));
        Assert.Contains("\"'=2+2\"", output);
        Assert.Contains("Simulation", output);
        Assert.Contains(await fixture.Db.AuditEvents.ToListAsync(), item => item.Action == "Inventory scan failed");
        Assert.Contains(await fixture.Db.AuditEvents.ToListAsync(), item => item.Action == "Inventory exported");
    }

    [Fact]
    public async Task UnauthorizedDisabledArchivedAndOversizedScansFailBeforePersistence()
    {
        await using var fixture = await Fixture.OpenAsync();
        var first = await fixture.ServerAsync(1);
        var disabled = await fixture.ServerAsync(2);
        var archived = await fixture.ServerAsync(3);
        disabled.Disable(DateTime.UtcNow);
        archived.Archive(DateTime.UtcNow);
        await fixture.Db.SaveChangesAsync();
        var app = await fixture.Db.ApplicationDefinitions.FirstAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Scanner.RunAsync(Viewer, "denied", app.Id, [first.Id]));
        foreach (var ids in new[] { new[] { disabled.Id }, [archived.Id], [first.Id, first.Id], Enumerable.Range(1, 26).Select(i => (long)i).ToArray() })
            await Assert.ThrowsAsync<ValidationFailure>(() => fixture.Scanner.RunAsync(Operator, "bad", app.Id, ids));
        Assert.Empty(await fixture.Db.InventoryScans.ToListAsync());
        Assert.Throws<InvalidOperationException>(() => PrivilegedOperationPolicy.EnsureAllowed(first));
        Assert.Throws<InvalidOperationException>(() => RuntimePolicy.RequireSimulation("Production", "Simulation"));
    }

    [Theory]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData("  +cmd", "\"'  +cmd\"")]
    [InlineData("\tcarriage", "\"'\tcarriage\"")]
    [InlineData("hello,\"world\"", "\"hello,\"\"world\"\"\"")]
    public void CsvCellsAreQuotedAndFormulaLikeTextIsNeutralized(string input, string expected) =>
        Assert.Equal(expected, InventoryReadService.SafeCell(input));

    private sealed class FailedProvider : ISoftwareInventoryProvider
    {
        public InventoryFixture Collect(ApplicationDefinition application, long serverId) =>
            new(ScanOutcome.ScanFailed, []);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=True");
        public PatchScopeDbContext Db { get; }
        public ScanGate Gate { get; } = new();
        public AuditLog Audit { get; }
        public CatalogService Catalog { get; }
        public InventoryScanner Scanner { get; }

        private Fixture()
        {
            Db = new(new DbContextOptionsBuilder<PatchScopeDbContext>().UseSqlite(connection).Options);
            Audit = new AuditLog(Db);
            Catalog = new CatalogService(Db, Audit);
            Scanner = new InventoryScanner(Db, Audit, new SimulationInventoryProvider(), Gate);
        }

        public static async Task<Fixture> OpenAsync()
        {
            var fixture = new Fixture();
            await fixture.connection.OpenAsync();
            await fixture.Db.Database.MigrateAsync();
            await CatalogService.SeedAsync(fixture.Db);
            return fixture;
        }

        public async Task<ManagedServer> ServerAsync(int index, string? label = null)
        {
            var server = ManagedServer.Register(new("lab-" + index, $"lab-{index}.example.invalid", label ?? $"Lab {index}",
                ServerEnvironment.Test, null, null, null, null, null), DateTime.UtcNow);
            Db.Servers.Add(server);
            await Db.SaveChangesAsync();
            return server;
        }

        public async ValueTask DisposeAsync()
        {
            Gate.Dispose();
            await Db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}

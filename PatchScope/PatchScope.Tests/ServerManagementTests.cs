using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PatchScope.Core;
using PatchScope.Infrastructure;
using Xunit;

namespace PatchScope.Tests;

public sealed class ServerManagementTests
{
    private static readonly Operator Manager = new("test-operator", Enum.GetValues<Permission>().ToHashSet());
    private static readonly Operator Viewer = new("test-viewer", new HashSet<Permission> { Permission.ViewServers });

    [Fact]
    public async Task RegistrationNormalizesAddressAndAuditsWhileDefaultingToProtectedAndUnknown()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        var id = await fixture.Management.RegisterAsync(Manager, "register", Input("LAB.example.invalid."));
        fixture.Database.ChangeTracker.Clear();

        var server = await fixture.Database.Servers.SingleAsync();
        Assert.Equal(id, server.Id);
        Assert.Equal("lab.example.invalid", server.ManagementAddress);
        Assert.True(server.IsProtected);
        Assert.True(server.IsEnabled);
        Assert.Equal(ConnectivityStatus.Unknown, server.Connectivity);
        Assert.Null(server.LastScanUtc);
        Assert.Null(server.LastSuccessfulConnectionUtc);
        Assert.Equal(DateTimeKind.Utc, server.CreatedAtUtc.Kind);
        Assert.NotEqual(Guid.Empty, server.Version);
        Assert.Equal("register", (await fixture.Database.AuditEvents.SingleAsync()).CorrelationId);
        Assert.Throws<InvalidOperationException>(() => PrivilegedOperationPolicy.EnsureTargetIsUnprotected(server));

        await Assert.ThrowsAsync<ValidationFailure>(
            () => fixture.Management.RegisterAsync(Manager, "duplicate", Input("lab.example.invalid")));
    }

    [Theory]
    [InlineData("https://lab.example.invalid")]
    [InlineData("user:password@lab.example.invalid")]
    [InlineData("lab.example.invalid:5986")]
    [InlineData("lab.example.invalid; whoami")]
    [InlineData("$(hostname)")]
    [InlineData("127.1")]
    [InlineData("0x7f000001")]
    [InlineData("fe80::1%en0")]
    public void UnsafeManagementAddressesAreRejected(string address) =>
        Assert.Throws<ValidationFailure>(() => ServerRegistration.NormalizeAddress(address));

    [Fact]
    public async Task UnauthorizedMutationAndProtectionRemovalAreDeniedAndAudited()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        var id = await fixture.Management.RegisterAsync(Manager, "register", Input());
        var server = await fixture.Database.Servers.SingleAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            fixture.Management.EditAsync(Viewer, "edit", id, server.Version, Input() with { DisplayName = "Unauthorized" }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            fixture.Management.SetProtectionAsync(Viewer, "protect", id, server.Version, false, "Reason", true));

        Assert.True(server.IsProtected);
        Assert.Equal("Lab server", server.DisplayName);
        Assert.Equal(2, await fixture.Database.AuditEvents.CountAsync(entry => entry.Outcome == "Denied"));
    }

    [Fact]
    public async Task ProtectionRequiresConfirmationAndReasonAndGenericEditPreservesItsState()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        var id = await fixture.Management.RegisterAsync(Manager, "register", Input());
        var server = await fixture.Database.Servers.SingleAsync();
        await Assert.ThrowsAsync<ValidationFailure>(() =>
            fixture.Management.SetProtectionAsync(Manager, "blank", id, server.Version, false, " ", true));
        await Assert.ThrowsAsync<ValidationFailure>(() =>
            fixture.Management.SetProtectionAsync(Manager, "unconfirmed", id, server.Version, false, "Test", false));

        await fixture.Management.SetProtectionAsync(Manager, "remove", id, server.Version, false, "  Approved test  ", true);
        await fixture.Management.EditAsync(Manager, "edit", id, server.Version, Input() with { DisplayName = "New label" });
        Assert.False(server.IsProtected);
        PrivilegedOperationPolicy.EnsureTargetIsUnprotected(server);
        Assert.Throws<InvalidOperationException>(() => PrivilegedOperationPolicy.EnsureAllowed(server));
        await fixture.Management.SetProtectionAsync(Manager, "enable", id, server.Version, true, null, false);
        Assert.True(server.IsProtected);
        Assert.Equal("Approved test", await fixture.Database.AuditEvents.Where(entry => entry.Action == "Protection removed")
            .Select(entry => entry.Reason).SingleAsync());
        Assert.Contains(await fixture.Database.AuditEvents.ToListAsync(), entry => entry.Action == "Protection enabled");
    }

    [Fact]
    public async Task GroupsArchivesAndDashboardUseLocalRecords()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        Assert.Equal(0, (await DashboardMetrics.ReadAsync(fixture.Database)).Total);
        await fixture.Management.SaveGroupAsync(Manager, "group", null, Guid.Empty, "Test Servers", null);
        var group = await fixture.Database.Groups.SingleAsync();
        await fixture.Management.SaveGroupAsync(Manager, "rename", group.Id, group.Version, "Test Servers 2", null);
        var id = await fixture.Management.RegisterAsync(Manager, "register", Input());
        var server = await fixture.Database.Servers.SingleAsync();
        await fixture.Management.EditAsync(Manager, "assign", id, server.Version, Input() with { GroupId = group.Id });
        Assert.Equal(group.Id, server.GroupId);
        Assert.Equal(new DashboardMetrics(1, 1, 1, 0, 0, 0), await DashboardMetrics.ReadAsync(fixture.Database));
        await Assert.ThrowsAsync<ValidationFailure>(() =>
            fixture.Management.RemoveGroupAsync(Manager, "occupied", group.Id, group.Version));

        await fixture.Management.ChangeAvailabilityAsync(Manager, "disable", id, server.Version, false);
        await fixture.Management.ChangeAvailabilityAsync(Manager, "archive", id, server.Version, true);
        Assert.True(server.IsArchived);
        Assert.False(server.IsEnabled);
        Assert.Equal(0, (await DashboardMetrics.ReadAsync(fixture.Database)).Total);
        Assert.Equal(5, await fixture.Database.AuditEvents.CountAsync(entry => entry.TargetType == "Server" && entry.TargetId == id));
        await Assert.ThrowsAsync<ValidationFailure>(() =>
            fixture.Management.RemoveGroupAsync(Manager, "archived member", group.Id, group.Version));
    }

    [Fact]
    public async Task StaleUpdateAndMandatoryAuditFailureLeaveCommittedStateUnchanged()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        var id = await fixture.Management.RegisterAsync(Manager, "register", Input());
        var server = await fixture.Database.Servers.SingleAsync();
        var stale = server.Version;
        await fixture.Management.EditAsync(Manager, "winner", id, stale, Input() with { DisplayName = "Winner" });
        await Assert.ThrowsAsync<ValidationFailure>(() => fixture.Management.EditAsync(Manager, "stale", id,
            stale, Input() with { DisplayName = "Stale" }));
        Assert.Equal("Winner", server.DisplayName);

        await fixture.Database.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectAudit BEFORE INSERT ON AuditEvents
            BEGIN SELECT RAISE(ABORT, 'test audit failure'); END;
            """);
        await Assert.ThrowsAsync<ValidationFailure>(() =>
            fixture.Management.RegisterAsync(Manager, "rollback", Input("other.example.invalid")));
        fixture.Database.ChangeTracker.Clear();
        Assert.Single(await fixture.Database.Servers.ToListAsync());
        Assert.Equal(2, await fixture.Database.AuditEvents.CountAsync());
    }

    [Fact]
    public async Task CsvPreviewHandlesQuotedUtf8AndIdentifiesInvalidAndDuplicateRows()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        var rows = await ReadCsvAsync(fixture, """"
            lab,LAB.example.invalid,"Lab, Çalışma",Test,,"Quoted ""text"""
            other,lab.example.invalid.,Duplicate,Test,,
            bad,https://lab.example.invalid,Bad,Test,,
            """");
        Assert.Equal("Lab, Çalışma", rows[0].Registration?.DisplayName);
        Assert.Equal("Quoted \"text\"", rows[0].Registration?.Description);
        Assert.Contains("Duplicate", rows[1].Error);
        Assert.NotNull(rows[2].Error);
        Assert.Equal(1, await fixture.Management.ImportAsync(Manager, "csv", [rows[0].Registration!]));
        Assert.True((await fixture.Database.Servers.SingleAsync()).IsProtected);
        Assert.Contains(await fixture.Database.AuditEvents.ToListAsync(), entry => entry.Action == "CSV imported");

        await Assert.ThrowsAsync<ValidationFailure>(() => fixture.Management.ImportAsync(Manager, "replay", [rows[0].Registration!]));
        await Assert.ThrowsAsync<ValidationFailure>(() => fixture.Management.ImportAsync(Manager, "forged",
            [Input("new.example.invalid"), Input("https://invalid.example.invalid")]));
        fixture.Database.ChangeTracker.Clear();
        Assert.Equal(1, await fixture.Database.Servers.CountAsync());
    }

    [Fact]
    public async Task CsvRejectsOversizedMalformedAndDuplicateCommit()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        var importer = new CsvServerImport(fixture.Database);
        using var tooBig = new MemoryStream(new byte[CsvServerImport.MaxBytes + 1]);
        await Assert.ThrowsAsync<ValidationFailure>(() => importer.PreviewAsync(tooBig, default));
        await Assert.ThrowsAsync<ValidationFailure>(() => ReadCsvAsync(fixture, "lab,lab.example.invalid,\"invalid,Test,,"));
        await Assert.ThrowsAsync<ValidationFailure>(() => ReadCsvAsync(fixture, "lab,lab.example.invalid,Un\"quoted,Test,,"));
        var tooManyRows = string.Join('\n', Enumerable.Repeat("lab,lab.example.invalid,Lab,Test,,", 1001));
        await Assert.ThrowsAsync<ValidationFailure>(() => ReadCsvAsync(fixture, tooManyRows));
        using var wrongHeader = new MemoryStream("Hostname,Address"u8.ToArray());
        await Assert.ThrowsAsync<ValidationFailure>(() => importer.PreviewAsync(wrongHeader, default));
        await Assert.ThrowsAsync<ValidationFailure>(() => fixture.Management.ImportAsync(Manager, "duplicate", [Input(), Input()]));
        fixture.Database.ChangeTracker.Clear();
        Assert.Empty(await fixture.Database.Servers.ToListAsync());
    }

    [Fact]
    public async Task MigrationPreservesInitialRecordAndProtectionWithoutInventingAnAddress()
    {
        await using var fixture = await DatabaseFixture.OpenAsync(migrate: false);
        var migrations = fixture.Database.GetService<IMigrator>();
        await migrations.MigrateAsync("20261126120000_Initial");
        await fixture.Database.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Servers (Name, IsProtected) VALUES ({"legacy.example.invalid"}, {true})");
        await migrations.MigrateAsync();

        var server = await fixture.Database.Servers.SingleAsync();
        Assert.Equal("legacy.example.invalid", server.Hostname);
        Assert.Null(server.ManagementAddress);
        Assert.True(server.IsProtected);
        Assert.Equal(ConnectivityStatus.Unknown, server.Connectivity);
    }

    [Fact]
    public async Task SqliteRejectsConcurrentWritesWithAnOutdatedToken()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        var id = await fixture.Management.RegisterAsync(Manager, "register", Input());
        await using var second = new PatchScopeDbContext(new DbContextOptionsBuilder<PatchScopeDbContext>()
            .UseSqlite(fixture.Database.Database.GetDbConnection()).Options);
        var firstCopy = await fixture.Database.Servers.SingleAsync();
        var secondCopy = await second.Servers.SingleAsync();
        await fixture.Management.EditAsync(Manager, "first", id, firstCopy.Version, Input() with { DisplayName = "Winner" });

        secondCopy.Edit(Input() with { DisplayName = "Stale" }, DateTime.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        Assert.Equal("Winner", await fixture.Database.Servers.Select(server => server.DisplayName).SingleAsync());
    }

    [Fact]
    public async Task SampleInitializationIsExplicitlyMarkedAndNeverOverwritesRecords()
    {
        await using var fixture = await DatabaseFixture.OpenAsync();
        await SampleServers.InitializeAsync(fixture.Database);
        var samples = await fixture.Database.Servers.OrderBy(server => server.Id).ToListAsync();
        Assert.Equal(5, samples.Count);
        Assert.All(samples, server =>
        {
            Assert.True(server.IsSample);
            Assert.True(server.IsProtected);
            Assert.Equal(ConnectivityStatus.Unknown, server.Connectivity);
            Assert.EndsWith(".example.invalid", server.ManagementAddress);
        });

        await fixture.Management.EditAsync(Manager, "edit sample", samples[0].Id, samples[0].Version,
            Input(samples[0].ManagementAddress!) with { DisplayName = "Edited sample" });
        await SampleServers.InitializeAsync(fixture.Database);
        Assert.Equal(5, await fixture.Database.Servers.CountAsync());
        Assert.Equal("Edited sample", await fixture.Database.Servers.Where(server => server.Id == samples[0].Id)
            .Select(server => server.DisplayName).SingleAsync());
    }

    private static ServerRegistration Input(string address = "lab.example.invalid") =>
        new("lab", address, "Lab server", ServerEnvironment.Test, null, null, null, null, null);

    private static async Task<IReadOnlyList<ImportRow>> ReadCsvAsync(DatabaseFixture fixture, string content)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(CsvServerImport.Header + "\r\n" + content));
        return await new CsvServerImport(fixture.Database).PreviewAsync(stream, default);
    }

    private sealed class DatabaseFixture(SqliteConnection connection, PatchScopeDbContext database) : IAsyncDisposable
    {
        public PatchScopeDbContext Database { get; } = database;
        public ServerManagementService Management { get; } = new(database, new AuditLog(database));

        public static async Task<DatabaseFixture> OpenAsync(bool migrate = true)
        {
            var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
            await connection.OpenAsync();
            var database = new PatchScopeDbContext(new DbContextOptionsBuilder<PatchScopeDbContext>().UseSqlite(connection).Options);
            if (migrate) await database.Database.MigrateAsync();
            return new DatabaseFixture(connection, database);
        }

        public async ValueTask DisposeAsync()
        {
            await Database.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;
using Xunit;

namespace PatchScope.Tests;

public sealed class FoundationTests
{
    [Fact]
    public async Task InitialMigrationCanRunTwiceAndPersistProtectedServers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var database = OpenDatabase(connection);

        Assert.False(database.Database.HasPendingModelChanges());
        await database.Database.MigrateAsync();
        await database.Database.MigrateAsync();

        database.Servers.Add(new ManagedServer("demo-01.example.invalid"));
        await database.SaveChangesAsync();
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Servers (Name) VALUES ({"demo-02.example.invalid"})");
        database.ChangeTracker.Clear();

        Assert.Collection(await database.Servers.OrderBy(server => server.Id).ToListAsync(),
            server => Assert.True(server.IsProtected),
            server => Assert.True(server.IsProtected));
    }

    [Fact]
    public void NewAndUnknownServersAreDenied()
    {
        var server = new ManagedServer("demo-01.example.invalid");
        Assert.True(server.IsProtected);
        Assert.Throws<InvalidOperationException>(() => PrivilegedOperationPolicy.EnsureAllowed(server));
        Assert.Throws<InvalidOperationException>(() => PrivilegedOperationPolicy.EnsureAllowed(null));
    }

    [Theory]
    [InlineData("Production", null)]
    [InlineData("Production", "Production")]
    [InlineData("Production", "Simulation")]
    [InlineData("Development", null)]
    [InlineData("Development", "Production")]
    [InlineData("Development", "Unknown")]
    [InlineData("Staging", "Simulation")]
    public void UnsupportedStartupConfigurationIsRejected(string environment, string? mode)
    {
        Assert.Throws<InvalidOperationException>(() => RuntimePolicy.RequireSimulation(environment, mode));
    }

    [Fact]
    public async Task SimulationDeniesRealOperationsEvenForAnUnprotectedServer()
    {
        RuntimePolicy.RequireSimulation("Development", "Simulation");
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var database = OpenDatabase(connection);
        await database.Database.MigrateAsync();
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Servers (Name, IsProtected) VALUES ({"demo-01.example.invalid"}, {false})");

        var server = await database.Servers.SingleAsync();
        Assert.False(server.IsProtected);
        Assert.Throws<InvalidOperationException>(() => PrivilegedOperationPolicy.EnsureAllowed(server));
    }

    [Theory]
    [InlineData(".")]
    [InlineData("wwwroot")]
    [InlineData("wwwroot/packages")]
    public void RuntimeStorageCannotOverlapWebRoot(string configuredRoot)
    {
        var contentRoot = AppContext.BaseDirectory;
        var webRoot = Path.Combine(contentRoot, "wwwroot");
        Assert.Throws<InvalidOperationException>(
            () => StoragePaths.ForSimulation(configuredRoot, contentRoot, webRoot));
    }

    private static PatchScopeDbContext OpenDatabase(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<PatchScopeDbContext>().UseSqlite(connection).Options);
}

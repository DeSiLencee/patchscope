using Microsoft.EntityFrameworkCore;
using PatchScope.Core;

namespace PatchScope.Infrastructure;

public static class SampleServers
{
    public static async Task InitializeAsync(PatchScopeDbContext database)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        if (await database.Servers.AnyAsync())
            return;

        foreach (var host in new[] { "LAB-APP-01", "LAB-WEB-01", "LAB-DB-01", "LAB-DC-01", "LAB-TEST-01" })
        {
            database.Servers.Add(ManagedServer.Register(new ServerRegistration(host, host + ".example.invalid",
                host, ServerEnvironment.Test, null, null, null, null, null), DateTime.UtcNow, sample: true));
        }

        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}

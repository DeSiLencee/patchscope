using Microsoft.EntityFrameworkCore;
using PatchScope.Core;

namespace PatchScope.Infrastructure;

public sealed record DashboardMetrics(int Total, int Protected, int Unknown, int Online, int Offline, int Scanned)
{
    public static async Task<DashboardMetrics> ReadAsync(PatchScopeDbContext database) =>
        await database.Servers.Where(server => !server.IsArchived).GroupBy(_ => 1)
            .Select(servers => new DashboardMetrics(
                servers.Count(), servers.Count(server => server.IsProtected),
                servers.Count(server => server.Connectivity == ConnectivityStatus.Unknown),
                servers.Count(server => server.LastScanUtc != null && server.Connectivity == ConnectivityStatus.Online),
                servers.Count(server => server.LastScanUtc != null && server.Connectivity == ConnectivityStatus.Offline),
                servers.Count(server => server.LastScanUtc != null)))
            .SingleOrDefaultAsync() ?? new DashboardMetrics(0, 0, 0, 0, 0, 0);
}

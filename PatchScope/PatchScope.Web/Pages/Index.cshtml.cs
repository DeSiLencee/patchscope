using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;
using PatchScope.Infrastructure.Inventory;

namespace PatchScope.Web.Pages;

[Authorize(Policy = nameof(Permission.ViewServers))]
public sealed class IndexModel(PatchScopeDbContext database, Operator actor, InventoryReadService inventory) : PageModel
{
    public DashboardMetrics Metrics { get; private set; } = null!;
    public InventoryMetrics? Inventory { get; private set; }
    public List<AuditEvent> Recent { get; private set; } = [];
    public bool CanViewAudit => actor.Can(Permission.ViewAuditLogs);

    public async Task OnGetAsync()
    {
        Metrics = await DashboardMetrics.ReadAsync(database);
        if (actor.Can(Permission.ViewSoftwareInventory)) Inventory = await inventory.MetricsAsync();
        if (CanViewAudit)
            Recent = await database.AuditEvents.AsNoTracking()
                .Where(entry => entry.Outcome == "Succeeded" && (entry.TargetType == "Server" || entry.TargetType == "Group"))
                .OrderByDescending(entry => entry.EventId).Take(8).ToListAsync();
    }
}

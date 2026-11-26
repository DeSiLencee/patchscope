using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;
using PatchScope.Infrastructure.Inventory;

namespace PatchScope.Web.Pages.Servers;

[Authorize(Policy = nameof(Permission.ViewServers))]
public sealed class DetailsModel(PatchScopeDbContext database, Operator actor, InventoryReadService inventory) : PageModel
{
    public ManagedServer Server { get; private set; } = null!;
    public List<AuditEvent> Events { get; private set; } = [];
    public bool CanViewInventory => actor.Can(Permission.ViewSoftwareInventory);
    public List<InventoryRow> Inventory { get; private set; } = [];
    public bool CanViewAudit => actor.Can(Permission.ViewAuditLogs);

    public async Task<IActionResult> OnGetAsync(long id)
    {
        var server = await database.Servers.AsNoTracking().Include(item => item.Group).SingleOrDefaultAsync(item => item.Id == id);
        if (server is null) return NotFound();
        Server = server;
        if (CanViewInventory) Inventory = await inventory.ForServerAsync(server);
        if (CanViewAudit)
            Events = await database.AuditEvents.AsNoTracking().Where(entry => entry.TargetType == "Server" && entry.TargetId == id)
                .OrderByDescending(entry => entry.EventId).Take(25).ToListAsync();
        return Page();
    }

    public static string Timestamp(DateTime? value) =>
        value is null || value == DateTime.MinValue ? "Not available" : value.Value.ToString("u");
}

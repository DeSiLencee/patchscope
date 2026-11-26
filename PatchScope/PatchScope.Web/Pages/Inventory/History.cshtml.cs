using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;
using PatchScope.Infrastructure;

namespace PatchScope.Web.Pages.Inventory;

[Authorize(Policy = nameof(Permission.ViewSoftwareInventory))]
public sealed class HistoryModel(PatchScopeDbContext database) : PageModel
{
    public sealed record Summary(InventoryScan Scan, int Count, int Successful);
    public List<Summary> Scans { get; private set; } = [];
    public InventoryScan? Selected { get; private set; }
    public ManagedServer? Server { get; private set; }
    public int Number { get; private set; }
    public bool HasNext { get; private set; }

    public async Task<IActionResult> OnGetAsync(long? id, long? serverId, int number = 1)
    {
        Number = Math.Clamp(number, 1, 100_000);
        if (id is long scanId)
        {
            Selected = await database.InventoryScans.AsNoTracking().Include(item => item.Application).ThenInclude(app => app.Targets)
                .Include(item => item.Targets).ThenInclude(target => target.Server)
                .Include(item => item.Targets).ThenInclude(target => target.Instances)
                .AsSplitQuery().SingleOrDefaultAsync(item => item.Id == scanId);
            return Selected is null ? NotFound() : Page();
        }

        var query = database.InventoryScans.AsNoTracking();
        if (serverId is long targetServer)
        {
            Server = await database.Servers.AsNoTracking().SingleOrDefaultAsync(item => item.Id == targetServer);
            if (Server is null) return NotFound();
            query = query.Where(item => item.Targets.Any(target => target.ServerId == targetServer));
        }

        Scans = await query.Include(item => item.Application).OrderByDescending(item => item.Id)
            .Skip((Number - 1) * 25).Take(26)
            .Select(item => new Summary(item, item.Targets.Count,
                item.Targets.Count(target => target.Outcome == ScanOutcome.Installed ||
                    target.Outcome == ScanOutcome.NotInstalled || target.Outcome == ScanOutcome.MultipleVersionsDetected)))
            .ToListAsync();
        HasNext = Scans.Count > 25;
        if (HasNext) Scans.RemoveAt(25);
        return Page();
    }
}

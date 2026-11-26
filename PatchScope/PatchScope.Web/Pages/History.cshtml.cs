using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web.Pages;

[Authorize(Policy = nameof(Permission.ViewAuditLogs))]
public sealed class HistoryModel(PatchScopeDbContext database) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ActionName { get; set; }
    [BindProperty(SupportsGet = true)] public string? TargetType { get; set; }
    [BindProperty(SupportsGet = true)] public long? TargetId { get; set; }
    [BindProperty(SupportsGet = true)] public int Number { get; set; } = 1;
    public int Pages { get; private set; }
    public List<AuditEvent> Events { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var query = database.AuditEvents.AsNoTracking();
        if (ActionName?.Length is > 0 and <= 64) query = query.Where(entry => entry.Action.Contains(ActionName));
        if (TargetType?.Length is > 0 and <= 32) query = query.Where(entry => entry.TargetType == TargetType);
        if (TargetId is long id) query = query.Where(entry => entry.TargetId == id);
        Pages = Math.Max(1, (int)Math.Ceiling(await query.CountAsync() / 25d));
        Number = Math.Clamp(Number, 1, Pages);
        Events = await query.OrderByDescending(entry => entry.EventId).Skip((Number - 1) * 25).Take(25).ToListAsync();
    }
}

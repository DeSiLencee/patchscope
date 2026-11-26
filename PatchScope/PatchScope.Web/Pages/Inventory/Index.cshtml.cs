using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;
using PatchScope.Infrastructure;
using PatchScope.Infrastructure.Inventory;

namespace PatchScope.Web.Pages.Inventory;

[Authorize(Policy = nameof(Permission.ViewSoftwareInventory))]
public sealed class IndexModel(PatchScopeDbContext database, InventoryReadService read, InventoryScanner scanner,
    Operator actor, AuditLog audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public long? ApplicationId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public long? GroupId { get; set; }
    [BindProperty(SupportsGet = true)] public ServerEnvironment? Environment { get; set; }
    [BindProperty(SupportsGet = true)] public bool? Protected { get; set; }
    [BindProperty(SupportsGet = true)] public ScanOutcome? Outcome { get; set; }
    [BindProperty(SupportsGet = true)] public Assessment? VersionAssessment { get; set; }
    [BindProperty(SupportsGet = true)] public string? Sort { get; set; }
    [BindProperty(SupportsGet = true)] public int Number { get; set; } = 1;
    [BindProperty] public List<long> SelectedIds { get; set; } = [];

    public List<ApplicationDefinition> Apps { get; private set; } = [];
    public List<ServerGroup> Groups { get; private set; } = [];
    public ApplicationDefinition? Application { get; private set; }
    public List<InventoryRow> Rows { get; private set; } = [];
    public List<InventoryRow> Filtered { get; private set; } = [];
    public bool Limited { get; private set; }
    public int Pages { get; private set; } = 1;
    public bool CanScan => actor.Can(Permission.ScanServers);
    public bool CanExport => actor.Can(Permission.ExportInventory);
    private InventoryFilter Filter => new(Search, GroupId, Environment, Protected, Outcome, VersionAssessment);

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostScanAsync()
    {
        if (!await AllowAsync(Permission.ScanServers)) return Forbid();
        if (ModelState.IsValid && ApplicationId is long id)
        {
            try { return RedirectToPage("History", new { id = await scanner.RunAsync(actor, HttpContext.TraceIdentifier, id, SelectedIds) }); }
            catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        }
        else ModelState.AddModelError("", "Select a valid application and servers.");
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostExportAsync()
    {
        if (!await AllowAsync(Permission.ExportInventory)) return Forbid();
        await LoadAsync();
        if (ModelState.IsValid && Application is not null)
        {
            try
            {
                var bytes = await read.ExportAsync(actor, HttpContext.TraceIdentifier, Application, Filter);
                return File(bytes, "text/csv; charset=utf-8", "patchscope-simulation-inventory.csv");
            }
            catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        }
        return Page();
    }

    private async Task<bool> AllowAsync(Permission permission)
    {
        try { await audit.RequireAsync(actor, permission, HttpContext.TraceIdentifier); return true; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private async Task LoadAsync()
    {
        Apps = await database.ApplicationDefinitions.AsNoTracking().OrderBy(app => app.Name).ToListAsync();
        Groups = await database.Groups.AsNoTracking().OrderBy(group => group.Name).ToListAsync();
        ApplicationId ??= Apps.FirstOrDefault(app => app.Enabled)?.Id;
        Application = await database.ApplicationDefinitions.AsNoTracking().Include(app => app.Targets)
            .SingleOrDefaultAsync(app => app.Id == ApplicationId);
        if (Application is null) return;
        var result = await read.ReadAsync(Application, Filter);
        Limited = result.Limited;
        Filtered = result.Rows;
        var ordered = Sort switch
        {
            "last" => Filtered.OrderByDescending(row => row.Latest?.CompletedAtUtc),
            "outcome" => Filtered.OrderBy(row => row.Outcome),
            "assessment" => Filtered.OrderBy(row => row.VersionAssessment),
            "environment" => Filtered.OrderBy(row => row.Server.Environment),
            "name-desc" => Filtered.OrderByDescending(row => row.Server.DisplayName ?? row.Server.Hostname, StringComparer.OrdinalIgnoreCase),
            _ => Filtered.OrderBy(row => row.Server.DisplayName ?? row.Server.Hostname, StringComparer.OrdinalIgnoreCase)
        };
        Pages = Math.Max(1, (Filtered.Count + 24) / 25);
        Number = Math.Clamp(Number, 1, Pages);
        Rows = ordered.ThenBy(row => row.Server.Id).Skip((Number - 1) * 25).Take(25).ToList();
    }

    public Dictionary<string, string> Route(int page) => new()
    {
        ["applicationId"] = ApplicationId?.ToString() ?? "", ["search"] = Search ?? "", ["groupId"] = GroupId?.ToString() ?? "",
        ["environment"] = Environment?.ToString() ?? "", ["protected"] = Protected?.ToString() ?? "",
        ["outcome"] = Outcome?.ToString() ?? "", ["versionAssessment"] = VersionAssessment?.ToString() ?? "",
        ["sort"] = Sort ?? "", ["number"] = page.ToString()
    };
}

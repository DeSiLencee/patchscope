using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web.Pages.Servers;

[Authorize(Policy = nameof(Permission.ManageServers))]
public sealed class AvailabilityModel(PatchScopeDbContext database, ServerManagementService management, Operator actor) : PageModel
{
    [BindProperty] public Guid Version { get; set; }
    [BindProperty] public bool Archive { get; set; }
    [BindProperty] public bool Confirm { get; set; }
    public ManagedServer Server { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, bool archive = false)
    {
        if (!await LoadAsync(id)) return NotFound();
        Archive = archive;
        Version = Server.Version;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id)
    {
        if (!await LoadAsync(id)) return NotFound();
        if (!Confirm) ModelState.AddModelError("", "Confirm the requested change.");
        if (ModelState.IsValid)
        {
            try
            {
                await management.ChangeAvailabilityAsync(actor, HttpContext.TraceIdentifier, id, Version, Archive);
                return RedirectToPage("Details", new { id });
            }
            catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        }
        return Page();
    }

    private async Task<bool> LoadAsync(long id)
    {
        var server = await database.Servers.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && !item.IsArchived);
        if (server is null) return false;
        Server = server;
        return true;
    }
}

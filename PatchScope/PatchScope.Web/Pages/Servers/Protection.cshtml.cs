using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web.Pages.Servers;

[Authorize(Policy = nameof(Permission.ManageProtection))]
public sealed class ProtectionModel(PatchScopeDbContext database, ServerManagementService management, Operator actor) : PageModel
{
    [BindProperty] public ProtectionInput Input { get; set; } = new();
    public ManagedServer Server { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id)
    {
        if (!await LoadAsync(id)) return NotFound();
        Input.Version = Server.Version;
        Input.Protect = !Server.IsProtected;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id)
    {
        if (!await LoadAsync(id)) return NotFound();
        if (!Input.Protect && (!Input.Confirmed || string.IsNullOrWhiteSpace(Input.Reason)))
            ModelState.AddModelError("", "Enter a reason and confirm removal.");
        if (ModelState.IsValid)
        {
            try
            {
                await management.SetProtectionAsync(actor, HttpContext.TraceIdentifier, id, Input.Version,
                    Input.Protect, Input.Reason, Input.Confirmed);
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

    public sealed class ProtectionInput
    {
        public Guid Version { get; set; }
        public bool Protect { get; set; }
        [StringLength(500)] public string? Reason { get; set; }
        public bool Confirmed { get; set; }
    }
}

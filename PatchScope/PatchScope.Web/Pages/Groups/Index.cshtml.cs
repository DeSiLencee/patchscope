using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web.Pages.Groups;

[Authorize(Policy = nameof(Permission.ManageServerGroups))]
public sealed class IndexModel(PatchScopeDbContext database, ServerManagementService management, Operator actor) : PageModel
{
    public sealed record GroupRow(ServerGroup Group, int Members);
    public List<GroupRow> Groups { get; private set; } = [];
    [BindProperty] public GroupInput Input { get; set; } = new();
    public long? EditId { get; private set; }

    public async Task<IActionResult> OnGetAsync(long? id)
    {
        await LoadAsync(id);
        if (id is not null)
        {
            var group = Groups.SingleOrDefault(row => row.Group.Id == id)?.Group;
            if (group is null) return NotFound();
            Input = new GroupInput { Name = group.Name, Description = group.Description, Version = group.Version };
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long? id)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await management.SaveGroupAsync(actor, HttpContext.TraceIdentifier, id, Input.Version,
                    Input.Name, Input.Description);
                return RedirectToPage(new { id = (long?)null });
            }
            catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        }
        await LoadAsync(id);
        return Page();
    }

    public async Task<IActionResult> OnPostRemoveAsync(long id, Guid version)
    {
        try
        {
            await management.RemoveGroupAsync(actor, HttpContext.TraceIdentifier, id, version);
            return RedirectToPage(new { id = (long?)null });
        }
        catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        await LoadAsync(null);
        return Page();
    }

    private async Task LoadAsync(long? id)
    {
        EditId = id;
        Groups = await database.Groups.AsNoTracking().OrderBy(group => group.Name)
            .Select(group => new GroupRow(group, database.Servers.Count(server => server.GroupId == group.Id)))
            .ToListAsync();
    }

    public sealed class GroupInput
    {
        [Required, StringLength(100)] public string Name { get; set; } = "";
        [StringLength(500)] public string? Description { get; set; }
        public Guid Version { get; set; }
    }
}

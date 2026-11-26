using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web.Pages.Servers;

[Authorize(Policy = nameof(Permission.ManageServers))]
public sealed class EditModel(PatchScopeDbContext database, ServerManagementService management, Operator actor) : PageModel
{
    [BindProperty] public ServerInput Input { get; set; } = new();
    public SelectList Groups { get; private set; } = null!;
    public long? ServerId { get; private set; }

    public async Task<IActionResult> OnGetAsync(long? id)
    {
        ServerId = id;
        if (id is not null)
        {
            var server = await database.Servers.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && !item.IsArchived);
            if (server is null) return NotFound();
            Input = new ServerInput
            {
                Hostname = server.Name, ManagementAddress = server.ManagementAddress ?? "",
                DisplayName = server.DisplayName ?? server.Hostname, Environment = server.Environment,
                GroupId = server.GroupId, Description = server.Description,
                OperatingSystem = server.OperatingSystem, OperatingSystemVersion = server.OperatingSystemVersion,
                IpAddress = server.IpAddress, Version = server.Version
            };
        }
        await LoadGroupsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long? id)
    {
        ServerId = id;
        if (ModelState.IsValid)
        {
            try
            {
                var registration = new ServerRegistration(Input.Hostname, Input.ManagementAddress, Input.DisplayName,
                    Input.Environment, Input.GroupId, Input.Description, Input.OperatingSystem,
                    Input.OperatingSystemVersion, Input.IpAddress);

                if (id is long existing)
                    await management.EditAsync(actor, HttpContext.TraceIdentifier, existing, Input.Version, registration);
                else
                    id = await management.RegisterAsync(actor, HttpContext.TraceIdentifier, registration);

                return RedirectToPage("Details", new { id });
            }
            catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        }
        await LoadGroupsAsync();
        return Page();
    }

    private async Task LoadGroupsAsync() =>
        Groups = new SelectList(await database.Groups.AsNoTracking().OrderBy(group => group.Name).ToListAsync(),
            nameof(ServerGroup.Id), nameof(ServerGroup.Name));

    public sealed class ServerInput
    {
        [Required, StringLength(63)] public string Hostname { get; set; } = "";
        [Display(Name = "Management address"), Required, StringLength(254)] public string ManagementAddress { get; set; } = "";
        [Display(Name = "Display name"), Required, StringLength(120)] public string DisplayName { get; set; } = "";
        public ServerEnvironment Environment { get; set; }
        [Display(Name = "Server group")] public long? GroupId { get; set; }
        [StringLength(500)] public string? Description { get; set; }
        [Display(Name = "Operating system"), StringLength(120)] public string? OperatingSystem { get; set; }
        [Display(Name = "Operating system version"), StringLength(80)] public string? OperatingSystemVersion { get; set; }
        [Display(Name = "IP address"), StringLength(45)] public string? IpAddress { get; set; }
        public Guid Version { get; set; }
    }
}

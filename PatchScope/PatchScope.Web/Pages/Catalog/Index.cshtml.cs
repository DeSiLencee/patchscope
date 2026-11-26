using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;
using PatchScope.Infrastructure;
using PatchScope.Infrastructure.Inventory;

namespace PatchScope.Web.Pages.Catalog;

[Authorize(Policy = nameof(Permission.ViewSoftwareInventory))]
public sealed class IndexModel(PatchScopeDbContext database, CatalogService catalog, Operator actor, AuditLog audit) : PageModel
{
    public List<ApplicationDefinition> Applications { get; private set; } = [];
    public ApplicationDefinition? Selected { get; private set; }
    public bool CanEdit => actor.Can(Permission.ManageApplicationCatalog);
    public bool CanTarget => actor.Can(Permission.ManageTargetVersions);
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty] public DefinitionForm Definition { get; set; } = new();
    [BindProperty] public TargetForm Target { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(long? id, bool create = false, long? ruleId = null, bool addRule = false)
    {
        if (create && !await AllowAsync(Permission.ManageApplicationCatalog)) return Forbid();
        if (!await LoadAsync(id)) return NotFound();
        if (Selected is { } app)
        {
            var primary = app.Rules.OrderBy(item => item.Id).FirstOrDefault();
            var rule = addRule ? null : ruleId is null ? primary : app.Rules.SingleOrDefault(item => item.Id == ruleId);
            if (!addRule && ruleId is not null && rule is null) return NotFound();
            Definition = new DefinitionForm
            {
                Name = app.Name, Publisher = app.Publisher, Description = app.Description, Category = app.Category,
                Strategy = app.Strategy, RuleName = rule?.DisplayName, RulePublisher = rule?.Publisher,
                ProductIdentifier = rule?.ProductIdentifier, Source = rule?.Source ?? DetectionSource.Uninstall64,
                Architecture = rule?.Architecture ?? Architecture.Any, Version = app.Version,
                RuleId = rule?.Id, AddRule = addRule
            };
            Target.Product = primary?.DisplayName;
            Target.Publisher = primary?.Publisher;
            Target.Version = app.Version;
        }
        return Page();
    }

    public Task<IActionResult> OnPostSaveAsync(long? id) => MutateAsync(id, Permission.ManageApplicationCatalog, async () =>
        await catalog.SaveAsync(actor, HttpContext.TraceIdentifier, id, Definition.Version,
            new CatalogInput(Definition.Name!, Definition.Publisher!, Definition.Description, Definition.Category,
                Definition.Strategy, Definition.RuleName!, Definition.RulePublisher!, Definition.ProductIdentifier,
                Definition.Source, Definition.Architecture, Definition.RuleId, Definition.AddRule)));

    public Task<IActionResult> OnPostDisableAsync(long id, Guid version) => MutateAsync(id, Permission.ManageApplicationCatalog, async () =>
    {
        await catalog.DisableAsync(actor, HttpContext.TraceIdentifier, id, version);
        return id;
    });

    public Task<IActionResult> OnPostTargetAsync(long id) => MutateAsync(id, Permission.ManageTargetVersions, async () =>
    {
        await catalog.SetTargetAsync(actor, HttpContext.TraceIdentifier, id, Target.Version,
            new TargetInput(Target.Product!, Target.Publisher!, Target.RawVersion!, Target.ReleaseTrack, Target.Architecture));
        return id;
    });

    private async Task<IActionResult> MutateAsync(long? id, Permission permission, Func<Task<long>> action)
    {
        if (!await AllowAsync(permission)) return Forbid();
        if (ModelState.IsValid)
        {
            try { return RedirectToPage(new { id = await action() }); }
            catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        }
        if (!await LoadAsync(id)) return NotFound();
        return Page();
    }

    private async Task<bool> AllowAsync(Permission permission)
    {
        try { await audit.RequireAsync(actor, permission, HttpContext.TraceIdentifier); return true; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private async Task<bool> LoadAsync(long? id)
    {
        var query = database.ApplicationDefinitions.AsNoTracking();
        if (Search is { Length: > 0 and <= 120 })
        {
            var term = Search.ToUpperInvariant();
            query = query.Where(item => item.Name.ToUpper().Contains(term) || item.Publisher.ToUpper().Contains(term));
        }
        Applications = await query.OrderBy(item => item.Name).Take(201).ToListAsync();
        Selected = id is null ? null : await database.ApplicationDefinitions.AsNoTracking()
            .Include(item => item.Rules).Include(item => item.Targets).AsSplitQuery().SingleOrDefaultAsync(item => item.Id == id);
        return id is null || Selected is not null;
    }

    public sealed class DefinitionForm
    {
        public string? Name { get; set; }
        public string? Publisher { get; set; }
        public string? Description { get; set; }
        public ApplicationCategory Category { get; set; }
        public VersionStrategy Strategy { get; set; }
        public string? RuleName { get; set; }
        public string? RulePublisher { get; set; }
        public string? ProductIdentifier { get; set; }
        public DetectionSource Source { get; set; }
        public Architecture Architecture { get; set; }
        public Guid Version { get; set; }
        public long? RuleId { get; set; }
        public bool AddRule { get; set; }
    }

    public sealed class TargetForm
    {
        public string? Product { get; set; }
        public string? Publisher { get; set; }
        public string? RawVersion { get; set; }
        public int ReleaseTrack { get; set; }
        public Architecture Architecture { get; set; }
        public Guid Version { get; set; }
    }
}

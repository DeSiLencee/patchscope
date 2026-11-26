using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PatchScope.Web.Pages;

public sealed class ModuleModel : PageModel
{
    public string Title { get; private set; } = "";

    public IActionResult OnGet(string section)
    {
        var module = Sections.All.SingleOrDefault(
            candidate => string.Equals(section, candidate.Slug, StringComparison.OrdinalIgnoreCase));
        if (module is null)
        {
            return NotFound();
        }

        if (module.Slug == "software-inventory") return RedirectToPage("/Inventory/Index");
        if (module.Slug == "servers") return RedirectToPage("/Servers/Index");
        if (module.Slug == "history-logs") return RedirectToPage("/History");
        Title = module.Title;
        return Page();
    }
}

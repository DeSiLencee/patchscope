using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web.Pages.Servers;

[Authorize(Policy = nameof(Permission.ImportServers))]
public sealed class ImportModel(CsvServerImport importer, ImportPreviews previews,
    ServerManagementService management, Operator actor, IDataProtectionProvider protection) : PageModel
{
    private const string Cookie = "PatchScope.ImportSession";
    [BindProperty] public IFormFile? FileUpload { get; set; }
    public IReadOnlyList<ImportRow> Rows { get; private set; } = [];
    public Guid? PreviewToken { get; private set; }
    [TempData] public string? Result { get; set; }

    public FileContentResult OnGetTemplate() => File(Encoding.UTF8.GetBytes(
        CsvServerImport.Header + "\r\nLAB-APP-01,lab-app-01.example.invalid,Lab Application,Test,,Fictional example\r\n"),
        "text/csv; charset=utf-8", "patchscope-servers.csv");

    public async Task<IActionResult> OnPostPreviewAsync()
    {
        if (FileUpload is null || FileUpload.Length is < 1 or > CsvServerImport.MaxBytes)
        {
            ModelState.AddModelError("", "Choose a UTF-8 CSV file no larger than 1 MB.");
            return Page();
        }

        try
        {
            await using var stream = FileUpload.OpenReadStream();
            Rows = await importer.PreviewAsync(stream, HttpContext.RequestAborted);
            var registrations = Rows.Select(row => row.Registration).OfType<ServerRegistration>().ToArray();
            if (registrations.Length > 0)
                PreviewToken = previews.Store(actor.Identifier, GetSession(create: true)!.Value, registrations);
        }
        catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        return Page();
    }

    public async Task<IActionResult> OnPostCommitAsync(Guid previewToken, bool confirmed)
    {
        if (!confirmed || !ModelState.IsValid || GetSession(create: false) is not Guid session ||
            previews.Consume(previewToken, actor.Identifier, session) is not { } registrations)
        {
            ModelState.AddModelError("", "Confirm a valid preview from this browser session. Preview again if it expired.");
            return Page();
        }

        try
        {
            var count = await management.ImportAsync(actor, HttpContext.TraceIdentifier, registrations);
            Result = $"Imported {count} protected server record(s).";
            return RedirectToPage();
        }
        catch (ValidationFailure error) { ModelState.AddModelError("", error.Message); }
        return Page();
    }

    private Guid? GetSession(bool create)
    {
        var protector = protection.CreateProtector("PatchScope.ServerImport.Session");
        if (Request.Cookies.TryGetValue(Cookie, out var cookie))
        {
            try
            {
                if (Guid.TryParse(protector.Unprotect(cookie), out var existing))
                    return existing;
            }
            catch (System.Security.Cryptography.CryptographicException) { }
        }
        if (!create) return null;

        var session = Guid.NewGuid();
        Response.Cookies.Append(Cookie, protector.Protect(session.ToString()), new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = Request.IsHttps, Path = "/servers/import",
            IsEssential = true
        });
        return session;
    }
}

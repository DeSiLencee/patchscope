namespace PatchScope.Web.Pages;

internal sealed record Section(string Slug, string Title);

internal static class Sections
{
    public static IReadOnlyList<Section> All { get; } =
    [
        new("servers", "Servers"),
        new("software-inventory", "Software Inventory"),
        new("package-repository", "Package Repository"),
        new("deployments", "Deployments"),
        new("restart-management", "Restart Management"),
        new("history-logs", "History & Logs"),
        new("reports", "Reports"),
        new("settings", "Settings")
    ];
}

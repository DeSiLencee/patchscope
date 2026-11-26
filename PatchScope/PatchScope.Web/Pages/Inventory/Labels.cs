using System.Text.RegularExpressions;

namespace PatchScope.Web.Pages.Inventory;

internal static partial class Labels
{
    [GeneratedRegex("(?<=[a-z])(?=[A-Z])", RegexOptions.CultureInvariant)]
    private static partial Regex WordBoundary();

    public static string Text<T>(T value) where T : struct, Enum => WordBoundary().Replace(value.ToString(), " ");
}

using System.Globalization;
using System.Text.RegularExpressions;

namespace PatchScope.Core.Inventory;

public static class InventoryVersions
{
    private static readonly Regex Legacy = new(@"\A(?:1\.(?<major>[0-9]+)\.0_|(?<major>[0-9]+)u)(?<update>[0-9]+)(?:-b(?<build>[0-9]+))?\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);

    public sealed record Parsed(int[] Parts)
    {
        public int Track => Parts[0];
        public string Normalized => string.Join(".", Parts);
    }

    public static Parsed? Parse(string? raw, VersionStrategy strategy)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 64 || !Enum.IsDefined(strategy))
            return null;

        var value = raw.Trim();
        if (strategy == VersionStrategy.Java && Legacy.Match(value) is { Success: true } match)
        {
            return Number(match.Groups["major"].Value, out var major) && major is >= 1 and <= 8 &&
                Number(match.Groups["update"].Value, out var update) &&
                Number(match.Groups["build"].Success ? match.Groups["build"].Value : "0", out var build)
                ? new Parsed([major, 0, update, 0, build]) : null;
        }

        var chunks = value.Split('+');
        var parts = chunks[0].Split('.');
        if (chunks.Length > 2 || (strategy != VersionStrategy.Java && chunks.Length != 1) ||
            parts.Length > 4 || (strategy == VersionStrategy.Browser && parts.Length != 4))
            return null;

        var numbers = new int[5];
        for (var i = 0; i < parts.Length; i++)
            if (!Number(parts[i], out numbers[i]))
                return null;

        if ((strategy == VersionStrategy.Java && numbers[0] < 9) ||
            (chunks.Length == 2 && !Number(chunks[1], out numbers[4])))
            return null;
        return new Parsed(numbers);
    }

    public static Assessment Assess(InstalledSoftwareInstance item, ApplicationDefinition app)
    {
        if (app.Targets.Count == 0)
            return Assessment.TargetNotConfigured;
        if (string.IsNullOrWhiteSpace(item.RawVersion))
            return Assessment.Unknown;
        if (Parse(item.RawVersion, app.Strategy) is not { } version)
            return Assessment.UnsupportedVersionFormat;

        var target = app.Targets.Where(target =>
                string.Equals(target.Product, item.Product, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(target.Publisher, item.Publisher, StringComparison.OrdinalIgnoreCase) &&
                (target.ReleaseTrack == 0 || target.ReleaseTrack == version.Track) &&
                (target.Architecture == Architecture.Any || target.Architecture == item.Architecture))
            .OrderByDescending(target => target.ReleaseTrack != 0)
            .ThenByDescending(target => target.Architecture != Architecture.Any)
            .FirstOrDefault();

        if (target is null)
            return Assessment.NotApplicable;
        if (Parse(target.RawVersion, app.Strategy) is not { } required)
            return Assessment.UnsupportedVersionFormat;

        for (var i = 0; i < version.Parts.Length; i++)
        {
            if (version.Parts[i] < required.Parts[i]) return Assessment.BelowTarget;
            if (version.Parts[i] > required.Parts[i]) return Assessment.AboveTarget;
        }
        return Assessment.TargetMatch;
    }

    private static bool Number(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}

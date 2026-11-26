namespace PatchScope.Core.Inventory;

public sealed record CatalogInput(string Name, string Publisher, string? Description, ApplicationCategory Category,
    VersionStrategy Strategy, string RuleName, string RulePublisher, string? ProductIdentifier,
    DetectionSource Source, Architecture Architecture, long? RuleId = null, bool AddRule = false)
{
    public CatalogInput Validate()
    {
        if (!Enum.IsDefined(Category) || !Enum.IsDefined(Strategy) || !Enum.IsDefined(Source) ||
            !Enum.IsDefined(Architecture) || (RuleId.HasValue && AddRule))
            throw new ValidationFailure("Select valid catalog, version and detection options.");

        var identifier = ServerRegistration.Optional(ProductIdentifier, 80, "Product identifier");
        if (identifier is not null && !identifier.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '{' or '}'))
            throw new ValidationFailure("Use a literal product identifier.");

        return this with
        {
            Name = Literal(Name, "Application name"),
            Publisher = Literal(Publisher, "Publisher"),
            Description = ServerRegistration.Optional(Description, 500, "Description"),
            RuleName = Literal(RuleName, "Detection display name"),
            RulePublisher = Literal(RulePublisher, "Detection publisher"),
            ProductIdentifier = identifier
        };
    }

    public static string Literal(string value, string field)
    {
        var text = ServerRegistration.Required(value, 120, field);
        if (!text.All(c => char.IsLetterOrDigit(c) || c is ' ' or '.' or '-' or '_' or '(' or ')' or '+' or ',' or '&'))
            throw new ValidationFailure($"{field} must contain literal product text.");
        return text;
    }
}

public sealed record TargetInput(string Product, string Publisher, string RawVersion, int ReleaseTrack, Architecture Architecture);

namespace PatchScope.Core;

public sealed class ServerGroup
{
    private ServerGroup() { }

    public ServerGroup(string? name, string? description, DateTime now)
    {
        CreatedAtUtc = now;
        Edit(name, description, now);
    }

    public long Id { get; private set; }
    public string Name { get; private set; } = "";
    public string NormalizedName { get; private set; } = "";
    public string? Description { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public Guid Version { get; private set; }

    public void Edit(string? name, string? description, DateTime now)
    {
        Name = ServerRegistration.Required(name, 100, "Group name");
        if (Name.Any(char.IsControl))
            throw new ValidationFailure("Enter a single-line group name.");
        NormalizedName = Name.ToUpperInvariant();
        Description = ServerRegistration.Optional(description, 500, "Description");
        UpdatedAtUtc = now;
        Version = Guid.NewGuid();
    }
}

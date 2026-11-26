namespace PatchScope.Core;

public sealed class ManagedServer
{
    // Retained for records and callers from the initial schema.
    public ManagedServer(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    public long Id { get; private set; }
    public string Name { get; private set; }
    public string Hostname => Name;
    public string? ManagementAddress { get; private set; }
    public string? DisplayName { get; private set; }
    public string? Description { get; private set; }
    public ServerEnvironment Environment { get; private set; }
    public long? GroupId { get; private set; }
    public ServerGroup? Group { get; private set; }
    public string? OperatingSystem { get; private set; }
    public string? OperatingSystemVersion { get; private set; }
    public string? IpAddress { get; private set; }
    public bool IsProtected { get; private set; } = true;
    public string? ProtectionReason { get; private set; }
    public bool IsEnabled { get; private set; } = true;
    public bool IsArchived { get; private set; }
    public bool IsSample { get; private set; }
    public ConnectivityStatus Connectivity { get; private set; }
    public DateTime? LastScanUtc { get; private set; }
    public DateTime? LastSuccessfulConnectionUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public Guid Version { get; private set; }

    public static ManagedServer Register(ServerRegistration input, DateTime now, bool sample = false)
    {
        var server = new ManagedServer("new") { CreatedAtUtc = now, IsSample = sample };
        server.Edit(input, now);
        return server;
    }

    public void Edit(ServerRegistration input, DateTime now)
    {
        input = ServerRegistration.Validate(input);
        Name = input.Hostname;
        ManagementAddress = input.ManagementAddress;
        DisplayName = input.DisplayName;
        Description = input.Description;
        Environment = input.Environment;
        GroupId = input.GroupId;
        OperatingSystem = input.OperatingSystem;
        OperatingSystemVersion = input.OperatingSystemVersion;
        IpAddress = input.IpAddress;
        Touch(now);
    }

    public void SetProtection(bool protect, string? reason, bool confirmed, DateTime now)
    {
        if (!protect && !confirmed)
            throw new ValidationFailure("Confirm that you intend to remove protection.");
        ProtectionReason = protect ? ServerRegistration.Optional(reason, 500, "Reason")
            : ServerRegistration.Required(reason, 500, "Reason");
        IsProtected = protect;
        Touch(now);
    }

    public void Disable(DateTime now)
    {
        IsEnabled = false;
        Touch(now);
    }

    public void Archive(DateTime now)
    {
        IsArchived = true;
        Disable(now);
    }

    private void Touch(DateTime now)
    {
        UpdatedAtUtc = now;
        Version = Guid.NewGuid();
    }
}

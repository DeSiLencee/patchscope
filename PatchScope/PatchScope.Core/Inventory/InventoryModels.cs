namespace PatchScope.Core.Inventory;

public enum ApplicationCategory { Runtime, Development, Browser, Other }
public enum VersionStrategy { Numeric, Browser, Java }
public enum DetectionSource { Uninstall32, Uninstall64, ApprovedExecutableVersion }
public enum Architecture { Any, X86, X64, Arm64 }
public enum ScanStatus { Pending, Running, Completed, PartiallyCompleted, Failed, Cancelled }
public enum ScanOutcome { NotScanned, Installed, NotInstalled, MultipleVersionsDetected, Unreachable, AccessDenied, ScanFailed, IncompleteDetection, Unknown }
public enum ResultProvenance { Simulation, WindowsRemoteInventory }
public enum DetectionCoverage { None, Partial, ConfiguredRules }
public enum Assessment { TargetMatch, BelowTarget, AboveTarget, TargetMismatch, TargetNotConfigured, NotApplicable, Unknown, UnsupportedVersionFormat }

public sealed class ApplicationDefinition
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string? Description { get; set; }
    public ApplicationCategory Category { get; set; }
    public bool Enabled { get; set; }
    public bool BuiltIn { get; set; }
    public VersionStrategy Strategy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid Version { get; set; }
    public List<ApplicationDetectionRule> Rules { get; set; } = [];
    public List<ApplicationTargetVersion> Targets { get; set; } = [];
}

public sealed class ApplicationDetectionRule
{
    public long Id { get; set; }
    public long ApplicationId { get; set; }
    public string DisplayName { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string? ProductIdentifier { get; set; }
    public DetectionSource Source { get; set; }
    public Architecture Architecture { get; set; }
}

public sealed class ApplicationTargetVersion
{
    public long Id { get; set; }
    public long ApplicationId { get; set; }
    public string Product { get; set; } = "";
    public string Publisher { get; set; } = "";
    public int ReleaseTrack { get; set; }
    public Architecture Architecture { get; set; }
    public string RawVersion { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class InventoryScan
{
    public long Id { get; set; }
    public long ApplicationId { get; set; }
    public ApplicationDefinition Application { get; set; } = null!;
    public string RequestedBy { get; set; } = "";
    public string CorrelationId { get; set; } = "";
    public DateTime RequestedAtUtc { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public ScanStatus Status { get; set; }
    public ResultProvenance Provenance { get; set; }
    public List<InventoryScanTarget> Targets { get; set; } = [];
}

public sealed class InventoryScanTarget
{
    public long Id { get; set; }
    public long ScanId { get; set; }
    public InventoryScan Scan { get; set; } = null!;
    public long ServerId { get; set; }
    public ManagedServer Server { get; set; } = null!;
    public ScanOutcome Outcome { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime CompletedAtUtc { get; set; }
    public DetectionCoverage Coverage { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorDescription { get; set; }
    public List<InstalledSoftwareInstance> Instances { get; set; } = [];
}

public sealed class InstalledSoftwareInstance
{
    public long Id { get; set; }
    public long ServerId { get; set; }
    public long ApplicationId { get; set; }
    public long ScanTargetId { get; set; }
    public string Product { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string RawVersion { get; set; } = "";
    public string? NormalizedVersion { get; set; }
    public Architecture Architecture { get; set; }
    public DetectionSource Source { get; set; }
    public string? InstallationLocation { get; set; }
    public DateTime DetectedAtUtc { get; set; }
    public ResultProvenance Provenance { get; set; }
}

public sealed record InventoryFixture(ScanOutcome Outcome, IReadOnlyList<FixtureInstallation> Installations);
public sealed record FixtureInstallation(string Product, string Publisher, string Version, Architecture Architecture, DetectionSource Source);

public interface ISoftwareInventoryProvider
{
    InventoryFixture Collect(ApplicationDefinition application, long serverId);
}

public static class InventoryOutcomes
{
    public static bool Successful(ScanOutcome outcome) =>
        outcome is ScanOutcome.Installed or ScanOutcome.NotInstalled or ScanOutcome.MultipleVersionsDetected;
}

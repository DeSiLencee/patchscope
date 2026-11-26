using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PatchScope.Core;
using PatchScope.Core.Inventory;
using PatchScope.Infrastructure.Inventory;

namespace PatchScope.Infrastructure;

public sealed class PatchScopeDbContext(DbContextOptions<PatchScopeDbContext> options) : DbContext(options)
{
    public DbSet<ManagedServer> Servers => Set<ManagedServer>();
    public DbSet<ServerGroup> Groups => Set<ServerGroup>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<ApplicationDefinition> ApplicationDefinitions => Set<ApplicationDefinition>();
    public DbSet<ApplicationDetectionRule> ApplicationDetectionRules => Set<ApplicationDetectionRule>();
    public DbSet<ApplicationTargetVersion> ApplicationTargetVersions => Set<ApplicationTargetVersion>();
    public DbSet<InventoryScan> InventoryScans => Set<InventoryScan>();
    public DbSet<InventoryScanTarget> InventoryScanTargets => Set<InventoryScanTarget>();
    public DbSet<InstalledSoftwareInstance> InstalledSoftwareInstances => Set<InstalledSoftwareInstance>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
        builder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => ConfigureModel(modelBuilder);

    internal static void ConfigureModel(ModelBuilder modelBuilder)
    {
        InventoryMapping.Configure(modelBuilder);
        var servers = modelBuilder.Entity<ManagedServer>();
        servers.ToTable("Servers", table =>
        {
            table.HasCheckConstraint("CK_Servers_Registration",
                "ManagementAddress IS NULL OR (length(Name) BETWEEN 1 AND 63 AND length(ManagementAddress) BETWEEN 1 AND 253 AND DisplayName IS NOT NULL AND length(DisplayName) BETWEEN 1 AND 120)");
            table.HasCheckConstraint("CK_Servers_Enums", "Environment BETWEEN 0 AND 4 AND Connectivity BETWEEN 0 AND 4");
            table.HasCheckConstraint("CK_Servers_Fields",
                "(Description IS NULL OR length(Description) <= 500) AND (OperatingSystem IS NULL OR length(OperatingSystem) <= 120) AND (OperatingSystemVersion IS NULL OR length(OperatingSystemVersion) <= 80) AND (IpAddress IS NULL OR length(IpAddress) <= 45) AND (ProtectionReason IS NULL OR length(ProtectionReason) <= 500)");
        });
        servers.HasKey(server => server.Id);
        servers.Ignore(server => server.Hostname);
        servers.Property(server => server.Id).ValueGeneratedOnAdd();
        servers.Property(server => server.Name).HasMaxLength(63).IsRequired();
        servers.Property(server => server.ManagementAddress).HasMaxLength(253).UseCollation("NOCASE");
        servers.Property(server => server.DisplayName).HasMaxLength(120);
        servers.Property(server => server.Description).HasMaxLength(500);
        servers.Property(server => server.OperatingSystem).HasMaxLength(120);
        servers.Property(server => server.OperatingSystemVersion).HasMaxLength(80);
        servers.Property(server => server.IpAddress).HasMaxLength(45);
        servers.Property(server => server.ProtectionReason).HasMaxLength(500);
        servers.Property(server => server.IsProtected).HasDefaultValue(true);
        servers.Property(server => server.IsEnabled).HasDefaultValue(true);
        servers.Property(server => server.Version).HasDefaultValue(Guid.Empty).IsConcurrencyToken();
        servers.Property(server => server.CreatedAtUtc).HasDefaultValue(DateTime.MinValue);
        servers.Property(server => server.UpdatedAtUtc).HasDefaultValue(DateTime.MinValue);
        servers.Property(server => server.LastScanUtc).HasConversion<UtcDateTimeConverter>();
        servers.Property(server => server.LastSuccessfulConnectionUtc).HasConversion<UtcDateTimeConverter>();
        servers.HasIndex(server => server.ManagementAddress).IsUnique();
        servers.HasIndex(server => server.GroupId);
        servers.HasOne(server => server.Group).WithMany().HasForeignKey(server => server.GroupId)
            .OnDelete(DeleteBehavior.Restrict);

        var groups = modelBuilder.Entity<ServerGroup>();
        groups.ToTable("ServerGroups", table => table.HasCheckConstraint("CK_ServerGroups_Fields",
            "length(Name) BETWEEN 1 AND 100 AND (Description IS NULL OR length(Description) <= 500)"));
        groups.HasKey(group => group.Id);
        groups.Property(group => group.Name).HasMaxLength(100).IsRequired();
        groups.Property(group => group.NormalizedName).HasMaxLength(200).IsRequired();
        groups.Property(group => group.Description).HasMaxLength(500);
        groups.Property(group => group.Version).IsConcurrencyToken();
        groups.HasIndex(group => group.NormalizedName).IsUnique();

        var audit = modelBuilder.Entity<AuditEvent>();
        audit.ToTable("AuditEvents");
        audit.HasKey(entry => entry.EventId);
        audit.Property(entry => entry.ActorIdentifier).HasMaxLength(80).IsRequired();
        audit.Property(entry => entry.Action).HasMaxLength(64).IsRequired();
        audit.Property(entry => entry.TargetType).HasMaxLength(32).IsRequired();
        audit.Property(entry => entry.Outcome).HasMaxLength(16).IsRequired();
        audit.Property(entry => entry.Reason).HasMaxLength(500);
        audit.Property(entry => entry.CorrelationId).HasMaxLength(64).IsRequired();
        audit.Property(entry => entry.ChangeDetails).HasMaxLength(256);
        audit.HasIndex(entry => new { entry.TargetType, entry.TargetId, entry.EventId });
    }

    public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}

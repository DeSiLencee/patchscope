using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;

namespace PatchScope.Infrastructure.Inventory;

internal static class InventoryMapping
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ApplicationDefinition>(entity =>
        {
            entity.ToTable("ApplicationDefinitions", table => table.HasCheckConstraint("CK_ApplicationDefinitions_Values", "(length(Name) <= 120) AND (length(Publisher) <= 120) AND (Description IS NULL OR length(Description) <= 500) AND (Category BETWEEN 0 AND 3) AND (Strategy BETWEEN 0 AND 2)"));
            entity.HasKey("Id");
            entity.HasIndex("Name").IsUnique();
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
            entity.Property(item => item.Name).HasMaxLength(120).IsRequired().UseCollation("NOCASE");
            entity.Property(item => item.Publisher).HasMaxLength(120).IsRequired();
            entity.Property(item => item.Description).HasMaxLength(500);
            entity.Property(item => item.Version).IsConcurrencyToken();
        });
        modelBuilder.Entity<ApplicationDetectionRule>(entity =>
        {
            entity.ToTable("ApplicationDetectionRules", table => table.HasCheckConstraint("CK_ApplicationDetectionRules_Values", "(length(DisplayName) <= 120) AND (length(Publisher) <= 120) AND (ProductIdentifier IS NULL OR length(ProductIdentifier) <= 80) AND (Source BETWEEN 0 AND 2) AND (Architecture BETWEEN 0 AND 3)"));
            entity.HasKey("Id");
            entity.HasIndex("ApplicationId");
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
            entity.Property(item => item.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(item => item.Publisher).HasMaxLength(120).IsRequired();
            entity.Property(item => item.ProductIdentifier).HasMaxLength(80);
        });
        modelBuilder.Entity<ApplicationTargetVersion>(entity =>
        {
            entity.ToTable("ApplicationTargetVersions", table => table.HasCheckConstraint("CK_ApplicationTargetVersions_Values", "(length(Product) <= 120) AND (length(Publisher) <= 120) AND (Architecture BETWEEN 0 AND 3) AND (length(RawVersion) <= 64)"));
            entity.HasKey("Id");
            entity.HasIndex("ApplicationId", "Product", "Publisher", "ReleaseTrack", "Architecture").IsUnique();
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
            entity.Property(item => item.Product).HasMaxLength(120).IsRequired().UseCollation("NOCASE");
            entity.Property(item => item.Publisher).HasMaxLength(120).IsRequired().UseCollation("NOCASE");
            entity.Property(item => item.RawVersion).HasMaxLength(64).IsRequired();
        });
        modelBuilder.Entity<InventoryScan>(entity =>
        {
            entity.ToTable("InventoryScans", table => table.HasCheckConstraint("CK_InventoryScans_Values", "(length(RequestedBy) <= 80) AND (length(CorrelationId) <= 64) AND (Status BETWEEN 0 AND 5) AND (Provenance BETWEEN 0 AND 1)"));
            entity.HasKey("Id");
            entity.HasIndex("ApplicationId");
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
            entity.Property(item => item.RequestedBy).HasMaxLength(80).IsRequired();
            entity.Property(item => item.CorrelationId).HasMaxLength(64).IsRequired();
        });
        modelBuilder.Entity<InventoryScanTarget>(entity =>
        {
            entity.ToTable("InventoryScanTargets", table => table.HasCheckConstraint("CK_InventoryScanTargets_Values", "(Outcome BETWEEN 0 AND 8) AND (Coverage BETWEEN 0 AND 2) AND (ErrorCode IS NULL OR length(ErrorCode) <= 40) AND (ErrorDescription IS NULL OR length(ErrorDescription) <= 160)"));
            entity.HasKey("Id");
            entity.HasIndex("ScanId", "ServerId").IsUnique();
            entity.HasIndex("ServerId");
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
            entity.Property(item => item.ErrorCode).HasMaxLength(40);
            entity.Property(item => item.ErrorDescription).HasMaxLength(160);
        });
        modelBuilder.Entity<InstalledSoftwareInstance>(entity =>
        {
            entity.ToTable("InstalledSoftwareInstances", table => table.HasCheckConstraint("CK_InstalledSoftwareInstances_Values", "(length(Product) <= 120) AND (length(Publisher) <= 120) AND (length(RawVersion) <= 64) AND (NormalizedVersion IS NULL OR length(NormalizedVersion) <= 80) AND (Architecture BETWEEN 0 AND 3) AND (Source BETWEEN 0 AND 2) AND (InstallationLocation IS NULL OR length(InstallationLocation) <= 260) AND (Provenance BETWEEN 0 AND 1)"));
            entity.HasKey("Id");
            entity.HasIndex("ScanTargetId");
            entity.HasIndex("ApplicationId");
            entity.HasIndex("ServerId");
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
            entity.Property(item => item.Product).HasMaxLength(120).IsRequired();
            entity.Property(item => item.Publisher).HasMaxLength(120).IsRequired();
            entity.Property(item => item.RawVersion).HasMaxLength(64).IsRequired();
            entity.Property(item => item.NormalizedVersion).HasMaxLength(80);
            entity.Property(item => item.InstallationLocation).HasMaxLength(260);
        });
        modelBuilder.Entity<ApplicationDetectionRule>().HasOne<ApplicationDefinition>().WithMany(item => item.Rules).HasForeignKey(item => item.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ApplicationTargetVersion>().HasOne<ApplicationDefinition>().WithMany(item => item.Targets).HasForeignKey(item => item.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<InventoryScan>().HasOne<ApplicationDefinition>(item => item.Application).WithMany().HasForeignKey(item => item.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<InventoryScanTarget>().HasOne<InventoryScan>(item => item.Scan).WithMany(item => item.Targets).HasForeignKey(item => item.ScanId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<InventoryScanTarget>().HasOne<ManagedServer>(item => item.Server).WithMany().HasForeignKey(item => item.ServerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<InstalledSoftwareInstance>().HasOne<InventoryScanTarget>().WithMany(item => item.Instances).HasForeignKey(item => item.ScanTargetId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<InstalledSoftwareInstance>().HasOne<ManagedServer>().WithMany().HasForeignKey(item => item.ServerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<InstalledSoftwareInstance>().HasOne<ApplicationDefinition>().WithMany().HasForeignKey(item => item.ApplicationId).OnDelete(DeleteBehavior.Restrict);
    }
}

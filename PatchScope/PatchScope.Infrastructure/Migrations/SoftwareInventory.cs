using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PatchScope.Infrastructure.Migrations;

[DbContext(typeof(PatchScopeDbContext))]
[Migration("20261126140000_SoftwareInventory")]
public sealed class SoftwareInventory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE ApplicationDefinitions (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Name TEXT NOT NULL COLLATE NOCASE,
            Publisher TEXT NOT NULL,
            Description TEXT,
            Category INTEGER NOT NULL,
            Enabled INTEGER NOT NULL,
            BuiltIn INTEGER NOT NULL,
            Strategy INTEGER NOT NULL,
            CreatedAtUtc TEXT NOT NULL,
            UpdatedAtUtc TEXT NOT NULL,
            Version TEXT NOT NULL,
            CONSTRAINT CK_ApplicationDefinitions_Values CHECK ((length(Name) <= 120) AND (length(Publisher) <= 120) AND (Description IS NULL OR length(Description) <= 500) AND (Category BETWEEN 0 AND 3) AND (Strategy BETWEEN 0 AND 2))
        );
        CREATE UNIQUE INDEX IX_ApplicationDefinitions_Name ON ApplicationDefinitions (Name);
        CREATE TABLE ApplicationDetectionRules (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ApplicationId INTEGER NOT NULL,
            DisplayName TEXT NOT NULL,
            Publisher TEXT NOT NULL,
            ProductIdentifier TEXT,
            Source INTEGER NOT NULL,
            Architecture INTEGER NOT NULL,
            FOREIGN KEY (ApplicationId) REFERENCES ApplicationDefinitions(Id) ON DELETE RESTRICT,
            CONSTRAINT CK_ApplicationDetectionRules_Values CHECK ((length(DisplayName) <= 120) AND (length(Publisher) <= 120) AND (ProductIdentifier IS NULL OR length(ProductIdentifier) <= 80) AND (Source BETWEEN 0 AND 2) AND (Architecture BETWEEN 0 AND 3))
        );
        CREATE INDEX IX_ApplicationDetectionRules_ApplicationId ON ApplicationDetectionRules (ApplicationId);
        CREATE TABLE ApplicationTargetVersions (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ApplicationId INTEGER NOT NULL,
            Product TEXT NOT NULL COLLATE NOCASE,
            Publisher TEXT NOT NULL COLLATE NOCASE,
            ReleaseTrack INTEGER NOT NULL,
            Architecture INTEGER NOT NULL,
            RawVersion TEXT NOT NULL,
            UpdatedAtUtc TEXT NOT NULL,
            FOREIGN KEY (ApplicationId) REFERENCES ApplicationDefinitions(Id) ON DELETE RESTRICT,
            CONSTRAINT CK_ApplicationTargetVersions_Values CHECK ((length(Product) <= 120) AND (length(Publisher) <= 120) AND (Architecture BETWEEN 0 AND 3) AND (length(RawVersion) <= 64))
        );
        CREATE UNIQUE INDEX IX_ApplicationTargetVersions_ApplicationId_Product_Publisher_ReleaseTrack_Architecture ON ApplicationTargetVersions (ApplicationId, Product, Publisher, ReleaseTrack, Architecture);
        CREATE TABLE InventoryScans (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ApplicationId INTEGER NOT NULL,
            RequestedBy TEXT NOT NULL,
            CorrelationId TEXT NOT NULL,
            RequestedAtUtc TEXT NOT NULL,
            StartedAtUtc TEXT,
            CompletedAtUtc TEXT,
            Status INTEGER NOT NULL,
            Provenance INTEGER NOT NULL,
            FOREIGN KEY (ApplicationId) REFERENCES ApplicationDefinitions(Id) ON DELETE RESTRICT,
            CONSTRAINT CK_InventoryScans_Values CHECK ((length(RequestedBy) <= 80) AND (length(CorrelationId) <= 64) AND (Status BETWEEN 0 AND 5) AND (Provenance BETWEEN 0 AND 1))
        );
        CREATE INDEX IX_InventoryScans_ApplicationId ON InventoryScans (ApplicationId);
        CREATE TABLE InventoryScanTargets (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ScanId INTEGER NOT NULL,
            ServerId INTEGER NOT NULL,
            Outcome INTEGER NOT NULL,
            StartedAtUtc TEXT NOT NULL,
            CompletedAtUtc TEXT NOT NULL,
            Coverage INTEGER NOT NULL,
            ErrorCode TEXT,
            ErrorDescription TEXT,
            FOREIGN KEY (ScanId) REFERENCES InventoryScans(Id) ON DELETE RESTRICT,
            FOREIGN KEY (ServerId) REFERENCES Servers(Id) ON DELETE RESTRICT,
            CONSTRAINT CK_InventoryScanTargets_Values CHECK ((Outcome BETWEEN 0 AND 8) AND (Coverage BETWEEN 0 AND 2) AND (ErrorCode IS NULL OR length(ErrorCode) <= 40) AND (ErrorDescription IS NULL OR length(ErrorDescription) <= 160))
        );
        CREATE UNIQUE INDEX IX_InventoryScanTargets_ScanId_ServerId ON InventoryScanTargets (ScanId, ServerId);
        CREATE INDEX IX_InventoryScanTargets_ServerId ON InventoryScanTargets (ServerId);
        CREATE TABLE InstalledSoftwareInstances (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ServerId INTEGER NOT NULL,
            ApplicationId INTEGER NOT NULL,
            ScanTargetId INTEGER NOT NULL,
            Product TEXT NOT NULL,
            Publisher TEXT NOT NULL,
            RawVersion TEXT NOT NULL,
            NormalizedVersion TEXT,
            Architecture INTEGER NOT NULL,
            Source INTEGER NOT NULL,
            InstallationLocation TEXT,
            DetectedAtUtc TEXT NOT NULL,
            Provenance INTEGER NOT NULL,
            FOREIGN KEY (ScanTargetId) REFERENCES InventoryScanTargets(Id) ON DELETE RESTRICT,
            FOREIGN KEY (ServerId) REFERENCES Servers(Id) ON DELETE RESTRICT,
            FOREIGN KEY (ApplicationId) REFERENCES ApplicationDefinitions(Id) ON DELETE RESTRICT,
            CONSTRAINT CK_InstalledSoftwareInstances_Values CHECK ((length(Product) <= 120) AND (length(Publisher) <= 120) AND (length(RawVersion) <= 64) AND (NormalizedVersion IS NULL OR length(NormalizedVersion) <= 80) AND (Architecture BETWEEN 0 AND 3) AND (Source BETWEEN 0 AND 2) AND (InstallationLocation IS NULL OR length(InstallationLocation) <= 260) AND (Provenance BETWEEN 0 AND 1))
        );
        CREATE INDEX IX_InstalledSoftwareInstances_ScanTargetId ON InstalledSoftwareInstances (ScanTargetId);
        CREATE INDEX IX_InstalledSoftwareInstances_ApplicationId ON InstalledSoftwareInstances (ApplicationId);
        CREATE INDEX IX_InstalledSoftwareInstances_ServerId ON InstalledSoftwareInstances (ServerId);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore a verified backup to roll back inventory.");

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => InventoryModel.Build(modelBuilder);
}

[DbContext(typeof(PatchScopeDbContext))]
public sealed class PatchScopeDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) => InventoryModel.Build(modelBuilder);
}

internal static class InventoryModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        ServerManagementModel.BuildPart2(modelBuilder);
        modelBuilder.Entity("PatchScope.Core.Inventory.ApplicationDefinition", entity =>
        {
            entity.Property<long>("Id").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<string>("Name").HasColumnType("TEXT").HasMaxLength(120).IsRequired().UseCollation("NOCASE");
            entity.Property<string>("Publisher").HasColumnType("TEXT").HasMaxLength(120).IsRequired();
            entity.Property<string>("Description").HasColumnType("TEXT").HasMaxLength(500);
            entity.Property<int>("Category").HasColumnType("INTEGER");
            entity.Property<bool>("Enabled").HasColumnType("INTEGER");
            entity.Property<bool>("BuiltIn").HasColumnType("INTEGER");
            entity.Property<int>("Strategy").HasColumnType("INTEGER");
            entity.Property<DateTime>("CreatedAtUtc").HasColumnType("TEXT");
            entity.Property<DateTime>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.Property<Guid>("Version").HasColumnType("TEXT").IsConcurrencyToken();
            entity.ToTable("ApplicationDefinitions", table => table.HasCheckConstraint("CK_ApplicationDefinitions_Values", "(length(Name) <= 120) AND (length(Publisher) <= 120) AND (Description IS NULL OR length(Description) <= 500) AND (Category BETWEEN 0 AND 3) AND (Strategy BETWEEN 0 AND 2)"));
            entity.HasKey("Id");
            entity.HasIndex("Name").IsUnique();
        });
        modelBuilder.Entity("PatchScope.Core.Inventory.ApplicationDetectionRule", entity =>
        {
            entity.Property<long>("Id").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<long>("ApplicationId").HasColumnType("INTEGER");
            entity.Property<string>("DisplayName").HasColumnType("TEXT").HasMaxLength(120).IsRequired();
            entity.Property<string>("Publisher").HasColumnType("TEXT").HasMaxLength(120).IsRequired();
            entity.Property<string>("ProductIdentifier").HasColumnType("TEXT").HasMaxLength(80);
            entity.Property<int>("Source").HasColumnType("INTEGER");
            entity.Property<int>("Architecture").HasColumnType("INTEGER");
            entity.ToTable("ApplicationDetectionRules", table => table.HasCheckConstraint("CK_ApplicationDetectionRules_Values", "(length(DisplayName) <= 120) AND (length(Publisher) <= 120) AND (ProductIdentifier IS NULL OR length(ProductIdentifier) <= 80) AND (Source BETWEEN 0 AND 2) AND (Architecture BETWEEN 0 AND 3)"));
            entity.HasKey("Id");
            entity.HasIndex("ApplicationId");
        });
        modelBuilder.Entity("PatchScope.Core.Inventory.ApplicationTargetVersion", entity =>
        {
            entity.Property<long>("Id").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<long>("ApplicationId").HasColumnType("INTEGER");
            entity.Property<string>("Product").HasColumnType("TEXT").HasMaxLength(120).IsRequired().UseCollation("NOCASE");
            entity.Property<string>("Publisher").HasColumnType("TEXT").HasMaxLength(120).IsRequired().UseCollation("NOCASE");
            entity.Property<int>("ReleaseTrack").HasColumnType("INTEGER");
            entity.Property<int>("Architecture").HasColumnType("INTEGER");
            entity.Property<string>("RawVersion").HasColumnType("TEXT").HasMaxLength(64).IsRequired();
            entity.Property<DateTime>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.ToTable("ApplicationTargetVersions", table => table.HasCheckConstraint("CK_ApplicationTargetVersions_Values", "(length(Product) <= 120) AND (length(Publisher) <= 120) AND (Architecture BETWEEN 0 AND 3) AND (length(RawVersion) <= 64)"));
            entity.HasKey("Id");
            entity.HasIndex("ApplicationId", "Product", "Publisher", "ReleaseTrack", "Architecture").IsUnique();
        });
        modelBuilder.Entity("PatchScope.Core.Inventory.InventoryScan", entity =>
        {
            entity.Property<long>("Id").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<long>("ApplicationId").HasColumnType("INTEGER");
            entity.Property<string>("RequestedBy").HasColumnType("TEXT").HasMaxLength(80).IsRequired();
            entity.Property<string>("CorrelationId").HasColumnType("TEXT").HasMaxLength(64).IsRequired();
            entity.Property<DateTime>("RequestedAtUtc").HasColumnType("TEXT");
            entity.Property<DateTime?>("StartedAtUtc").HasColumnType("TEXT");
            entity.Property<DateTime?>("CompletedAtUtc").HasColumnType("TEXT");
            entity.Property<int>("Status").HasColumnType("INTEGER");
            entity.Property<int>("Provenance").HasColumnType("INTEGER");
            entity.ToTable("InventoryScans", table => table.HasCheckConstraint("CK_InventoryScans_Values", "(length(RequestedBy) <= 80) AND (length(CorrelationId) <= 64) AND (Status BETWEEN 0 AND 5) AND (Provenance BETWEEN 0 AND 1)"));
            entity.HasKey("Id");
            entity.HasIndex("ApplicationId");
        });
        modelBuilder.Entity("PatchScope.Core.Inventory.InventoryScanTarget", entity =>
        {
            entity.Property<long>("Id").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<long>("ScanId").HasColumnType("INTEGER");
            entity.Property<long>("ServerId").HasColumnType("INTEGER");
            entity.Property<int>("Outcome").HasColumnType("INTEGER");
            entity.Property<DateTime>("StartedAtUtc").HasColumnType("TEXT");
            entity.Property<DateTime>("CompletedAtUtc").HasColumnType("TEXT");
            entity.Property<int>("Coverage").HasColumnType("INTEGER");
            entity.Property<string>("ErrorCode").HasColumnType("TEXT").HasMaxLength(40);
            entity.Property<string>("ErrorDescription").HasColumnType("TEXT").HasMaxLength(160);
            entity.ToTable("InventoryScanTargets", table => table.HasCheckConstraint("CK_InventoryScanTargets_Values", "(Outcome BETWEEN 0 AND 8) AND (Coverage BETWEEN 0 AND 2) AND (ErrorCode IS NULL OR length(ErrorCode) <= 40) AND (ErrorDescription IS NULL OR length(ErrorDescription) <= 160)"));
            entity.HasKey("Id");
            entity.HasIndex("ScanId", "ServerId").IsUnique();
            entity.HasIndex("ServerId");
        });
        modelBuilder.Entity("PatchScope.Core.Inventory.InstalledSoftwareInstance", entity =>
        {
            entity.Property<long>("Id").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<long>("ServerId").HasColumnType("INTEGER");
            entity.Property<long>("ApplicationId").HasColumnType("INTEGER");
            entity.Property<long>("ScanTargetId").HasColumnType("INTEGER");
            entity.Property<string>("Product").HasColumnType("TEXT").HasMaxLength(120).IsRequired();
            entity.Property<string>("Publisher").HasColumnType("TEXT").HasMaxLength(120).IsRequired();
            entity.Property<string>("RawVersion").HasColumnType("TEXT").HasMaxLength(64).IsRequired();
            entity.Property<string>("NormalizedVersion").HasColumnType("TEXT").HasMaxLength(80);
            entity.Property<int>("Architecture").HasColumnType("INTEGER");
            entity.Property<int>("Source").HasColumnType("INTEGER");
            entity.Property<string>("InstallationLocation").HasColumnType("TEXT").HasMaxLength(260);
            entity.Property<DateTime>("DetectedAtUtc").HasColumnType("TEXT");
            entity.Property<int>("Provenance").HasColumnType("INTEGER");
            entity.ToTable("InstalledSoftwareInstances", table => table.HasCheckConstraint("CK_InstalledSoftwareInstances_Values", "(length(Product) <= 120) AND (length(Publisher) <= 120) AND (length(RawVersion) <= 64) AND (NormalizedVersion IS NULL OR length(NormalizedVersion) <= 80) AND (Architecture BETWEEN 0 AND 3) AND (Source BETWEEN 0 AND 2) AND (InstallationLocation IS NULL OR length(InstallationLocation) <= 260) AND (Provenance BETWEEN 0 AND 1)"));
            entity.HasKey("Id");
            entity.HasIndex("ScanTargetId");
            entity.HasIndex("ApplicationId");
            entity.HasIndex("ServerId");
        });
        modelBuilder.Entity("PatchScope.Core.Inventory.ApplicationDetectionRule").HasOne("PatchScope.Core.Inventory.ApplicationDefinition").WithMany("Rules").HasForeignKey("ApplicationId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        modelBuilder.Entity("PatchScope.Core.Inventory.ApplicationTargetVersion").HasOne("PatchScope.Core.Inventory.ApplicationDefinition").WithMany("Targets").HasForeignKey("ApplicationId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        modelBuilder.Entity("PatchScope.Core.Inventory.InventoryScan").HasOne("PatchScope.Core.Inventory.ApplicationDefinition", "Application").WithMany().HasForeignKey("ApplicationId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        modelBuilder.Entity("PatchScope.Core.Inventory.InventoryScanTarget").HasOne("PatchScope.Core.Inventory.InventoryScan", "Scan").WithMany("Targets").HasForeignKey("ScanId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        modelBuilder.Entity("PatchScope.Core.Inventory.InventoryScanTarget").HasOne("PatchScope.Core.ManagedServer", "Server").WithMany().HasForeignKey("ServerId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        modelBuilder.Entity("PatchScope.Core.Inventory.InstalledSoftwareInstance").HasOne("PatchScope.Core.Inventory.InventoryScanTarget").WithMany("Instances").HasForeignKey("ScanTargetId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        modelBuilder.Entity("PatchScope.Core.Inventory.InstalledSoftwareInstance").HasOne("PatchScope.Core.ManagedServer").WithMany().HasForeignKey("ServerId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        modelBuilder.Entity("PatchScope.Core.Inventory.InstalledSoftwareInstance").HasOne("PatchScope.Core.Inventory.ApplicationDefinition").WithMany().HasForeignKey("ApplicationId").OnDelete(DeleteBehavior.Restrict).IsRequired();
    }
}

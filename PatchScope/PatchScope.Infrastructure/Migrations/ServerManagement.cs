using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PatchScope.Infrastructure.Migrations;

[DbContext(typeof(PatchScopeDbContext))]
[Migration("20261126130000_ServerManagement")]
public sealed class ServerManagement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Rebuild the initial SQLite table to add constraints while retaining legacy identities.
        migrationBuilder.Sql("""
            CREATE TABLE ServerGroups (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                NormalizedName TEXT NOT NULL,
                Description TEXT,
                CreatedAtUtc TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL,
                Version TEXT NOT NULL,
                CONSTRAINT CK_ServerGroups_Fields CHECK (length(Name) BETWEEN 1 AND 100 AND (Description IS NULL OR length(Description) <= 500))
            );

            CREATE TABLE ServersPart2 (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                ManagementAddress TEXT COLLATE NOCASE,
                DisplayName TEXT,
                Description TEXT,
                Environment INTEGER NOT NULL DEFAULT 0,
                GroupId INTEGER REFERENCES ServerGroups(Id) ON DELETE RESTRICT,
                OperatingSystem TEXT,
                OperatingSystemVersion TEXT,
                IpAddress TEXT,
                IsProtected INTEGER NOT NULL DEFAULT 1,
                ProtectionReason TEXT,
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                IsArchived INTEGER NOT NULL DEFAULT 0,
                IsSample INTEGER NOT NULL DEFAULT 0,
                Connectivity INTEGER NOT NULL DEFAULT 0,
                LastScanUtc TEXT,
                LastSuccessfulConnectionUtc TEXT,
                CreatedAtUtc TEXT NOT NULL DEFAULT '0001-01-01 00:00:00',
                UpdatedAtUtc TEXT NOT NULL DEFAULT '0001-01-01 00:00:00',
                Version TEXT NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
                CONSTRAINT CK_Servers_Registration CHECK (ManagementAddress IS NULL OR (length(Name) BETWEEN 1 AND 63 AND length(ManagementAddress) BETWEEN 1 AND 253 AND DisplayName IS NOT NULL AND length(DisplayName) BETWEEN 1 AND 120)),
                CONSTRAINT CK_Servers_Enums CHECK (Environment BETWEEN 0 AND 4 AND Connectivity BETWEEN 0 AND 4),
                CONSTRAINT CK_Servers_Fields CHECK ((Description IS NULL OR length(Description) <= 500) AND (OperatingSystem IS NULL OR length(OperatingSystem) <= 120) AND (OperatingSystemVersion IS NULL OR length(OperatingSystemVersion) <= 80) AND (IpAddress IS NULL OR length(IpAddress) <= 45) AND (ProtectionReason IS NULL OR length(ProtectionReason) <= 500))
            );

            CREATE TABLE AuditEvents (
                EventId INTEGER PRIMARY KEY AUTOINCREMENT,
                TimestampUtc TEXT NOT NULL,
                ActorIdentifier TEXT NOT NULL,
                Action TEXT NOT NULL,
                TargetType TEXT NOT NULL,
                TargetId INTEGER,
                Outcome TEXT NOT NULL,
                Reason TEXT,
                CorrelationId TEXT NOT NULL,
                ChangeDetails TEXT
            );

            INSERT INTO ServersPart2 (Id, Name, IsProtected) SELECT Id, Name, IsProtected FROM Servers;
            DROP TABLE Servers;
            ALTER TABLE ServersPart2 RENAME TO Servers;
            CREATE UNIQUE INDEX IX_Servers_ManagementAddress ON Servers (ManagementAddress);
            CREATE INDEX IX_Servers_GroupId ON Servers (GroupId);
            CREATE UNIQUE INDEX IX_ServerGroups_NormalizedName ON ServerGroups (NormalizedName);
            CREATE INDEX IX_AuditEvents_TargetType_TargetId_EventId ON AuditEvents (TargetType, TargetId, EventId);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore a verified backup to roll back server management.");

    protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
        ServerManagementModel.BuildPart2(modelBuilder);
}

internal static class ServerManagementModel
{
    internal static void BuildPart2(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.15");
        modelBuilder.Entity("PatchScope.Core.ManagedServer", entity =>
        {
            entity.Property<long>("Id").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<string>("Name").HasColumnType("TEXT").IsRequired().HasMaxLength(63);
            entity.Property<string>("ManagementAddress").HasColumnType("TEXT").HasMaxLength(253).UseCollation("NOCASE");
            entity.Property<string>("DisplayName").HasColumnType("TEXT").HasMaxLength(120);
            entity.Property<string>("Description").HasColumnType("TEXT").HasMaxLength(500);
            entity.Property<int>("Environment").HasColumnType("INTEGER");
            entity.Property<long?>("GroupId").HasColumnType("INTEGER");
            entity.Property<string>("OperatingSystem").HasColumnType("TEXT").HasMaxLength(120);
            entity.Property<string>("OperatingSystemVersion").HasColumnType("TEXT").HasMaxLength(80);
            entity.Property<string>("IpAddress").HasColumnType("TEXT").HasMaxLength(45);
            entity.Property<bool>("IsProtected").HasColumnType("INTEGER").ValueGeneratedOnAdd().HasDefaultValue(true);
            entity.Property<string>("ProtectionReason").HasColumnType("TEXT").HasMaxLength(500);
            entity.Property<bool>("IsEnabled").HasColumnType("INTEGER").ValueGeneratedOnAdd().HasDefaultValue(true);
            entity.Property<bool>("IsArchived").HasColumnType("INTEGER");
            entity.Property<bool>("IsSample").HasColumnType("INTEGER");
            entity.Property<int>("Connectivity").HasColumnType("INTEGER");
            entity.Property<DateTime?>("LastScanUtc").HasColumnType("TEXT");
            entity.Property<DateTime?>("LastSuccessfulConnectionUtc").HasColumnType("TEXT");
            entity.Property<DateTime>("CreatedAtUtc").HasColumnType("TEXT").ValueGeneratedOnAdd().HasDefaultValue(DateTime.MinValue);
            entity.Property<DateTime>("UpdatedAtUtc").HasColumnType("TEXT").ValueGeneratedOnAdd().HasDefaultValue(DateTime.MinValue);
            entity.Property<Guid>("Version").HasColumnType("TEXT").ValueGeneratedOnAdd().HasDefaultValue(Guid.Empty).IsConcurrencyToken();
            entity.HasKey("Id");
            entity.HasIndex("ManagementAddress").IsUnique();
            entity.HasIndex("GroupId");
            entity.ToTable("Servers", table =>
            {
                table.HasCheckConstraint("CK_Servers_Registration", "ManagementAddress IS NULL OR (length(Name) BETWEEN 1 AND 63 AND length(ManagementAddress) BETWEEN 1 AND 253 AND DisplayName IS NOT NULL AND length(DisplayName) BETWEEN 1 AND 120)");
                table.HasCheckConstraint("CK_Servers_Enums", "Environment BETWEEN 0 AND 4 AND Connectivity BETWEEN 0 AND 4");
                table.HasCheckConstraint("CK_Servers_Fields", "(Description IS NULL OR length(Description) <= 500) AND (OperatingSystem IS NULL OR length(OperatingSystem) <= 120) AND (OperatingSystemVersion IS NULL OR length(OperatingSystemVersion) <= 80) AND (IpAddress IS NULL OR length(IpAddress) <= 45) AND (ProtectionReason IS NULL OR length(ProtectionReason) <= 500)");
            });
        });
        modelBuilder.Entity("PatchScope.Core.ServerGroup", entity =>
        {
            entity.Property<long>("Id").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<string>("Name").HasColumnType("TEXT").IsRequired().HasMaxLength(100);
            entity.Property<string>("NormalizedName").HasColumnType("TEXT").IsRequired().HasMaxLength(200);
            entity.Property<string>("Description").HasColumnType("TEXT").HasMaxLength(500);
            entity.Property<DateTime>("CreatedAtUtc").HasColumnType("TEXT");
            entity.Property<DateTime>("UpdatedAtUtc").HasColumnType("TEXT");
            entity.Property<Guid>("Version").HasColumnType("TEXT").IsConcurrencyToken();
            entity.HasKey("Id");
            entity.HasIndex("NormalizedName").IsUnique();
            entity.ToTable("ServerGroups", table =>
            {
                table.HasCheckConstraint("CK_ServerGroups_Fields", "length(Name) BETWEEN 1 AND 100 AND (Description IS NULL OR length(Description) <= 500)");
            });
        });
        modelBuilder.Entity("PatchScope.Core.AuditEvent", entity =>
        {
            entity.Property<long>("EventId").HasColumnType("INTEGER").ValueGeneratedOnAdd();
            entity.Property<DateTime>("TimestampUtc").HasColumnType("TEXT");
            entity.Property<string>("ActorIdentifier").HasColumnType("TEXT").IsRequired().HasMaxLength(80);
            entity.Property<string>("Action").HasColumnType("TEXT").IsRequired().HasMaxLength(64);
            entity.Property<string>("TargetType").HasColumnType("TEXT").IsRequired().HasMaxLength(32);
            entity.Property<long?>("TargetId").HasColumnType("INTEGER");
            entity.Property<string>("Outcome").HasColumnType("TEXT").IsRequired().HasMaxLength(16);
            entity.Property<string>("Reason").HasColumnType("TEXT").HasMaxLength(500);
            entity.Property<string>("CorrelationId").HasColumnType("TEXT").IsRequired().HasMaxLength(64);
            entity.Property<string>("ChangeDetails").HasColumnType("TEXT").HasMaxLength(256);
            entity.HasKey("EventId");
            entity.HasIndex("TargetType", "TargetId", "EventId");
            entity.ToTable("AuditEvents");
        });
        modelBuilder.Entity("PatchScope.Core.ManagedServer", entity =>
            entity.HasOne("PatchScope.Core.ServerGroup", "Group").WithMany()
                .HasForeignKey("GroupId").OnDelete(DeleteBehavior.Restrict));
    }
}

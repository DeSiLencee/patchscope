using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PatchScope.Infrastructure.Migrations;

[DbContext(typeof(PatchScopeDbContext))]
[Migration("20261126120000_Initial")]
public sealed class Initial : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Servers",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                IsProtected = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
            },
            constraints: table => table.PrimaryKey("PK_Servers", row => row.Id));
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("Servers");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
        InitialModel.Build(modelBuilder);
}

internal static class InitialModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.15");
        modelBuilder.Entity("PatchScope.Core.ManagedServer", server =>
        {
            server.Property<long>("Id").ValueGeneratedOnAdd().HasColumnType("INTEGER");
            server.Property<string>("Name").IsRequired().HasColumnType("TEXT");
            server.Property<bool>("IsProtected").ValueGeneratedOnAdd().HasColumnType("INTEGER")
                .HasDefaultValue(true);
            server.HasKey("Id");
            server.ToTable("Servers");
        });
    }
}

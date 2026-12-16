using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptSpark.Domain.Migrations;

/// <inheritdoc />
public partial class PromptWorkload : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "NewWorkload",
            table: "ModelMigrationChanges",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "OldWorkload",
            table: "ModelMigrationChanges",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Workload",
            table: "Definitions",
            type: "INTEGER",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "NewWorkload",
            table: "ModelMigrationChanges");

        migrationBuilder.DropColumn(
            name: "OldWorkload",
            table: "ModelMigrationChanges");

        migrationBuilder.DropColumn(
            name: "Workload",
            table: "Definitions");
    }
}

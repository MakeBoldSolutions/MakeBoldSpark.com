using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptSpark.Domain.Migrations
{
    /// <inheritdoc />
    public partial class ModelModernization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReasoningEffort",
                table: "Definitions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EffectiveReasoningEffort",
                table: "DefinitionResponses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestedModel",
                table: "DefinitionResponses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ModelMigrationBatches",
                columns: table => new
                {
                    BatchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ManifestVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    ManifestHash = table.Column<string>(type: "TEXT", nullable: false),
                    DatabaseIdentity = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AppliedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RolledBackUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Operator = table.Column<string>(type: "TEXT", nullable: false),
                    RollbackOperator = table.Column<string>(type: "TEXT", nullable: true),
                    State = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelMigrationBatches", x => x.BatchId);
                });

            migrationBuilder.CreateTable(
                name: "ModelMigrationChanges",
                columns: table => new
                {
                    BatchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DefinitionId = table.Column<int>(type: "INTEGER", nullable: false),
                    OldModel = table.Column<string>(type: "TEXT", nullable: false),
                    NewModel = table.Column<string>(type: "TEXT", nullable: false),
                    OldTemperature = table.Column<string>(type: "TEXT", nullable: false),
                    NewTemperature = table.Column<string>(type: "TEXT", nullable: false),
                    OldReasoningEffort = table.Column<string>(type: "TEXT", nullable: true),
                    NewReasoningEffort = table.Column<string>(type: "TEXT", nullable: true),
                    ChangedFields = table.Column<string>(type: "TEXT", nullable: false),
                    BeforeUpdated = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AfterUpdated = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Classification = table.Column<string>(type: "TEXT", nullable: false),
                    Rationale = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelMigrationChanges", x => new { x.BatchId, x.DefinitionId });
                    table.ForeignKey(
                        name: "FK_ModelMigrationChanges_ModelMigrationBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "ModelMigrationBatches",
                        principalColumn: "BatchId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ModelMigrationBatches_ManifestHash",
                table: "ModelMigrationBatches",
                column: "ManifestHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ModelMigrationChanges");

            migrationBuilder.DropTable(
                name: "ModelMigrationBatches");

            migrationBuilder.DropColumn(
                name: "ReasoningEffort",
                table: "Definitions");

            migrationBuilder.DropColumn(
                name: "EffectiveReasoningEffort",
                table: "DefinitionResponses");

            migrationBuilder.DropColumn(
                name: "RequestedModel",
                table: "DefinitionResponses");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakeBoldSpark.Api.Features.MuseumSpark.Migrations;

/// <inheritdoc />
public partial class _20270102040049_Visits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Visits",
            columns: table => new
            {
                MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                MuseumId = table.Column<string>(type: "TEXT", nullable: false),
                MuseumName = table.Column<string>(type: "TEXT", nullable: false),
                VisitedOn = table.Column<DateOnly>(type: "TEXT", nullable: true),
                SavedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Visits", x => new { x.MemberId, x.MuseumId });
                table.ForeignKey(
                    name: "FK_Visits_Members_MemberId",
                    column: x => x.MemberId,
                    principalTable: "Members",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Visits");
    }
}

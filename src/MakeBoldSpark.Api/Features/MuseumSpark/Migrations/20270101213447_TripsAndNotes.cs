using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakeBoldSpark.Api.Features.MuseumSpark.Migrations;

/// <inheritdoc />
public partial class _20270101213447_TripsAndNotes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Cards",
            columns: table => new
            {
                MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                Cards = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Cards", x => x.MemberId);
                table.ForeignKey(
                    name: "FK_Cards_Members_MemberId",
                    column: x => x.MemberId,
                    principalTable: "Members",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Notes",
            columns: table => new
            {
                MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                NoteId = table.Column<string>(type: "TEXT", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                MuseumId = table.Column<string>(type: "TEXT", nullable: false),
                MuseumName = table.Column<string>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                Text = table.Column<string>(type: "TEXT", nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notes", x => new { x.MemberId, x.NoteId });
                table.ForeignKey(
                    name: "FK_Notes_Members_MemberId",
                    column: x => x.MemberId,
                    principalTable: "Members",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Trips",
            columns: table => new
            {
                MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                TripId = table.Column<string>(type: "TEXT", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                StartDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                StartTown = table.Column<string>(type: "TEXT", nullable: false),
                Note = table.Column<string>(type: "TEXT", nullable: false),
                Done = table.Column<string>(type: "TEXT", nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Trips", x => new { x.MemberId, x.TripId });
                table.ForeignKey(
                    name: "FK_Trips_Members_MemberId",
                    column: x => x.MemberId,
                    principalTable: "Members",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TripDays",
            columns: table => new
            {
                MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                TripId = table.Column<string>(type: "TEXT", nullable: false),
                Day = table.Column<int>(type: "INTEGER", nullable: false),
                NightTown = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TripDays", x => new { x.MemberId, x.TripId, x.Day });
                table.ForeignKey(
                    name: "FK_TripDays_Trips_MemberId_TripId",
                    columns: x => new { x.MemberId, x.TripId },
                    principalTable: "Trips",
                    principalColumns: new[] { "MemberId", "TripId" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TripStops",
            columns: table => new
            {
                MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                TripId = table.Column<string>(type: "TEXT", nullable: false),
                Position = table.Column<int>(type: "INTEGER", nullable: false),
                Type = table.Column<string>(type: "TEXT", nullable: false),
                MuseumId = table.Column<string>(type: "TEXT", nullable: false),
                MuseumName = table.Column<string>(type: "TEXT", nullable: false),
                Day = table.Column<int>(type: "INTEGER", nullable: false),
                Minutes = table.Column<int>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TripStops", x => new { x.MemberId, x.TripId, x.Position });
                table.ForeignKey(
                    name: "FK_TripStops_Trips_MemberId_TripId",
                    columns: x => new { x.MemberId, x.TripId },
                    principalTable: "Trips",
                    principalColumns: new[] { "MemberId", "TripId" },
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Cards");

        migrationBuilder.DropTable(
            name: "Notes");

        migrationBuilder.DropTable(
            name: "TripDays");

        migrationBuilder.DropTable(
            name: "TripStops");

        migrationBuilder.DropTable(
            name: "Trips");
    }
}

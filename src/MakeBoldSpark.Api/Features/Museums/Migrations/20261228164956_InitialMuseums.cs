using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakeBoldSpark.Api.Features.Museums.Migrations;

/// <inheritdoc />
public partial class _20261228164956_InitialMuseums : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Imports",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                StartedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                StartedBy = table.Column<string>(type: "TEXT", nullable: false),
                SourceGeneratedAt = table.Column<string>(type: "TEXT", nullable: true),
                Added = table.Column<int>(type: "INTEGER", nullable: false),
                Updated = table.Column<int>(type: "INTEGER", nullable: false),
                Unchanged = table.Column<int>(type: "INTEGER", nullable: false),
                Removed = table.Column<int>(type: "INTEGER", nullable: false),
                Failure = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Imports", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Museums",
            columns: table => new
            {
                MuseumId = table.Column<string>(type: "TEXT", nullable: false),
                MuseumName = table.Column<string>(type: "TEXT", nullable: false, collation: "NOCASE"),
                Country = table.Column<string>(type: "TEXT", nullable: false, collation: "NOCASE"),
                StateProvince = table.Column<string>(type: "TEXT", nullable: false, collation: "NOCASE"),
                City = table.Column<string>(type: "TEXT", nullable: false, collation: "NOCASE"),
                MuseumType = table.Column<string>(type: "TEXT", nullable: false, collation: "NOCASE"),
                PrimaryDomain = table.Column<string>(type: "TEXT", nullable: true, collation: "NOCASE"),
                Status = table.Column<string>(type: "TEXT", nullable: true),
                Website = table.Column<string>(type: "TEXT", nullable: true),
                TimeNeeded = table.Column<string>(type: "TEXT", nullable: true),
                IsScored = table.Column<bool>(type: "INTEGER", nullable: false),
                Reputation = table.Column<int>(type: "INTEGER", nullable: true),
                CollectionTier = table.Column<int>(type: "INTEGER", nullable: true),
                PriorityScore = table.Column<double>(type: "REAL", nullable: true),
                OverallQualityScore = table.Column<double>(type: "REAL", nullable: true),
                AlternateNames = table.Column<string>(type: "TEXT", nullable: true),
                PrimaryArt = table.Column<string>(type: "TEXT", nullable: true),
                ImpressionistStrength = table.Column<int>(type: "INTEGER", nullable: true),
                ModernContemporaryStrength = table.Column<int>(type: "INTEGER", nullable: true),
                HistoricalContextScore = table.Column<int>(type: "INTEGER", nullable: true),
                EcaScore = table.Column<int>(type: "INTEGER", nullable: true),
                CollectionBasedStrength = table.Column<int>(type: "INTEGER", nullable: true),
                MustSeeCandidate = table.Column<bool>(type: "INTEGER", nullable: true),
                NearbyMuseumCount = table.Column<int>(type: "INTEGER", nullable: true),
                ContentSummary = table.Column<string>(type: "TEXT", nullable: true),
                ContentDescription = table.Column<string>(type: "TEXT", nullable: true),
                ContentHighlights = table.Column<string>(type: "TEXT", nullable: true),
                ContentSource = table.Column<string>(type: "TEXT", nullable: true),
                ContentModel = table.Column<string>(type: "TEXT", nullable: true),
                TicketsUrl = table.Column<string>(type: "TEXT", nullable: true),
                OpenHoursUrl = table.Column<string>(type: "TEXT", nullable: true),
                AccessibilityUrl = table.Column<string>(type: "TEXT", nullable: true),
                PlaceId = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedAt = table.Column<string>(type: "TEXT", nullable: true),
                SearchText = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Museums", x => x.MuseumId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Museums_MuseumName",
            table: "Museums",
            column: "MuseumName");

        migrationBuilder.CreateIndex(
            name: "IX_Museums_StateProvince",
            table: "Museums",
            column: "StateProvince");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Imports");

        migrationBuilder.DropTable(
            name: "Museums");
    }
}

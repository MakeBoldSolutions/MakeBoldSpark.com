using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakeBoldSpark.Api.Features.MuseumSpark.Migrations;

/// <inheritdoc />
public partial class _20261230013041_ArtworkFavorites : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ArtworkFavorites",
            columns: table => new
            {
                MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                ArtworkId = table.Column<int>(type: "INTEGER", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                Artist = table.Column<string>(type: "TEXT", nullable: true),
                SavedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ArtworkFavorites", x => new { x.MemberId, x.ArtworkId });
                table.ForeignKey(
                    name: "FK_ArtworkFavorites_Members_MemberId",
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
            name: "ArtworkFavorites");
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakeBoldSpark.Api.Migrations
{
    /// <summary>
    /// Removes the Bold entities from the model only. Migrations run on startup, so the
    /// BoldInstallTokens and BoldRuns tables are deliberately left in place rather than dropped
    /// (ADR 0015). Dropping them needs a separate, explicitly approved migration.
    /// </summary>
    public partial class RetireBoldGateway : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}

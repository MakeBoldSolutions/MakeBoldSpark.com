using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebSpark.Portal.Areas.RecipeSpark.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeedGlobalHints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "ChatHints",
                columns: new[] { "RecipeId", "Label", "Prompt", "Category", "Priority", "Icon", "IsActive", "ContextRules" },
                values: new object[,]
                {
                    { null, "Substitutions", "What can I substitute for [ingredient]?", "ingredient", 10, "swap", true, null },
                    { null, "Make Ahead", "Can I prepare parts of this in advance?", "timing", 20, "clock", true, null },
                    { null, "Scaling", "How do I adjust this recipe for more servings?", "technique", 30, "resize", true, null },
                    { null, "Equipment", "What kitchen tools do I need?", "equipment", 40, "tool", true, null },
                    { null, "Storage", "How should I store leftovers?", "timing", 50, "box", true, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ChatHints",
                keyColumn: "Label",
                keyValues: new[] { "Substitutions", "Make Ahead", "Scaling", "Equipment", "Storage" });
        }
    }
}

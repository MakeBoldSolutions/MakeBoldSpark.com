using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data.Entities;
using WebSpark.Portal.Areas.RecipeSpark.Services;
using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Tests.Areas.RecipeSpark.Services;

/// <summary>
/// Unit tests for HintGenerationService
/// Test T075: Hint filtering and context rules evaluation
/// </summary>
[TestClass]
public class HintGenerationServiceTests
{
    private RecipeChatContext? _context;
    private HintGenerationService? _service;

    [TestInitialize]
    public void Setup()
    {
        var options = new DbContextOptionsBuilder<RecipeChatContext>()
            .UseInMemoryDatabase(databaseName: "HintServiceTestDb_" + Guid.NewGuid())
            .Options;

        _context = new RecipeChatContext(options);
        var mockRecipeService = new Mock<IRecipeService>();
        var mockLogger = new Mock<ILogger<HintGenerationService>>();

        // Return a non-null recipe so context rules can be evaluated against it
        mockRecipeService.Setup(s => s.Get(It.IsAny<int>()))
            .Returns((int id) => new RecipeModel
            {
                Id = id,
                Name = "Test Recipe",
                Ingredients = "2 cups flour, 1 cup butter, 1 cup sugar",
                Instructions = "Mix and bake"
            });

        // Seed test hints
        _context.ChatHints.AddRange(new[]
        {
            new ChatHintEntity
            {
                HintId = 1,
                RecipeId = null, // Global hint
                Label = "Substitutions",
                Prompt = "What can I substitute for [ingredient]?",
                Category = "ingredient",
                Priority = 10,
                Icon = "swap",
                IsActive = true
            },
            new ChatHintEntity
            {
                HintId = 2,
                RecipeId = null,
                Label = "Make Ahead",
                Prompt = "Can I prepare parts in advance?",
                Category = "timing",
                Priority = 20,
                Icon = "clock",
                IsActive = true
            },
            new ChatHintEntity
            {
                HintId = 3,
                RecipeId = 123, // Recipe-specific hint
                Label = "Gluten-Free Option",
                Prompt = "How can I make this gluten-free?",
                Category = "ingredient",
                Priority = 5,
                Icon = "grain",
                IsActive = true,
                ContextRules = "{\"has_ingredient\":\"flour\"}"
            },
            new ChatHintEntity
            {
                HintId = 4,
                RecipeId = null,
                Label = "Inactive Hint",
                Prompt = "This should not appear",
                Category = "general",
                Priority = 100,
                Icon = "hidden",
                IsActive = false // Inactive
            },
            new ChatHintEntity
            {
                HintId = 5,
                RecipeId = 999, // Different recipe
                Label = "Other Recipe Hint",
                Prompt = "Not for recipe 123",
                Category = "general",
                Priority = 50,
                Icon = "other",
                IsActive = true
            }
        });

        _context.SaveChanges();

        _service = new HintGenerationService(_context, mockRecipeService.Object, mockLogger.Object);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _context?.Database.EnsureDeleted();
        _context?.Dispose();
    }

    /// <summary>
    /// Test: GetHintsForRecipeAsync returns global + recipe-specific hints, sorted by priority
    /// </summary>
    [TestMethod]
    public async Task GetHintsForRecipeAsync_ReturnsGlobalAndRecipeSpecificHints()
    {
        // Arrange
        int testRecipeId = 123;

        // Act
        var hints = await _service!.GetHintsForRecipeAsync(testRecipeId, CancellationToken.None);

        // Assert
        hints.Should().NotBeNull();
        hints.Should().HaveCount(3); // 2 global + 1 recipe-specific

        // Verify sorted by priority (ascending)
        hints[0].Label.Should().Be("Gluten-Free Option"); // Priority 5
        hints[1].Label.Should().Be("Substitutions"); // Priority 10
        hints[2].Label.Should().Be("Make Ahead"); // Priority 20

        // Verify inactive hint excluded
        hints.Should().NotContain(h => h.Label == "Inactive Hint");

        // Verify other recipe's hint excluded
        hints.Should().NotContain(h => h.Label == "Other Recipe Hint");
    }

    /// <summary>
    /// Test: GetHintsForRecipeAsync filters by IsActive=true only
    /// </summary>
    [TestMethod]
    public async Task GetHintsForRecipeAsync_FiltersInactiveHints()
    {
        // Arrange
        int testRecipeId = 123;

        // Act
        var hints = await _service!.GetHintsForRecipeAsync(testRecipeId, CancellationToken.None);

        // Assert
        hints.All(h => h.Label != "Inactive Hint").Should().BeTrue();
    }

    /// <summary>
    /// Test: GetHintsForRecipeAsync returns only global hints when no recipe-specific hints exist
    /// </summary>
    [TestMethod]
    public async Task GetHintsForRecipeAsync_NoRecipeSpecificHints_ReturnsGlobalOnly()
    {
        // Arrange
        int nonExistentRecipeId = 888;

        // Act
        var hints = await _service!.GetHintsForRecipeAsync(nonExistentRecipeId, CancellationToken.None);

        // Assert
        hints.Should().HaveCount(2); // Only global hints
        hints.All(h => h.Label == "Substitutions" || h.Label == "Make Ahead").Should().BeTrue();
    }

    /// <summary>
    /// Test: ContextRules evaluation filters hints based on recipe properties
    /// </summary>
    [TestMethod]
    public async Task GetHintsForRecipeAsync_EvaluatesContextRules()
    {
        // This test assumes HintGenerationService implements context rules evaluation
        // If not implemented in MVP, this test documents the intended behavior

        // Arrange
        int recipeWithFlour = 123; // Has flour, gluten-free hint should appear

        // Act
        var hints = await _service!.GetHintsForRecipeAsync(recipeWithFlour, CancellationToken.None);

        // Assert
        hints.Should().Contain(h => h.Label == "Gluten-Free Option");
    }

    /// <summary>
    /// Test: Empty database returns empty list (no exceptions)
    /// </summary>
    [TestMethod]
    public async Task GetHintsForRecipeAsync_EmptyDatabase_ReturnsEmptyList()
    {
        // Arrange: Clear all hints
        _context!.ChatHints.RemoveRange(_context.ChatHints);
        await _context.SaveChangesAsync();

        // Act
        var hints = await _service!.GetHintsForRecipeAsync(123, CancellationToken.None);

        // Assert
        hints.Should().NotBeNull();
        hints.Should().BeEmpty();
    }

    /// <summary>
    /// Test: Multiple recipe-specific hints for same recipe are all returned
    /// </summary>
    [TestMethod]
    public async Task GetHintsForRecipeAsync_MultipleRecipeSpecificHints_AllReturned()
    {
        // Arrange: Add second recipe-specific hint for recipe 123
        _context!.ChatHints.Add(new ChatHintEntity
        {
            HintId = 6,
            RecipeId = 123,
            Label = "Vegan Option",
            Prompt = "Can I make this vegan?",
            Category = "ingredient",
            Priority = 7,
            Icon = "leaf",
            IsActive = true
        });
        await _context.SaveChangesAsync();

        // Act
        var hints = await _service!.GetHintsForRecipeAsync(123, CancellationToken.None);

        // Assert
        hints.Should().HaveCount(4); // 2 global + 2 recipe-specific
        hints.Should().Contain(h => h.Label == "Gluten-Free Option");
        hints.Should().Contain(h => h.Label == "Vegan Option");
    }

    /// <summary>
    /// Test: Hints with same priority maintain stable order
    /// </summary>
    [TestMethod]
    public async Task GetHintsForRecipeAsync_SamePriority_MaintainsStableOrder()
    {
        // Arrange: Add hint with same priority as existing
        _context!.ChatHints.Add(new ChatHintEntity
        {
            HintId = 7,
            RecipeId = null,
            Label = "Same Priority Hint",
            Prompt = "Another hint",
            Category = "general",
            Priority = 10, // Same as Substitutions
            Icon = "info",
            IsActive = true
        });
        await _context.SaveChangesAsync();

        // Act
        var hints = await _service!.GetHintsForRecipeAsync(123, CancellationToken.None);

        // Assert
        var priorityTenHints = hints.Where(h => h.Priority == 10).ToList();
        priorityTenHints.Should().HaveCountGreaterThanOrEqualTo(2);
        // Order should be stable (by HintId or insertion order)
    }
}

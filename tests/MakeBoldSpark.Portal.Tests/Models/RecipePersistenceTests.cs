using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MakeBoldSpark.Recipe.Data;
using MakeBoldSpark.Recipe.Models;
using MakeBoldSpark.Recipe.Providers;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class RecipePersistenceTests
{
    [TestMethod]
    public async Task AsyncSave_RejectsAStaleVersion_AndImagesKeepTheirRecipeRelationship()
    {
        using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<RecipeDbContext>().UseSqlite(connection).Options;
        using var context = new RecipeDbContext(options);
        var id = await Seed(context);
        var provider = new RecipeProvider(context);
        var first = await provider.GetAsync(id);
        var stale = await provider.GetAsync(id);
        first.Name = "First editor";
        var saved = await provider.SaveAsync(first);
        saved.Version.Should().Be(first.Version + 1);
        stale.Name = "Stale editor";
        Func<Task> overwrite = async () => await provider.SaveAsync(stale);
        await overwrite.Should().ThrowAsync<DbUpdateConcurrencyException>();
        using var reader = new RecipeDbContext(options);
        (await reader.Recipe.SingleAsync()).Name.Should().Be("First editor");

        // A recipe identifier is not an image primary key; multiple images may belong to one recipe.
        var images = new RecipeImageService(context);
        await images.AddRecipeImageAsync(new RecipeImageModel { FileName = "first.png", Recipe = saved, ImageData = [137, 80, 78, 71] });
        await images.AddRecipeImageAsync(new RecipeImageModel { FileName = "second.png", Recipe = saved, ImageData = [137, 80, 78, 71] });
        var persisted = await reader.RecipeImage.Include(image => image.Recipe).ToListAsync();
        persisted.Should().HaveCount(2);
        persisted.Select(image => image.Id).Distinct().Should().HaveCount(2);
        persisted.Should().OnlyContain(image => image.Recipe!.Id == id);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CancellationInsideRealSave_DoesNotLeaveGeneratedRecipeForLaterFlush(bool newRecipe)
    {
        using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        using var caller = new CancellationTokenSource();
        var cancelSave = new CancelGeneratedSave(caller);
        using var context = new RecipeDbContext(new DbContextOptionsBuilder<RecipeDbContext>().UseSqlite(connection).AddInterceptors(cancelSave).Options);
        var id = await Seed(context);
        var provider = new RecipeProvider(context);
        var model = await provider.GetAsync(newRecipe ? 0 : id);
        model.RecipeCategoryID = (await context.RecipeCategory.SingleAsync()).Id;
        var before = await Snapshot(context);
        using var fixture = new RecipeGenerationFixture(); cancelSave.Enabled = true;
        Func<Task> generate = async () => await fixture.Service.CreateMomGPTRecipe(model, "Synthetic", "Main Course", caller.Token,
            persist: provider.SaveAsync);
        await generate.Should().ThrowAsync<OperationCanceledException>();
        cancelSave.Enabled = false;
        await context.SaveChangesAsync();
        (await Snapshot(context)).Should().Be(before);
    }

    private sealed class CancelGeneratedSave(CancellationTokenSource cancellation) : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
    {
        public bool Enabled { get; set; }
        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
            Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData data,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Enabled)
            { cancellation.Cancel(); ct.ThrowIfCancellationRequested(); }
            return ValueTask.FromResult(result);
        }
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("refusal")]
    public async Task ActualController_SaveBoundaryPreservesRedirectAndFailureView(string? failure)
    {
        using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        using var context = new RecipeDbContext(new DbContextOptionsBuilder<RecipeDbContext>().UseSqlite(connection).Options);
        await Seed(context);
        var count = await context.Recipe.CountAsync();
        using var fixture = new RecipeGenerationFixture(); fixture.Transport.Failure = failure;
        var controller = new WebSpark.Portal.Areas.RecipeSpark.Controllers.HomeController(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<WebSpark.Portal.Areas.RecipeSpark.Controllers.HomeController>.Instance,
            new RecipeProvider(context), fixture.Service, new Mock<WebSpark.Portal.Services.Seo.IStructuredDataService>().Object)
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() }
        };
        controller.TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(controller.HttpContext,
            new Mock<Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataProvider>().Object);
        var categoryId = (await context.RecipeCategory.SingleAsync()).Id;
        var result = await controller.MomCreate(new MakeBoldSpark.Core.Models.MomCreateRequestModel
            { Description = "Synthetic", RecipeCategoryID = categoryId });
        if (failure == null)
        {
            result.Should().BeOfType<Microsoft.AspNetCore.Mvc.RedirectToActionResult>().Which.ActionName.Should().Be("Edit");
            (await context.Recipe.CountAsync()).Should().Be(count + 1);
            (await context.Recipe.SingleAsync(x => x.Name == "Synthetic soup")).IsApproved.Should().BeTrue();
        }
        else
        {
            result.Should().BeOfType<Microsoft.AspNetCore.Mvc.ViewResult>();
            (await context.Recipe.CountAsync()).Should().Be(count);
        }
    }

    [TestMethod]
    [DataRow("refusal")]
    [DataRow("length")]
    [DataRow("malformed")]
    [DataRow("missing")]
    [DataRow("types")]
    [DataRow("servings")]
    public async Task InvalidRecipe_NeverReachesRealSaveBoundaryOrChangesStoredRecipe(string failure)
    {
        using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        using var context = new RecipeDbContext(new DbContextOptionsBuilder<RecipeDbContext>().UseSqlite(connection).Options);
        var id = await Seed(context);
        var provider = new RecipeProvider(context);
        var model = await provider.GetAsync(id);
        var before = await Snapshot(context);
        using var fixture = new RecipeGenerationFixture(); fixture.Transport.Failure = failure;
        var saves = 0;
        Func<Task> generate = async () => await fixture.Service.CreateMomGPTRecipe(model, "Synthetic prompt", "Main Course",
            persist: async (recipe, ct) => { saves++; return await provider.SaveAsync(recipe, ct); });
        await generate.Should().ThrowAsync<Exception>();
        saves.Should().Be(0);
        (await Snapshot(context)).Should().Be(before);
    }

    [TestMethod]
    public async Task ValidRecipe_SavesWithSharedTokenAndLogsActualProviderMetadata()
    {
        using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        using var context = new RecipeDbContext(new DbContextOptionsBuilder<RecipeDbContext>().UseSqlite(connection).Options);
        var id = await Seed(context);
        var provider = new RecipeProvider(context);
        using var fixture = new RecipeGenerationFixture();
        var generated = await fixture.Service.CreateMomGPTRecipe(await provider.GetAsync(id), "Private synthetic prompt", "Main Course",
            persist: async (recipe, ct) => { ct.CanBeCanceled.Should().BeTrue(); return await provider.SaveAsync(recipe, ct); });
        generated.Name.Should().Be("Synthetic soup");
        context.ChangeTracker.Clear();
        (await context.Recipe.SingleAsync()).IsApproved.Should().BeTrue();
        var logs = string.Join("\n", fixture.Logger.Messages);
        logs.Should().Contain("gpt-6-luna").And.Contain("provider-recipe-model").And.Contain("tokens 5");
        logs.Should().NotContain("Private synthetic prompt").And.NotContain("Synthetic recipe instructions");
    }

    [TestMethod]
    public async Task CancelledSave_CannotPersistNewRecipeAndRestoresCallerModel()
    {
        using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        using var context = new RecipeDbContext(new DbContextOptionsBuilder<RecipeDbContext>().UseSqlite(connection).Options);
        var id = await Seed(context);
        var provider = new RecipeProvider(context);
        var model = await provider.GetAsync(id);
        var beforeModel = JsonSerializer.Serialize(model);
        var beforeStore = await Snapshot(context);
        using var fixture = new RecipeGenerationFixture();
        using var caller = new CancellationTokenSource();
        Func<Task> generate = async () => await fixture.Service.CreateMomGPTRecipe(model, "Synthetic", "Main Course", caller.Token,
            persist: async (recipe, ct) => { caller.Cancel(); return await provider.SaveAsync(recipe, ct); });
        await generate.Should().ThrowAsync<OperationCanceledException>();
        (await Snapshot(context)).Should().Be(beforeStore);
        JsonSerializer.Serialize(model).Should().Be(beforeModel);
    }

    private static async Task<int> Seed(RecipeDbContext context)
    {
        await context.Database.EnsureCreatedAsync();
        var recipe = new MakeBoldSpark.Recipe.Data.Recipe { Name = "Historical recipe", Description = "Historical description",
            AuthorName = "Historical author", Ingredients = "old ingredients", Instructions = "old instructions", Servings = 3,
            RecipeCategory = new RecipeCategory { Name = "Main Course" } };
        context.Recipe.Add(recipe); await context.SaveChangesAsync(); return recipe.Id;
    }
    private static async Task<string> Snapshot(RecipeDbContext context) => JsonSerializer.Serialize(await context.Recipe.AsNoTracking()
        .Select(x => new { x.Id, x.Name, x.Description, x.AuthorName, x.Ingredients, x.Instructions, x.Servings, x.IsApproved, x.CreatedDate, x.UpdatedDate }).SingleAsync());
}

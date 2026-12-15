using MakeBoldSpark.Recipe.Models;

namespace MakeBoldSpark.Recipe.Interfaces;

/// <summary>
/// Recipe Service Interface.
/// </summary>
/// <remarks>
/// GetRecipeVMHostAsync has been intentionally removed from this interface — it was a
/// presentation-layer concern. Portal callers must construct RecipeVM directly using
/// GetAsync() and GetRecipeCategoryListAsync().
///
/// Synchronous methods are retained for non-web/constrained callers (e.g., PDF generation,
/// IMenuProvider adapters). Web controller callers must use the async overloads.
/// </remarks>
public interface IRecipeService
{
    // Synchronous methods — for non-async contexts (Cookbook, IMenuProvider adapters)
    bool Delete(int Id);
    bool Delete(RecipeCategoryModel saveItem);
    RecipeModel Get(int Id);
    RecipeCategoryModel GetRecipeCategoryById(int Id);
    List<RecipeCategoryModel> GetRecipeCategoryList();
    IEnumerable<RecipeModel> Get();
    RecipeModel Save(RecipeModel saveItem);
    IEnumerable<RecipeModel> Save(List<RecipeModel>? saveRecipes);
    RecipeCategoryModel Save(RecipeCategoryModel saveItem);
    List<RecipeCategoryModel> Save(List<RecipeCategoryModel>? saveCategories);
    List<RecipeImageModel> GetRecipeImages();

    // Asynchronous methods — preferred for all web/controller callers per constitution §Async/Await
    Task<bool> DeleteAsync(int Id, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(RecipeCategoryModel saveItem, CancellationToken cancellationToken = default);
    Task<RecipeModel> GetAsync(int Id, CancellationToken cancellationToken = default);
    Task<RecipeCategoryModel> GetRecipeCategoryByIdAsync(int Id, CancellationToken cancellationToken = default);
    Task<List<RecipeCategoryModel>> GetRecipeCategoryListAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<RecipeModel>> GetAsync(CancellationToken cancellationToken = default);
    Task<RecipeModel> SaveAsync(RecipeModel saveItem, CancellationToken cancellationToken = default);
    Task<IEnumerable<RecipeModel>> SaveAsync(List<RecipeModel>? saveRecipes, CancellationToken cancellationToken = default);
    Task<RecipeCategoryModel> SaveAsync(RecipeCategoryModel saveItem, CancellationToken cancellationToken = default);
    Task<List<RecipeCategoryModel>> SaveAsync(List<RecipeCategoryModel>? saveCategories, CancellationToken cancellationToken = default);
    Task<List<RecipeImageModel>> GetRecipeImagesAsync(CancellationToken cancellationToken = default);
}

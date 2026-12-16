using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PromptSpark.Domain.Models.OpenAI;
using MakeBoldSpark.Recipe.Models;

namespace PromptSpark.Domain.Service;

public class MomRecipeRequestService(
    IHttpClientFactory httpClientFactory, IConfiguration configuration,
    IModelProfileResolver resolver, ILogger<MomRecipeRequestService> logger)
{
    public async Task<RecipeModel> GetMomRecipeAIAsync(string userContent, CancellationToken caller = default)
    {
        var settings = resolver.Resolve(ModelProfiles.RecipeGeneration);
        using var deadline = ResolvedModelSettings.CreateDeadline(caller);
        return await GenerateAsync(userContent, "You are MOM Recipe. Write an easy-to-read, easy-to-make recipe.",
            settings, deadline.Token);
    }

    internal async Task<RecipeModel> GenerateAsync(string userContent, string systemPrompt,
        ResolvedModelSettings settings, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!settings.SupportsStrictSchema) throw new ArgumentException("Recipe generation requires strict schema support.");
        using var schema = JsonDocument.Parse(JsonSchemaGenerator.GenerateJsonSchema<GeneratedRecipe>(new()));
        var format = new { type = "json_schema", json_schema = new { name = "mom_recipe", strict = true, schema = schema.RootElement.Clone() } };
        var payload = OpenAIRequestSettingsBuilder.BuildRest(settings,
            [new Message { role = "system", content = systemPrompt }, new Message { role = "user", content = userContent }], format);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
            configuration["OPENAI_API_KEY"] ?? throw new InvalidOperationException("OpenAI credentials are not configured."));
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var watch = Stopwatch.StartNew();
        using var response = await httpClientFactory.CreateClient("HttpClientService")
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var completion = JsonSerializer.Deserialize<OpenAiApiResponse>(await response.Content.ReadAsStringAsync(ct))
            ?? throw new InvalidOperationException("Missing recipe completion.");
        var choice = completion.Choices?.FirstOrDefault();
        if (choice?.Message == null || choice.FinishReason != "stop" ||
            !string.IsNullOrWhiteSpace(choice.Message.refusal) || string.IsNullOrWhiteSpace(choice.Message.content))
            throw new InvalidOperationException("Recipe completion was refused or incomplete.");
        if (!JsonSchemaGenerator.ValidateJsonAgainstSchema<GeneratedRecipe>(choice.Message.content, new()))
            throw new InvalidOperationException("Recipe completion does not match the required schema.");
        var recipe = JsonSerializer.Deserialize<GeneratedRecipe>(choice.Message.content)!;
        if (string.IsNullOrWhiteSpace(recipe.Name) || string.IsNullOrWhiteSpace(recipe.Description) ||
            string.IsNullOrWhiteSpace(recipe.Category) || recipe.Servings <= 0 ||
            new[] { recipe.Ingredients, recipe.Instructions, recipe.SeoKeywords }.Any(x => x.Count == 0 || x.Any(string.IsNullOrWhiteSpace)))
            throw new InvalidOperationException("Recipe completion has missing or invalid required values.");
        ct.ThrowIfCancellationRequested();
        try
        {
            logger.LogInformation("Recipe requested {RequestedModel}, provider {ProviderModel}, reasoning {Reasoning}, duration {DurationMs} ms, tokens {Tokens}, usage {UsageAvailability}",
                settings.RequestedModel, completion.Model, settings.ReasoningEffort, watch.ElapsedMilliseconds,
                completion.Usage?.TotalTokens, completion.Usage == null ? "unavailable" : "reported");
        }
        catch (Exception) { /* Logging cannot change the generation outcome. */ }
        ct.ThrowIfCancellationRequested();
        return new RecipeModel
        {
            Name = recipe.Name, Description = recipe.Description, RecipeCategoryNM = recipe.Category,
            Ingredients = Lines(recipe.Ingredients), Instructions = Lines(recipe.Instructions),
            SEO_Keywords = Lines(recipe.SeoKeywords), Servings = recipe.Servings, AuthorNM = "MOM Recipe", AverageRating = 5
        };
    }

    private static string Lines(List<string> values) => string.Concat(values.Select(x => $"- {x}\n"));
    private sealed class GeneratedRecipe
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Category { get; set; } = "";
        public List<string> Ingredients { get; set; } = [];
        public List<string> Instructions { get; set; } = [];
        public int Servings { get; set; }
        [JsonPropertyName("SEO_Keywords")]
        public List<string> SeoKeywords { get; set; } = [];
    }
}

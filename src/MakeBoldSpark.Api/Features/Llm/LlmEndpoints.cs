using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.SemanticKernel.ChatCompletion;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace MakeBoldSpark.Api.Features.Llm;

public sealed record LlmMessage(string Role, string Content);
public sealed record LlmChatRequest(string SystemPrompt, List<LlmMessage> Messages);
public sealed record LlmChatResponse(string Content);
public sealed record RecipeGenerationRequest(string Prompt);

/// <summary>The authenticated integration boundary used by demonstration clients.</summary>
public static class LlmEndpoints
{
    public const string Policy = "LlmIntegration";
    public const string Scope = "llm.invoke";

    public static IServiceCollection AddLlmIntegration(this IServiceCollection services)
    {
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, ServiceKeyAuthenticationHandler>(ServiceKeyAuthenticationHandler.Scheme, _ => { });
        services.AddAuthorization(options => options.AddPolicy(Policy, policy => policy
            .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme, ServiceKeyAuthenticationHandler.Scheme)
            .RequireAuthenticatedUser().RequireAssertion(context => context.User.IsInRole("Admin") ||
                context.User.FindAll("scope").Any(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(Scope)))));
        services.AddSingleton<ProviderExecutionBudget>();
        foreach (var name in new[] { ModelProfiles.DefaultHttpClient, ModelProfiles.ConversationHttpClient })
            services.AddHttpClient(name, client => client.Timeout = TimeSpan.FromSeconds(90))
                .AddHttpMessageHandler(provider => new ProviderExecutionHandler(
                    provider.GetRequiredService<ProviderExecutionBudget>(), name == ModelProfiles.ConversationHttpClient));
        return services;
    }

    public static IEndpointConventionBuilder MapLlmIntegration(this WebApplication app) =>
        app.MapPost("/api/integrations/llm/v1/chat", CompleteAsync)
            .RequireAuthorization(Policy).WithTags("LLM integrations")
            .WithSummary("Generate a bounded workflow reply using the backend model profile")
            .Produces<LlmChatResponse>().ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status429TooManyRequests).Produces(StatusCodes.Status503ServiceUnavailable)
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(64 * 1024));

    public static IEndpointConventionBuilder MapRecipeGenerationIntegration(this WebApplication app) =>
        app.MapPost("/api/integrations/llm/v1/recipe", async (RecipeGenerationRequest request, MomRecipeRequestService recipes,
            IConfiguration configuration, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Prompt) || request.Prompt.Length > 4000)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["prompt"] = ["Supply a recipe prompt up to 4,000 characters."] });
            if (!configuration.GetValue<bool>("Llm:Enabled") || string.IsNullOrWhiteSpace(configuration["OPENAI_API_KEY"]))
                return Results.Problem(statusCode: 503, title: "Model execution is not configured.");
            try { return Results.Ok(await recipes.GetMomRecipeAIAsync(request.Prompt, ct)); }
            catch (ProviderBudgetExceededException) { return Results.Problem(statusCode: 429, title: "Model execution limit reached."); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            { return Results.Problem(statusCode: 504, title: "Recipe generation timed out."); }
            catch (Exception exception) when (exception is not OperationCanceledException)
            { return Results.Problem(statusCode: 503, title: "Recipe generation is temporarily unavailable."); }
        }).RequireAuthorization(Policy).WithTags("LLM integrations")
          .WithSummary("Generate a structured recipe using the backend recipe model profile")
          .Produces<global::MakeBoldSpark.Recipe.Models.RecipeModel>().ProducesValidationProblem()
          .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status403Forbidden)
          .Produces(StatusCodes.Status429TooManyRequests).Produces(StatusCodes.Status503ServiceUnavailable)
          .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(32 * 1024));

    private static async Task<IResult> CompleteAsync(LlmChatRequest request, IConfiguration configuration,
        IModelProfileResolver profiles, IModelChatClientFactory clients, ILoggerFactory logs, CancellationToken ct)
    {
        if (request.SystemPrompt is null || request.SystemPrompt.Length > 4000 || request.Messages is null ||
            request.Messages.Count is < 1 or > 12 || request.Messages.Any(message => message is null ||
                message.Role is not ("user" or "assistant") || string.IsNullOrWhiteSpace(message.Content) || message.Content.Length > 4000))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["messages"] = ["Supply 1–12 user/assistant messages, up to 4,000 characters each, and a system prompt up to 4,000 characters."] });
        if (!configuration.GetValue<bool>("Llm:Enabled") || string.IsNullOrWhiteSpace(configuration["OPENAI_API_KEY"]))
            return Results.Problem(statusCode: 503, title: "Model execution is not configured.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var settings = profiles.Resolve(ModelProfiles.PromptSparkChat);
            settings = settings with { MaxCompletionTokens = Math.Min(settings.MaxCompletionTokens, 512) };
            var history = new ChatHistory("You are a concise assistant in a fictional workflow demonstration. Do not request personal information. " +
                "Healthcare examples demonstrate routing only; do not provide medical advice.\n" + request.SystemPrompt);
            foreach (var message in request.Messages)
            {
                if (message.Role == "user") history.AddUserMessage(message.Content);
                else history.AddAssistantMessage(message.Content);
            }
            var execution = OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings);
            execution.Store = false;
            var responses = await clients.GetChatClient(settings).GetChatMessageContentsAsync(history,
                execution, cancellationToken: deadline.Token);
            var text = responses.FirstOrDefault()?.Content;
            if (string.IsNullOrWhiteSpace(text)) return Results.Problem(statusCode: 502, title: "No model reply was returned.");
            try { logs.CreateLogger("LlmIntegration").LogInformation("Workflow model request completed in {ElapsedMs} ms", watch.ElapsedMilliseconds); } catch { }
            return Results.Ok(new LlmChatResponse(text[..Math.Min(text.Length, 4000)]));
        }
        catch (ProviderBudgetExceededException)
        { return Results.Problem(statusCode: 429, title: "Model execution limit reached."); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { return Results.Problem(statusCode: 504, title: "Model execution timed out."); }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            try { logs.CreateLogger("LlmIntegration").LogWarning("Model request failed ({FailureType})", exception.GetType().Name); } catch { }
            return Results.Problem(statusCode: 503, title: "Model execution is temporarily unavailable.");
        }
    }
}

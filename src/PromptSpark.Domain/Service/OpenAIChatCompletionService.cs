using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WebSpark.HttpClientUtility.RequestResult;

namespace PromptSpark.Domain.Service;

/// <summary>
/// Represents the service for GPT.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="OpenAIChatCompletionService"/> class.
/// </remarks>
/// <param name="httpClientService">The HTTP client service.</param>
/// <param name="configuration">The configuration.</param>
/// <param name="context">The GPT database context.</param>
public class OpenAIChatCompletionService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    GPTDbContext context,
    ILogger<OpenAIChatCompletionService> logger,
    IModelProfileResolver modelResolver) : IGPTService
{
    private readonly JsonSerializerOptions options = new()
    {
        WriteIndented = false, // Prevents pretty-printing
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull // Excludes null values
    };

    public async Task<UserPromptDto> FindResponseByUserPromptTextAsync(string userPrompt)
    {
        try
        {
            var userPromptId = await context.Chats
                .Where(w => w.UserPrompt == userPrompt)
                .Select(s => s.Id)
                .FirstOrDefaultAsync();

            if (userPromptId == 0)
                return new UserPromptDto();

            return await FindResponseByUserPromptIdAsync(userPromptId);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return new UserPromptDto();

        }
    }
    public async Task<UserPromptDto> FindResponseByUserPromptIdAsync(int id)
    {
        // Attempt to retrieve the userPrompt from the database
        var response = await context.Chats
            .FirstOrDefaultAsync(r => r.Id == id);

        if (response == null)
            return new UserPromptDto();

        response.GPTResponses = await context.DefinitionResponses
            .Where(w => w.UserPrompt == response.UserPrompt &&
            w.DefinitionType == response.DefinitionType)
            .Include(i => i.Definition)
            .ToListAsync();

        // Return the userPrompt if found; otherwise, return null
        return response.ToDto();
    }


    public async Task<List<UserPromptDto>> GetUserPromptsByDefinitionTypeAsync(string definitionType)
    {
        return await context.Chats
            .Where(c => c.DefinitionType == definitionType)
            .Select(c => c.ToDto())
            .ToListAsync();
    }
    public Task<UserPromptDto> RefreshUserPromptResponses(UserPromptDto userPrompt, CancellationToken ct = default) =>
        Refresh(userPrompt, true, ct);

    public Task<UserPromptDto> RefreshGPTResponse(UserPromptDto userPrompt, CancellationToken ct = default) =>
        Refresh(userPrompt, false, ct);

    private async Task<UserPromptDto> Refresh(UserPromptDto userPrompt, bool force, CancellationToken ct)
    {
        var prompt = await context.Chats.Include(x => x.GPTResponses)
            .FirstOrDefaultAsync(x => x.Id == userPrompt.UserPromptId ||
                (userPrompt.UserPromptId == 0 && x.UserPrompt == userPrompt.UserPrompt && x.DefinitionType == userPrompt.DefinitionType), ct);
        if (prompt == null) return userPrompt;
        var definitions = await context.Definitions.Where(x => x.DefinitionType == prompt.DefinitionType).ToListAsync(ct);
        foreach (var definition in definitions)
        {
            ct.ThrowIfCancellationRequested();
            var response = prompt.GPTResponses.FirstOrDefault(x => x.DefinitionId == definition.DefinitionId);
            if (response == null)
            {
                response = new GPTDefinitionResponse(definition, prompt);
                await UpdateGPTResponse(response, ct, persist: true);
            }
            else if (force || response.SystemResponse == "No Answer" || response.Updated.AddDays(1) < DateTime.Now)
            {
                await UpdateGPTResponse(response, ct, persist: true);
            }
        }
        return prompt.ToDto();
    }

    public async Task RerunAllPrompts(CancellationToken ct = default)
    {
        var requests = await context.Chats.AsNoTracking().Select(x => x.ToDto()).ToListAsync(ct);
        foreach (var request in requests) await RefreshGPTResponse(request, ct);
    }

    public async Task RerunAllPrompts(int definitionId, CancellationToken ct = default)
    {
        var responses = await context.DefinitionResponses.Where(x => x.DefinitionId == definitionId).ToListAsync(ct);
        foreach (var response in responses) await UpdateGPTResponse(response, ct, persist: true);
    }

    public Task<GPTDefinitionResponse> UpdateGPTResponseJson<T>(GPTDefinitionResponse response, CancellationToken ct = default) =>
        Generate(response, typeof(T), json => JsonSchemaGenerator.ValidateJsonAgainstSchema<T>(json, options), ct, false);

    public Task<GPTDefinitionResponse> UpdateGPTResponse(GPTDefinitionResponse response, CancellationToken ct = default, bool persist = false) =>
        Generate(response, null, null, ct, persist);

    private async Task<GPTDefinitionResponse> Generate(GPTDefinitionResponse snapshot, Type? outputType,
        Func<string, bool>? typedValidator, CancellationToken caller, bool persist)
    {
        var definition = snapshot.DefinitionId > 0
            ? await context.Definitions.AsNoTracking().FirstOrDefaultAsync(x => x.DefinitionId == snapshot.DefinitionId, caller)
            : null;
        var dto = definition?.ToDto() ?? new DefinitionDto
        {
            Model = snapshot.RequestedModel ?? snapshot.Model, Temperature = snapshot.Temperature,
            ReasoningEffort = snapshot.EffectiveReasoningEffort, Prompt = snapshot.SystemPrompt ?? "",
            OutputType = snapshot.OutputType
        };
        var settings = modelResolver.Resolve(ModelProfiles.For(dto), dto);
        using var deadline = ResolvedModelSettings.CreateDeadline(caller);
        var ct = deadline.Token;
        var prompt = snapshot.ResponseId > 0
            ? await context.Chats.AsNoTracking().FirstOrDefaultAsync(x => x.Id == snapshot.ResponseId, ct)
            : null;
        var userText = prompt?.UserPrompt ?? snapshot.UserPrompt ?? "";
        object? format = null;
        var systemPrompt = dto.Prompt;
        if (outputType != null)
        {
            if (!settings.SupportsStrictSchema) throw new ArgumentException("Selected model does not support typed structured output.");
            var method = typeof(JsonSchemaGenerator).GetMethod(nameof(JsonSchemaGenerator.GenerateJsonSchema))!.MakeGenericMethod(outputType);
            var schemaJson = (string)method.Invoke(null, [options, ct])!;
            using var schema = JsonDocument.Parse(schemaJson);
            format = new { type = "json_schema", json_schema = new { name = "structured_result", strict = true, schema = schema.RootElement.Clone() } };
        }
        else if (dto.OutputType == OutputType.JSON)
        {
            format = new { type = "json_object" };
            systemPrompt += "\nReturn a valid JSON object only.";
        }
        var payload = OpenAIRequestSettingsBuilder.BuildRest(settings,
            [new Message { role = "system", content = systemPrompt }, new Message { role = "user", content = userText }], format);
        using var request = new HttpRequestMessage(HttpMethod.Post, configuration["OPENAI_URL"] ?? "https://api.openai.com/v1/chat/completions");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", configuration["OPENAI_API_KEY"] ?? "not configured");
        request.Content = new StringContent(JsonSerializer.Serialize(payload, options), Encoding.UTF8, "application/json");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        // Provider-specific single attempt. Unrelated callers retain the shared Polly decorator.
        using var httpResponse = await httpClientFactory.CreateClient(ModelProfiles.HttpClientName(settings.Profile)).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        httpResponse.EnsureSuccessStatusCode();
        var completion = JsonSerializer.Deserialize<OpenAiApiResponse>(await httpResponse.Content.ReadAsStringAsync(ct), options)
            ?? throw new InvalidOperationException("Provider returned no completion.");
        var choice = completion.Choices.FirstOrDefault();
        if (choice == null || choice.FinishReason != "stop" || !string.IsNullOrEmpty(choice.Message.refusal) || string.IsNullOrWhiteSpace(choice.Message.content))
            throw new InvalidOperationException("Provider completion is incomplete or refused.");
        var content = choice.Message.content;
        if (typedValidator != null && !typedValidator(content)) throw new InvalidOperationException("Structured output failed validation.");
        if (format != null && typedValidator == null)
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("JSON output must be an object.");
        }
        ct.ThrowIfCancellationRequested();
        var entry = context.Entry(snapshot);
        var original = entry.CurrentValues.Clone();
        var previousState = entry.State;
        try
        {
            // Only complete validated output changes the historical snapshot.
            snapshot.SystemResponse = content;
            snapshot.UserPrompt = userText;
            snapshot.Model = string.IsNullOrWhiteSpace(completion.Model) ? settings.RequestedModel : completion.Model;
            snapshot.RequestedModel = settings.RequestedModel;
            snapshot.EffectiveReasoningEffort = settings.ReasoningEffort;
            snapshot.TotalTokens = completion.Usage?.TotalTokens ?? 0;
            snapshot.CompletionTokens = completion.Usage?.CompletionTokens ?? 0;
            snapshot.PromptTokens = completion.Usage?.PromptTokens ?? 0;
            snapshot.SystemPrompt = dto.Prompt;
            snapshot.Temperature = definition?.Temperature ?? snapshot.Temperature;
            snapshot.OutputType = dto.OutputType;
            snapshot.GPTName = definition?.GPTName ?? snapshot.GPTName;
            snapshot.DefinitionType = definition?.DefinitionType ?? snapshot.DefinitionType;
            snapshot.Updated = DateTime.Now;
            snapshot.ElapsedMilliseconds = watch.ElapsedMilliseconds;
            try
            {
                logger.LogInformation("Model completion {Profile} {DefinitionId} requested {RequestedModel} provider {ProviderModel} effort {ReasoningEffort} duration {ElapsedMs} usage {UsageSource} tokens {TotalTokens}",
                    settings.Profile, snapshot.DefinitionId, settings.RequestedModel, completion.Model, settings.ReasoningEffort, watch.ElapsedMilliseconds,
                    completion.Usage == null ? "Unavailable" : "Provider", completion.Usage?.TotalTokens);
            }
            catch { /* Telemetry cannot convert valid output into a failed generation. */ }
            ct.ThrowIfCancellationRequested();
            if (persist)
            {
                if (entry.State == EntityState.Detached) context.DefinitionResponses.Add(snapshot);
                await context.SaveChangesAsync(ct);
            }
            return snapshot;
        }
        catch
        {
            entry.CurrentValues.SetValues(original);
            entry.State = previousState;
            if (previousState == EntityState.Detached)
            {
                snapshot.Response.GPTResponses.Remove(snapshot);
                snapshot.Definition.GPTResponses.Remove(snapshot);
            }
            throw;
        }
    }
}

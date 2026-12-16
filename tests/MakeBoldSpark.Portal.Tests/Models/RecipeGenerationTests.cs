using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Service;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class RecipeGenerationTests
{
    internal const string ValidRecipe = """
        {"Name":"Synthetic soup","Description":"A complete synthetic recipe","Category":"Main Course","Ingredients":["1 cup water"],"Instructions":["Heat the water"],"Servings":2,"SEO_Keywords":["soup"]}
        """;

    [TestMethod]
    [DataRow("gpt-6-luna", "low", false)]
    [DataRow("gpt-6-luna", "none", true)]
    public async Task DefinitionEight_SelectsActualModelReasoningTemperatureAndRecipeSchema(string model, string effort, bool sampling)
    {
        using var fixture = new RecipeGenerationFixture();
        fixture.Definition.Model = model; fixture.Definition.ReasoningEffort = effort; fixture.Definition.Temperature = "0.35";
        var generated = await fixture.Service.CreateMomGPTRecipe(new RecipeModel(), "Synthetic recipe prompt", "Main Course");
        using var body = JsonDocument.Parse(fixture.Transport.Body!);
        body.RootElement.GetProperty("model").GetString().Should().Be(model);
        body.RootElement.GetProperty("max_completion_tokens").GetInt32().Should().Be(8192);
        body.RootElement.TryGetProperty("temperature", out var temperature).Should().Be(sampling);
        if (sampling) temperature.GetDouble().Should().Be(.35);
        body.RootElement.TryGetProperty("reasoning_effort", out var reasoning).Should().BeTrue();
        reasoning.GetString().Should().Be(effort);
        var schema = body.RootElement.GetProperty("response_format").GetProperty("json_schema");
        schema.GetProperty("strict").GetBoolean().Should().BeTrue();
        schema.GetProperty("schema").GetProperty("required").GetArrayLength().Should().Be(7);
        schema.GetProperty("schema").GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        generated.Name.Should().Be("Synthetic soup"); generated.IsApproved.Should().BeTrue();
        fixture.Transport.Attempts.Should().Be(1);
    }

    [TestMethod]
    [DataRow("refusal")]
    [DataRow("length")]
    [DataRow("choices")]
    [DataRow("message")]
    [DataRow("malformed")]
    [DataRow("missing")]
    [DataRow("types")]
    [DataRow("servings")]
    [DataRow("blank-name")]
    [DataRow("blank-description")]
    [DataRow("blank-category")]
    [DataRow("blank-ingredients")]
    [DataRow("blank-instructions")]
    [DataRow("blank-keywords")]
    [DataRow("unknown-property")]
    [DataRow("http")]
    public async Task InvalidProviderRecipe_DoesNotMutateOrApproveExistingModel(string failure)
    {
        using var fixture = new RecipeGenerationFixture(); fixture.Transport.Failure = failure;
        var recipe = new RecipeModel { Id = 99, Name = "Existing recipe", Description = "Historical", Ingredients = "old", Instructions = "old", Servings = 3 };
        var before = JsonSerializer.Serialize(recipe);
        Func<Task> generate = async () => await fixture.Service.CreateMomGPTRecipe(recipe, "Synthetic prompt", "Main Course");
        await generate.Should().ThrowAsync<Exception>();
        JsonSerializer.Serialize(recipe).Should().Be(before);
        fixture.Transport.Attempts.Should().Be(1);
    }

    [TestMethod]
    public async Task ActiveConsoleRecipePath_UsesGenerationProfileAndSingleAttempt()
    {
        using var fixture = new RecipeGenerationFixture();
        var result = await fixture.Requests.GetMomRecipeAIAsync("Synthetic prompt");
        result.Name.Should().Be("Synthetic soup");
        fixture.Transport.Body.Should().Contain("gpt-6-luna").And.Contain("max_completion_tokens");
        fixture.Transport.Attempts.Should().Be(1);
        fixture.Transport.Failure = "http";
        Func<Task> call = async () => await fixture.Requests.GetMomRecipeAIAsync("Synthetic");
        await call.Should().ThrowAsync<HttpRequestException>();
        fixture.Transport.Attempts.Should().Be(2);
    }

    [TestMethod]
    public async Task InvalidModelAndLateCancellation_CannotProduceNewRecipe()
    {
        using var fixture = new RecipeGenerationFixture();
        fixture.Definition.Model = "unknown";
        Func<Task> invalid = async () => await fixture.Service.CreateMomGPTRecipe(new(), "Synthetic", "Main Course");
        await invalid.Should().ThrowAsync<ArgumentException>();
        fixture.Transport.Attempts.Should().Be(0);
        fixture.Definition.Model = "";
        using var cancellation = new CancellationTokenSource(); fixture.Transport.BeforeReturn = cancellation.Cancel;
        var recipe = new RecipeModel { Name = "Historical", IsApproved = false };
        Func<Task> late = async () => await fixture.Service.CreateMomGPTRecipe(recipe, "Synthetic", "Main Course", cancellation.Token);
        await late.Should().ThrowAsync<OperationCanceledException>();
        recipe.Name.Should().Be("Historical"); recipe.IsApproved.Should().BeFalse();
    }

    [TestMethod]
    public async Task CallerCancellation_StopsStalledRestWithOneAttempt()
    {
        using var fixture = new RecipeGenerationFixture(); fixture.Transport.Stall = true;
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        Func<Task> call = async () => await fixture.Requests.GetMomRecipeAIAsync("Synthetic", caller.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
        fixture.Transport.Attempts.Should().Be(1);
    }

    [TestMethod]
    [TestCategory("OperationDeadline")]
    public async Task GenerationOwnedDeadline_StopsStalledRestAndNeverCallsSave()
    {
        using var fixture = new RecipeGenerationFixture(); fixture.Transport.Stall = true;
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var model = new RecipeModel { Name = "Historical" };
        var saves = 0;
        Func<Task> call = async () => await fixture.Service.CreateMomGPTRecipe(model, "Synthetic", "Main Course",
            persist: (recipe, ct) => { saves++; return Task.FromResult(recipe); });
        await call.Should().ThrowAsync<OperationCanceledException>();
        timer.Elapsed.Should().BeGreaterThan(TimeSpan.FromSeconds(85)).And.BeLessThan(TimeSpan.FromSeconds(100));
        saves.Should().Be(0); fixture.Transport.Attempts.Should().Be(1); model.Name.Should().Be("Historical");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    public async Task HistoricalResponse_UsesRecordedModelAndIsNotRelabeledByRecipeGeneration(string? requestedModel)
    {
        using var fixture = new RecipeGenerationFixture();
        var snapshot = new PromptSpark.Domain.Data.GPTDefinitionResponse
        { Model = "gpt-6-luna", Temperature = "0.3", SystemResponse = "Historical", TotalTokens = 99, RequestedModel = requestedModel };
        var before = JsonSerializer.Serialize(snapshot);
        await fixture.Service.GetMomRecipeAIAsync(snapshot);
        using var body = JsonDocument.Parse(fixture.Transport.Body!);
        body.RootElement.GetProperty("model").GetString().Should().Be("gpt-6-luna");
        body.RootElement.GetProperty("temperature").GetDouble().Should().Be(0.3);
        fixture.Transport.Attempts.Should().Be(1);
        JsonSerializer.Serialize(snapshot).Should().Be(before);
    }

    [TestMethod]
    public async Task HistoricalResponse_FromRetiredModelIsRefusedBeforeAnyRequest()
    {
        using var fixture = new RecipeGenerationFixture();
        var snapshot = new PromptSpark.Domain.Data.GPTDefinitionResponse { Model = "gpt-4o", SystemResponse = "Historical" };
        var before = JsonSerializer.Serialize(snapshot);
        Func<Task> replay = async () => await fixture.Service.GetMomRecipeAIAsync(snapshot);
        await replay.Should().ThrowAsync<ArgumentException>();
        fixture.Transport.Attempts.Should().Be(0);
        JsonSerializer.Serialize(snapshot).Should().Be(before);
    }

    [TestMethod]
    [DataRow("gpt-6-luna", "low", false)]
    [DataRow("gpt-6-luna", "none", true)]
    public async Task FreshResponse_ReplaysRequestedModelAndPreservesProviderSnapshot(string requestedModel, string effort, bool sampling)
    {
        using var fixture = new RecipeGenerationFixture();
        var snapshot = new PromptSpark.Domain.Data.GPTDefinitionResponse
        {
            Model = "provider-test-model", RequestedModel = requestedModel, EffectiveReasoningEffort = effort,
            Temperature = "0.3", SystemResponse = "Historical", TotalTokens = 99,
            SystemPrompt = "Synthetic saved system prompt", UserPrompt = "Synthetic saved user prompt"
        };
        var before = JsonSerializer.Serialize(snapshot);
        var generated = await fixture.Service.GetMomRecipeAIAsync(snapshot);
        using var body = JsonDocument.Parse(fixture.Transport.Body!);
        body.RootElement.GetProperty("model").GetString().Should().Be(requestedModel);
        body.RootElement.GetProperty("reasoning_effort").GetString().Should().Be(effort);
        body.RootElement.TryGetProperty("temperature", out var temperature).Should().Be(sampling);
        if (sampling) temperature.GetDouble().Should().Be(0.3);
        body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString().Should().Be(snapshot.SystemPrompt);
        body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString().Should().Be(snapshot.UserPrompt);
        generated.Name.Should().Be("Synthetic soup");
        fixture.Transport.Attempts.Should().Be(1);
        JsonSerializer.Serialize(snapshot).Should().Be(before);
    }
}

internal sealed class RecipeGenerationFixture : IDisposable
{
    public RecipeTransport Transport { get; } = new();
    private readonly HttpClient _client;
    public DefinitionDto Definition { get; } = new() { DefinitionId = 8, Prompt = "Synthetic recipe instructions" };
    public RecipePromptSparkService Service { get; }
    public MomRecipeRequestService Requests { get; }
    public TestModelLogger<MomRecipeRequestService> Logger { get; } = new();
    public RecipeGenerationFixture()
    {
        _client = new HttpClient(Transport) { Timeout = TimeSpan.FromSeconds(90) };
        var factory = new Mock<IHttpClientFactory>(); factory.Setup(x => x.CreateClient("HttpClientService")).Returns(_client);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OPENAI_API_KEY"] = "synthetic" }).Build();
        var resolver = new ModelProfileResolver(config);
        Requests = new MomRecipeRequestService(factory.Object, config, resolver, Logger);
        var definitions = new Mock<IGPTDefinitionService>(); definitions.Setup(x => x.GetDefinitionDtoAsync(8)).ReturnsAsync(() => Definition);
        Service = new RecipePromptSparkService(definitions.Object, Requests, resolver, NullLogger<RecipePromptSparkService>.Instance);
    }
    public void Dispose() => _client.Dispose();
}

internal sealed class RecipeTransport : HttpMessageHandler
{
    public int Attempts { get; private set; }
    public string? Body { get; private set; }
    public string? Failure { get; set; }
    public Action? BeforeReturn { get; set; }
    public bool Stall { get; set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Attempts++; Body = await request.Content!.ReadAsStringAsync(ct);
        if (Stall) await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        var json = System.Text.Json.Nodes.JsonNode.Parse(RecipeGenerationTests.ValidRecipe)!.AsObject();
        if (Failure == "missing") json.Remove("Description");
        if (Failure == "types") json["Ingredients"] = "wrong type";
        if (Failure == "servings") json["Servings"] = 0;
        if (Failure == "unknown-property") json["Extra"] = true;
        if (Failure == "blank-name") json["Name"] = " ";
        if (Failure == "blank-description") json["Description"] = " ";
        if (Failure == "blank-category") json["Category"] = " ";
        foreach (var (failure, field) in new[] { ("blank-ingredients", "Ingredients"), ("blank-instructions", "Instructions"), ("blank-keywords", "SEO_Keywords") })
            if (Failure == failure) json[field] = System.Text.Json.Nodes.JsonNode.Parse("""[" "]""");
        object? message = Failure == "message" ? null : new { role = "assistant", content = Failure == "malformed" ? "not JSON" : json.ToJsonString(), refusal = Failure == "refusal" ? "refused" : null };
        var choices = Failure == "choices" ? Array.Empty<object>() : new object[] { new { message, finish_reason = Failure == "length" ? "length" : "stop" } };
        var response = JsonSerializer.Serialize(new { model = "provider-recipe-model", choices, usage = new { prompt_tokens = 2, completion_tokens = 3, total_tokens = 5 } });
        BeforeReturn?.Invoke();
        return new HttpResponseMessage(Failure == "http" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)
            { Content = new StringContent(response, Encoding.UTF8, "application/json") };
    }
}

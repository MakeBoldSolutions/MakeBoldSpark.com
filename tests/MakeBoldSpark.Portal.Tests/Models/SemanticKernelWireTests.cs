using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class SemanticKernelWireTests
{
    public static IEnumerable<object[]> SupportedRequests()
    {
        foreach (var profileBudget in new[] { 4096, 1024, 8192 })
        {
            foreach (var effort in new[] { "none", "low", "medium", "high", "xhigh", "max" })
                yield return new object[] { "gpt-6-luna", effort, profileBudget, effort == "none" };
        }
    }

    [TestMethod]
    [DynamicData(nameof(SupportedRequests))]
    public async Task TypedEffort_TransmitsExactModernSettings(string model, string effort, int budget, bool sampling)
    {
        using var transport = new CaptureTransport();
        using var client = new HttpClient(transport);
        var service = new OpenAIChatCompletionService(model, "synthetic-test-key", httpClient: client);
        var settings = new OpenAIPromptExecutionSettings
        {
            ReasoningEffort = TypedEffort(effort), MaxTokens = budget,
            Temperature = sampling ? 0.0 : null, TopP = sampling ? 0.9 : null,
            ResponseFormat = typeof(WireResult)
        };
        var history = new ChatHistory();
        history.AddUserMessage("Return synthetic JSON.");
        var result = await service.GetChatMessageContentsAsync(history, settings);
        using var captured = JsonDocument.Parse(transport.Body!);
        var root = captured.RootElement;
        root.GetProperty("model").GetString().Should().Be(model);
        root.GetProperty("reasoning_effort").GetString().Should().Be(effort);
        root.GetProperty("max_completion_tokens").GetInt32().Should().Be(budget);
        root.TryGetProperty("max_tokens", out _).Should().BeFalse();
        root.TryGetProperty("temperature", out var temperature).Should().Be(sampling);
        if (sampling) temperature.GetDouble().Should().Be(0);
        root.TryGetProperty("top_p", out _).Should().Be(sampling);
        root.TryGetProperty("frequency_penalty", out _).Should().BeFalse();
        var format = root.GetProperty("response_format");
        format.GetProperty("type").GetString().Should().Be("json_schema");
        var schema = format.GetProperty("json_schema");
        schema.GetProperty("strict").GetBoolean().Should().BeTrue();
        AssertStrictObject(schema.GetProperty("schema"));
        result[0].ModelId.Should().Be(model);
        ((OpenAI.Chat.ChatCompletion)result[0].InnerContent!).Model.Should().Be("synthetic-provider-model");
        transport.Attempts.Should().Be(1);

        settings.ResponseFormat = "json_object";
        await service.GetChatMessageContentsAsync(history, settings);
        using var generic = JsonDocument.Parse(transport.Body!);
        generic.RootElement.GetProperty("response_format").GetProperty("type").GetString().Should().Be("json_object");
        generic.RootElement.GetProperty("reasoning_effort").GetString().Should().Be(effort);
        generic.RootElement.TryGetProperty("temperature", out _).Should().Be(sampling);
    }

    [TestMethod]
    public async Task StringNone_IsSentUnchanged()
    {
        using var transport = new CaptureTransport();
        using var client = new HttpClient(transport);
        var service = new OpenAIChatCompletionService("gpt-6-luna", "synthetic-test-key", httpClient: client);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        await service.GetChatMessageContentsAsync(history,
            new OpenAIPromptExecutionSettings { ReasoningEffort = "none", MaxTokens = 1024 });
        using var captured = JsonDocument.Parse(transport.Body!);
        captured.RootElement.GetProperty("reasoning_effort").GetString().Should().Be("none");
    }

    private static object TypedEffort(string value)
    {
#pragma warning disable OPENAI001 // Installed SDK typed adapter required for validated none/max values.
        return new OpenAI.Chat.ChatReasoningEffortLevel(value);
#pragma warning restore OPENAI001
    }

    private static void AssertStrictObject(JsonElement schema)
    {
        schema.GetProperty("type").GetString().Should().Be("object");
        schema.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        var properties = schema.GetProperty("properties");
        var required = schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()).ToArray();
        required.Should().BeEquivalentTo(properties.EnumerateObject().Select(x => x.Name));
        foreach (var property in properties.EnumerateObject())
        {
            if (property.Value.GetProperty("type").GetString() == "object") AssertStrictObject(property.Value);
            if (property.Value.GetProperty("type").GetString() == "array")
            {
                var item = property.Value.GetProperty("items");
                if (item.GetProperty("type").GetString() == "object") AssertStrictObject(item);
            }
        }
    }

    public sealed class WireResult
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Category { get; set; } = "";
        public string[] Ingredients { get; set; } = [];
        public int Servings { get; set; }
        public string[] Instructions { get; set; } = [];
        public string[] SEO_Keywords { get; set; } = [];
        public WireStep[] Steps { get; set; } = [];
    }
    public sealed class WireStep { public string Text { get; set; } = ""; public int Minutes { get; set; } }
}

internal sealed class CaptureTransport : HttpMessageHandler
{
    public string? Body { get; private set; }
    public int Attempts { get; private set; }
    public string? ResponseJson { get; init; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Attempts++;
        Body = await request.Content!.ReadAsStringAsync(ct);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(ResponseJson ?? """
                {"id":"fake","object":"chat.completion","created":1,"model":"synthetic-provider-model","choices":[{"index":0,"message":{"role":"assistant","content":"{\"Name\":\"Synthetic\"}"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}
                """, Encoding.UTF8, "application/json")
        };
    }
}

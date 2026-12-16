using System.Text.Json;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class RequestSettingsTests
{
    [TestMethod]
    [DataRow("gpt-6-luna", "none", true)]
    [DataRow("gpt-6-luna", "low", false)]
    public void RestAndSk_UseSameValidatedSettings(string model, string effort, bool sampling)
    {
        var settings = ModelProfileResolverTests.Resolver(("OpenAI:Profiles:PromptSparkChat:Model", model),
            ("OpenAI:Profiles:PromptSparkChat:ReasoningEffort", effort),
            ("OpenAI:Profiles:PromptSparkChat:FrequencyPenalty", "0.3"))
            .Resolve(ModelProfiles.PromptSparkChat);
        var request = OpenAIRequestSettingsBuilder.BuildRest(settings, []);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(request));
        var root = json.RootElement;
        root.GetProperty("model").GetString().Should().Be(model);
        root.GetProperty("reasoning_effort").GetString().Should().Be(effort);
        root.GetProperty("max_completion_tokens").GetInt32().Should().Be(4096);
        root.TryGetProperty("temperature", out _).Should().Be(sampling);
        root.TryGetProperty("frequency_penalty", out _).Should().BeFalse();
        root.TryGetProperty("max_tokens", out _).Should().BeFalse();
        OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings).Temperature.Should().Be(request.temperature);
    }
}

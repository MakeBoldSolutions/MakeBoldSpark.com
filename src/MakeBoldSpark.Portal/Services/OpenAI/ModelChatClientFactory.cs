using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.SemanticKernel.ChatCompletion;
using OpenAI;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Services.OpenAI;

public sealed class ModelChatClientFactory(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILoggerFactory loggerFactory) : IModelChatClientFactory
{
    public IChatCompletionService GetChatClient(ResolvedModelSettings settings)
    {
        var options = new OpenAIClientOptions
        {
            Transport = new HttpClientPipelineTransport(httpClientFactory.CreateClient(ModelProfiles.HttpClientName(settings.Profile))),
            RetryPolicy = new ClientRetryPolicy(maxRetries: 3)
        };
        if (configuration["OPENAI_URL"] is { Length: > 0 } endpoint)
        {
            var uri = new Uri(endpoint, UriKind.Absolute);
            options.Endpoint = new Uri(uri.AbsoluteUri.Replace("/chat/completions", "", StringComparison.Ordinal));
        }
        var client = new OpenAIClient(new ApiKeyCredential(configuration["OPENAI_API_KEY"] ?? "not configured"), options);
        return new Microsoft.SemanticKernel.Connectors.OpenAI.OpenAIChatCompletionService(
            settings.RequestedModel, client, loggerFactory);
    }
}

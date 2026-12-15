using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PromptSpark.Recipe.Console.Commands;

// Every command path exits before configuration containing provider credentials or recipe requests.
if (args.Length > 0 && args[0] != "generate-recipe")
{
    Environment.ExitCode = await ModelMigrationCommand.RunAsync(args, Console.Out);
    return;
}

// Setup Configuration
var builder = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables()
    .AddUserSecrets<Program>();
var configuration = builder.Build();
if (args.Length < 2)
{
    Console.WriteLine("Usage: generate-recipe <prompt>, or models <preview|apply|rollback> ...");
    return;
}
if (!Uri.TryCreate(configuration["ApiSpark:BaseUrl"], UriKind.Absolute, out var backend) ||
    backend.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(backend.UserInfo) ||
    string.IsNullOrWhiteSpace(configuration["ApiSpark:IntegrationToken"]))
    throw new InvalidOperationException("Configure an HTTPS ApiSpark:BaseUrl and server-side ApiSpark:IntegrationToken.");
using var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(95) };
client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", configuration["ApiSpark:IntegrationToken"]);
using var response = await client.PostAsJsonAsync(new Uri(backend, "/api/integrations/llm/v1/recipe"), new { prompt = string.Join(' ', args.Skip(1)) });
if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"ApiSpark recipe generation returned HTTP {(int)response.StatusCode}.");
Console.WriteLine(await response.Content.ReadAsStringAsync());

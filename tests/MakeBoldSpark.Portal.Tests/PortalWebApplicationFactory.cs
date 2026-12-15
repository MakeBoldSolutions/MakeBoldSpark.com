using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace WebSpark.Portal.Tests;

/// <summary>Deterministic host configuration; tests do not load live data or require user secrets.</summary>
public sealed class PortalWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        var testRoot = Path.Combine(Path.GetTempPath(), "apispark-host-" + Guid.NewGuid().ToString("N"));
        builder.UseSetting("MakeBoldSpark:LogFilePath", Path.Combine(testRoot, "logs", "test-.txt"));
        builder.UseSetting("WebSpark:DataRoot", Path.Combine(testRoot, "data"));
        builder.UseSetting("Jwt:SigningKey", "synthetic-portal-signing-key-with-at-least-32-characters");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "synthetic-portal-signing-key-with-at-least-32-characters",
            ["Database:ApplyMigrationsOnStartup"] = "false",
            ["Database:SeedOnStartup"] = "false",
            ["Llm:Enabled"] = "false",
            ["RecipeChat:ApiKeys:0:KeyId"] = "synthetic-integration",
            ["RecipeChat:ApiKeys:0:ApiKey"] = "dev-test-key-12345",
            ["RecipeChat:ApiKeys:0:IsActive"] = "true"
        }));
    }
}

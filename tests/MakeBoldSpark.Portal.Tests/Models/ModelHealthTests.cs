using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Controllers;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class ModelHealthTests
{
    [TestMethod]
    public async Task Ready_ValidatesProfilesWithoutProviderAndHonorsFalseDatabaseResult()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var context = new RecipeChatContext(new DbContextOptionsBuilder<RecipeChatContext>().UseSqlite(connection).Options);
        var healthy = new HealthController(NullLogger<HealthController>.Instance, context, ModelProfileResolverTests.Resolver());
        (await healthy.GetReady()).Should().BeOfType<OkObjectResult>();

        using var disconnected = new RecipeChatContext(new DbContextOptionsBuilder<RecipeChatContext>()
            .UseSqlite("Data Source=" + Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "missing.db")).Options);
        var unavailable = new HealthController(NullLogger<HealthController>.Instance, disconnected, ModelProfileResolverTests.Resolver());
        ((ObjectResult)await unavailable.GetReady()).StatusCode.Should().Be(503);
    }

    [TestMethod]
    public async Task Ready_InvalidProfile_ReturnsSafeErrorAndLivenessSurvives()
    {
        using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        using var context = new RecipeChatContext(new DbContextOptionsBuilder<RecipeChatContext>().UseSqlite(connection).Options);
        var controller = new HealthController(NullLogger<HealthController>.Instance, context,
            ModelProfileResolverTests.Resolver(("OpenAI:Profiles:RecipeGeneration:Model", "private-invalid-setting")));
        var result = (ObjectResult)await controller.GetReady();
        result.StatusCode.Should().Be(503);
        System.Text.Json.JsonSerializer.Serialize(result.Value).Should().NotContain("private-invalid-setting");
        controller.Get().Should().BeOfType<OkObjectResult>();
    }
}

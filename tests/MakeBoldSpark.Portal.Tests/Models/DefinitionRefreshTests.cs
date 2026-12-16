using Microsoft.EntityFrameworkCore;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class DefinitionRefreshTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ActualRefreshCallers_UseCurrentSettingsAndPersistFreshResponses(bool byPrompt)
    {
        using var fixture = await DefinitionFixture.Create();
        fixture.Definition.Model = "gpt-6-luna"; fixture.Definition.ReasoningEffort = "low";
        var prompt = new GPTUserPrompt { UserPrompt = "Current synthetic prompt", DefinitionType = fixture.Definition.DefinitionType };
        fixture.Context.Chats.Add(prompt);
        if (byPrompt) fixture.Context.Definitions.Add(new GPTDefinition { GPTName = "Second synthetic definition",
            DefinitionType = fixture.Definition.DefinitionType, Model = "gpt-6-luna", ReasoningEffort = "none" });
        else fixture.Context.Chats.Add(new GPTUserPrompt { UserPrompt = "Second synthetic prompt", DefinitionType = fixture.Definition.DefinitionType });
        await fixture.Context.SaveChangesAsync();
        fixture.Response.Definition = fixture.Definition; fixture.Response.Response = prompt; fixture.Response.ResponseId = prompt.Id;
        fixture.Context.DefinitionResponses.Add(fixture.Response); await fixture.Context.SaveChangesAsync();
        if (byPrompt) await new UserPromptService(fixture.Context, fixture.Service).RefreshDefinitionResponses(prompt.Id);
        else await new GPTDefinitionService(fixture.Context, fixture.Service).RefreshDefinitionResponses(8);
        fixture.Context.ChangeTracker.Clear();
        var stored = await fixture.Context.DefinitionResponses.ToListAsync();
        stored.Should().HaveCount(2).And.OnlyContain(x => x.SystemResponse == "Synthetic answer" && x.Model == "provider-test-model" && x.TotalTokens == 5);
        var refreshed = stored.Single(x => x.DefinitionId == 8 && x.ResponseId == prompt.Id);
        refreshed.RequestedModel.Should().Be("gpt-6-luna"); refreshed.EffectiveReasoningEffort.Should().Be("low");
        fixture.Transport.Attempts.Should().Be(2);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RefreshCallerCancellation_DoesNotSaveLateResponse(bool byPrompt)
    {
        using var fixture = await DefinitionFixture.Create();
        var prompt = new GPTUserPrompt { UserPrompt = "Synthetic prompt", DefinitionType = fixture.Definition.DefinitionType };
        fixture.Context.Chats.Add(prompt); await fixture.Context.SaveChangesAsync();
        fixture.Response.Definition = fixture.Definition; fixture.Response.Response = prompt; fixture.Response.ResponseId = prompt.Id;
        fixture.Context.DefinitionResponses.Add(fixture.Response); await fixture.Context.SaveChangesAsync();
        using var caller = new CancellationTokenSource(); fixture.Transport.BeforeReturn = caller.Cancel;
        Func<Task> refresh = async () =>
        {
            if (byPrompt) await new UserPromptService(fixture.Context, fixture.Service).RefreshDefinitionResponses(prompt.Id, caller.Token);
            else await new GPTDefinitionService(fixture.Context, fixture.Service).RefreshDefinitionResponses(8, caller.Token);
        };
        await refresh.Should().ThrowAsync<OperationCanceledException>();
        await fixture.Context.SaveChangesAsync(); fixture.Context.ChangeTracker.Clear();
        (await fixture.Context.DefinitionResponses.SingleAsync()).SystemResponse.Should().Be("old answer");
        fixture.Transport.Attempts.Should().Be(1);
    }
}

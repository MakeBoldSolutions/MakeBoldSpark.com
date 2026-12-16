using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PromptSpark.Domain.PromptSparkChat;
using System.Text.Json;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public sealed class WorkflowOwnershipTests
{
    [TestMethod]
    public void EditingTwoWorkflows_PreservesTheSelectedFileAndRejectsTraversal()
    {
        var directory = Path.Combine(Path.GetTempPath(), "workflow-edit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var service = new WorkflowService(Options.Create(new WorkflowOptions { DirectoryPath = directory }), new JsonSerializerOptions());
            const string seed = """{"nodes":[{"id":"start","question":"Start","answers":[]}],"startNode":"start","workflowId":"sample"}""";
            File.WriteAllText(Path.Combine(directory, "first.json"), seed);
            File.WriteAllText(Path.Combine(directory, "second.json"), seed);
            service.AddNode(new Node { Id = "only-first", Question = "First" }, "first.json");
            service.AddNode(new Node { Id = "only-second", Question = "Second" }, "second.json");
            service.LoadWorkflow("first.json").Nodes.Select(node => node.Id).Should().Equal("start", "only-first");
            service.LoadWorkflow("second.json").Nodes.Select(node => node.Id).Should().Equal("start", "only-second");
            Action traversal = () => service.LoadWorkflow("../outside.json"); traversal.Should().Throw<ArgumentException>();
            Action deleteStart = () => service.DeleteNode("start", "first.json"); deleteStart.Should().Throw<ArgumentException>();
            Directory.GetFiles(directory, "*.tmp").Should().BeEmpty();
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [TestMethod]
    public async Task TwoAuthenticatedOwners_CannotSelectEachOthersConversation()
    {
        var workflows = new Mock<IWorkflowService>();
        workflows.Setup(service => service.LoadWorkflow()).Returns(() => new Workflow());
        workflows.Setup(service => service.LoadWorkflow("sample.json")).Returns(() => new Workflow());
        var conversations = new ConversationService(workflows.Object, Mock.Of<PromptSpark.Domain.PromptSparkChat.IChatService>(), NullLogger<ConversationService>.Instance);
        PromptSparkHub Hub(string owner)
        {
            var context = new Mock<HubCallerContext>(); context.SetupGet(value => value.UserIdentifier).Returns(owner);
            return new PromptSparkHub(Mock.Of<IHubContext<PromptSparkHub>>(), conversations, NullLogger<PromptSparkHub>.Instance) { Context = context.Object };
        }
        await Hub("alice").SetUserName("same-client-id", "Alice", "sample.json");
        await Hub("bob").SetUserName("same-client-id", "Bob", "sample.json");
        conversations.Lookup(ConversationOwnership.Scope("alice", "same-client-id")).UserName.Should().Be("Alice");
        conversations.Lookup(ConversationOwnership.Scope("bob", "same-client-id")).UserName.Should().Be("Bob");
        Action missingOwner = () => ConversationOwnership.Scope(null, "id"); missingOwner.Should().Throw<HubException>();
    }

    [TestMethod]
    public async Task EmptyMessage_StartsTheConversationAtTheFirstStep()
    {
        var workflow = new Workflow { StartNode = "1", Nodes = [new Node { Id = "1", Question = "First question?", Answers = [new Answer { Response = "Yes", NextNode = "2" }] }] };
        var workflows = new Mock<IWorkflowService>();
        workflows.Setup(service => service.LoadWorkflow()).Returns(workflow);
        workflows.Setup(service => service.LoadWorkflow("sample.json")).Returns(workflow);
        var conversations = new ConversationService(workflows.Object, Mock.Of<PromptSpark.Domain.PromptSparkChat.IChatService>(), NullLogger<ConversationService>.Instance);
        var context = new Mock<HubCallerContext>(); context.SetupGet(value => value.UserIdentifier).Returns("alice");
        var caller = new Mock<ISingleClientProxy>(); var clients = new Mock<IHubCallerClients>(); clients.SetupGet(value => value.Caller).Returns(caller.Object);
        var hub = new PromptSparkHub(Mock.Of<IHubContext<PromptSparkHub>>(), conversations, NullLogger<PromptSparkHub>.Instance) { Context = context.Object, Clients = clients.Object };
        await hub.SetUserName("id", "Alice", "sample.json");
        await hub.SendMessage("id", "");
        caller.Verify(value => value.SendCoreAsync("ReceiveAdaptiveCard", It.Is<object?[]>(arguments => ((string)arguments[0]!).Contains("First question?")), It.IsAny<CancellationToken>()), Times.Once);
        Func<Task> oversized = () => hub.SendMessage("id", new string('x', 8001)); await oversized.Should().ThrowAsync<HubException>();
    }

    [TestMethod]
    public void EditingAStep_SavesItsAnswers()
    {
        var node = new Node { Id = "1", Question = "Old", Answers = [new Answer { Response = "Old answer", NextNode = "2" }] };
        var workflows = new Mock<IWorkflowService>();
        workflows.Setup(service => service.LoadWorkflow("sample.json")).Returns(new Workflow { Nodes = [node] });
        new WebSpark.Portal.Areas.PromptSpark.Controllers.WorkflowController(workflows.Object).EditNode(new EditNodeViewModel
            { Id = "1", FileName = "sample.json", Question = "New", Answers = [new Answer { Response = "New answer", NextNode = "3" }, new Answer { Response = " " }] });
        workflows.Verify(service => service.UpdateNode(It.Is<Node>(saved => saved.Question == "New" && saved.Answers.Count == 1 &&
            saved.Answers[0].Response == "New answer" && saved.Answers[0].NextNode == "3"), "sample.json"), Times.Once);
    }
}

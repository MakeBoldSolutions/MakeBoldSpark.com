using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Service;
using WebSpark.Portal.Areas.PromptSpark.Controllers;
using WebSpark.Portal.Utilities;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class ChatCompatibilityTests
{
    [TestMethod]
    [DataRow("basic")]
    [DataRow("enhanced")]
    [DataRow("hub")]
    public async Task ActualCallers_UseFreshDefinitionCurrentMessageAndStableEvents(string caller)
    {
        using var fixture = new CallerFixture();
        await fixture.Send(caller);
        fixture.Transport.Body.Should().Contain("gpt-6-luna").And.Contain("Synthetic current question");
        fixture.Transport.Attempts.Should().Be(1);
        fixture.Events.Should().NotBeEmpty();
        if (caller != "hub") fixture.RecipientGroups.Should().NotBeEmpty().And.OnlyContain(x => x == ChatHub.SessionGroupName(fixture.SessionId));
        fixture.Events.Should().OnlyContain(x => x.Length == 5 && x[2]!.ToString() == fixture.ConversationId);
        fixture.Logs.Should().Contain(x => x.Sender != "User" && x.Message == "Synthetic advice");
        fixture.Definitions.Verify(x => x.GetDefinitionDtoAsync(8), caller == "hub" ? Times.Never : Times.Once);
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("enhanced")]
    [DataRow("hub")]
    public async Task ModelReceivesOnlyThePromptAsSystem_AndEarlierRepliesAsAssistant(string caller)
    {
        using var fixture = new CallerFixture();
        await fixture.Send(caller);
        if (caller == "hub") await fixture.Send(caller);
        using var body = JsonDocument.Parse(fixture.Transport.Body!);
        var messages = body.RootElement.GetProperty("messages").EnumerateArray().ToList();
        messages.Select(x => x.GetProperty("role").GetString()).Should().Equal("system", "user", "assistant", "user");
        messages[0].GetProperty("content").GetString().Should().Be("Synthetic system");
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("enhanced")]
    [DataRow("hub")]
    public async Task ReachedLimit_TellsTheUserWithoutRetrying(string caller)
    {
        using var transport = new LimitTransport();
        using var fixture = new CallerFixture(transport: transport);
        fixture.Definition.Workload = AiWorkload.Conversation;
        await fixture.Send(caller, expectSuccess: false, failureStatus: 429);
        transport.Attempts.Should().Be(1);
        if (caller == "hub") fixture.Events.Should().ContainSingle(x => x[1]!.ToString()!.Contains("Synthetic limit"));
    }

    private sealed class LimitTransport : HttpMessageHandler
    {
        public int Attempts { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Attempts++; throw new ProviderBudgetExceededException("Synthetic limit"); }
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("enhanced")]
    [DataRow("hub")]
    public async Task LateCancellation_DoesNotLogOrRememberAssistantSuccess(string caller)
    {
        using var fixture = new CallerFixture();
        fixture.CancelOnEvent = true;
        Func<Task> send = async () => await fixture.Send(caller);
        await send.Should().ThrowAsync<OperationCanceledException>();
        fixture.Logs.Should().NotContain(x => x.Message == "Synthetic advice");
        if (caller == "hub")
        {
            fixture.CancelOnEvent = false;
            await fixture.Send("hub", CancellationToken.None);
            fixture.Transport.Body.Should().NotContain("Synthetic advice", "cancelled assistant output must not enter subsequent history");
        }
    }

    [TestMethod]
    public async Task Hub_CompleteJsonIsRetainedInHistoryAfterEmission()
    {
        using var fixture = new CallerFixture("{\"Name\":\"Synthetic recipe\"}");
        await fixture.Send("hub");
        await fixture.Send("hub");
        using var body = JsonDocument.Parse(fixture.Transport.Body!);
        body.RootElement.GetProperty("messages").EnumerateArray()
            .Should().Contain(x => x.GetProperty("content").GetString() == "{\"Name\":\"Synthetic recipe\"}");
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("enhanced")]
    [DataRow("hub")]
    public async Task InvalidDefinitionModel_ProducesZeroProviderAttempts(string caller)
    {
        using var fixture = new CallerFixture();
        fixture.Definition.Model = "unknown";
        await fixture.Send(caller, expectSuccess: false);
        fixture.Transport.Attempts.Should().Be(0);
        fixture.Logs.Should().BeEmpty();
    }

    [TestMethod]
    public async Task AnonymousVisitors_WithTheSameConversationId_DoNotShareHistory_AndDisconnectingForgetsIt()
    {
        using var fixture = new CallerFixture();
        var first = fixture.CreateHub(new TestHubContext(CancellationToken.None, null, "connection-1"));
        var second = fixture.CreateHub(new TestHubContext(CancellationToken.None, null, "connection-2"));

        await first.SendMessage("Visitor", "First visitor secret", fixture.ConversationId, fixture.Definition.Name);
        await second.SendMessage("Visitor", "Hello", fixture.ConversationId, fixture.Definition.Name);
        fixture.Transport.Body.Should().NotContain("First visitor secret");

        await first.SendMessage("Visitor", "Follow-up", fixture.ConversationId, fixture.Definition.Name);
        fixture.Transport.Body.Should().Contain("First visitor secret");

        await first.OnDisconnectedAsync(null);
        await first.SendMessage("Visitor", "After reconnect", fixture.ConversationId, fixture.Definition.Name);
        fixture.Transport.Body.Should().Contain("After reconnect").And.NotContain("First visitor secret");
    }

    /// <summary>Only Caller is set up, so a broadcast to every connected client would fail.</summary>
    [TestMethod]
    public async Task HubTestMessage_GoesToTheCallerOnly()
    {
        using var fixture = new CallerFixture();
        await fixture.CreateHub(new TestHubContext(CancellationToken.None, null)).SendTestMessage("Synthetic");
        fixture.Events.Should().ContainSingle();
    }

    private sealed class CallerFixture : IDisposable
    {
        public StreamingModelRoutingTests.StreamTransport Transport { get; }
        private readonly HttpClient _http;
        private readonly IConfiguration _configuration = new ConfigurationBuilder().Build();
        private readonly MemoryCache _cache = new(new MemoryCacheOptions());
        public readonly CancellationTokenSource Cancellation = new();
        public string ConversationId { get; } = Guid.NewGuid().ToString();
        public DefinitionDto Definition { get; } = new() { DefinitionId = 8, Name = "Synthetic", Model = "gpt-6-luna", Prompt = "Synthetic system" };
        public Mock<IGPTDefinitionService> Definitions { get; } = new();
        public List<object?[]> Events { get; } = [];
        public List<string> RecipientGroups { get; } = [];
        public string SessionId { get; private set; } = string.Empty;
        public List<ConversationLogEntry> Logs { get; } = [];
        public bool CancelOnEvent { get; set; }
        private readonly Mock<ISingleClientProxy> _proxy = new();
        private readonly Mock<IConversationLogService> _logs = new();

        public CallerFixture(string content = "Synthetic advice", HttpMessageHandler? transport = null)
        {
            Transport = new() { IncludeUsage = true, Content = content };
            _http = new HttpClient(transport ?? Transport);
            Definitions.Setup(x => x.GetDefinitionDtoAsync(8)).ReturnsAsync(() => Definition);
            Definitions.Setup(x => x.GetDefinitionsAsync()).ReturnsAsync(() => new List<DefinitionDto> { Definition });
            _proxy.Setup(x => x.SendCoreAsync("ReceiveMessage", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                .Callback<string, object?[], CancellationToken>((_, args, _) => { Events.Add(args); if (CancelOnEvent) Cancellation.Cancel(); })
                .Returns(Task.CompletedTask);
            _logs.Setup(x => x.EnqueueAsync(It.IsAny<ConversationLogEntry>())).Callback<ConversationLogEntry>(Logs.Add).Returns(ValueTask.CompletedTask);
        }

        public ChatHub CreateHub(HubCallerContext context)
        {
            var clients = new Mock<IHubCallerClients>();
            clients.Setup(x => x.Group(It.IsAny<string>())).Returns(_proxy.Object);
            clients.SetupGet(x => x.Caller).Returns(_proxy.Object);
            var groups = new Mock<IGroupManager>(); groups.Setup(x => x.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            return new ChatHub(NullLogger<ChatHub>.Instance, Definitions.Object, ModelClientFactoryTests.Factory(_http),
                new ModelProfileResolver(_configuration), _configuration, _logs.Object)
            { Context = context, Clients = clients.Object, Groups = groups.Object };
        }

        public async Task Send(string caller, CancellationToken? token = null, bool expectSuccess = true, int failureStatus = 503)
        {
            var cancellation = token ?? Cancellation.Token;
            var resolver = new ModelProfileResolver(_configuration);
            var factory = ModelClientFactoryTests.Factory(_http);
            var context = new DefaultHttpContext { Session = new TestSession(), RequestAborted = cancellation };
            // Deliberately stale session selection; current service definition must win.
            context.Session.SetString("DefinitionDto", JsonSerializer.Serialize(new DefinitionDto { DefinitionId = 8, Model = "gpt-4o" }));
            context.Session.SetString("ConversationId", ConversationId);
            SessionId = context.Session.Id;
            var accessor = new HttpContextAccessor { HttpContext = context };
            var clientProxy = new Mock<IHubClients>();
            clientProxy.Setup(x => x.Group(It.IsAny<string>())).Returns<string>(group => { RecipientGroups.Add(group); return _proxy.Object; });
            // Clients.All is deliberately not set up: the hub is public, so a broadcast would leak the reply.
            var hubContext = new Mock<IHubContext<ChatHub>>(); hubContext.SetupGet(x => x.Clients).Returns(clientProxy.Object);
            if (caller == "hub")
            {
                await CreateHub(new TestHubContext(cancellation)).SendMessage("Synthetic user", "Synthetic current question", ConversationId, Definition.Name);
            }
            else
            {
                IActionResult result;
                if (caller == "basic")
                {
                    var controller = new ChatCompletionController(accessor, hubContext.Object, factory, resolver, Definitions.Object,
                        NullLogger<ChatCompletionController>.Instance, _logs.Object) { ControllerContext = new() { HttpContext = context } };
                    result = await controller.SendMessage("Synthetic current question", "[\"old question\",\"old answer\"]");
                }
                else
                {
                    var controller = new EnhancedChatCompletionController(accessor, hubContext.Object, factory, resolver, Definitions.Object,
                        NullLogger<EnhancedChatCompletionController>.Instance, _configuration, _cache, _logs.Object) { ControllerContext = new() { HttpContext = context } };
                    result = await controller.SendMessage(new() { Message = "Synthetic current question", ConversationHistory = ["old question", "old answer"] });
                }
                if (expectSuccess) (result is OkResult or OkObjectResult).Should().BeTrue();
                else result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(failureStatus);
            }
        }
        public void Dispose() { Cancellation.Dispose(); _cache.Dispose(); _http.Dispose(); }
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = new();
        public string Id { get; } = Guid.NewGuid().ToString();
        public bool IsAvailable => true;
        public IEnumerable<string> Keys => _values.Keys;
        public void Clear() => _values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _values.Remove(key);
        public void Set(string key, byte[] value) => _values[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _values.TryGetValue(key, out value!);
    }

    private sealed class TestHubContext(CancellationToken cancellation, string? user = "synthetic-owner", string connection = "synthetic-connection") : HubCallerContext
    {
        public override string ConnectionId => connection;
        public override string? UserIdentifier => user;
        public override ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => cancellation;
        public override void Abort() { }
    }
}

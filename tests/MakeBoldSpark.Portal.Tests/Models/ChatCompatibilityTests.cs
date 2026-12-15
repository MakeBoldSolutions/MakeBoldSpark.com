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
        if (caller == "enhanced") fixture.RecipientGroups.Should().OnlyContain(x => x == ChatHub.SessionGroupName(fixture.SessionId));
        fixture.Events.Should().OnlyContain(x => x.Length == 5 && x[2]!.ToString() == fixture.ConversationId);
        fixture.Logs.Should().Contain(x => x.Sender != "User" && x.Message == "Synthetic advice");
        fixture.Definitions.Verify(x => x.GetDefinitionDtoAsync(8), caller == "hub" ? Times.Never : Times.Once);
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

        public CallerFixture(string content = "Synthetic advice")
        {
            Transport = new() { IncludeUsage = true, Content = content };
            _http = new HttpClient(Transport);
            Definitions.Setup(x => x.GetDefinitionDtoAsync(8)).ReturnsAsync(() => Definition);
            Definitions.Setup(x => x.GetDefinitionsAsync()).ReturnsAsync(() => new List<DefinitionDto> { Definition });
            _proxy.Setup(x => x.SendCoreAsync("ReceiveMessage", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                .Callback<string, object?[], CancellationToken>((_, args, _) => { Events.Add(args); if (CancelOnEvent) Cancellation.Cancel(); })
                .Returns(Task.CompletedTask);
            _logs.Setup(x => x.EnqueueAsync(It.IsAny<ConversationLogEntry>())).Callback<ConversationLogEntry>(Logs.Add).Returns(ValueTask.CompletedTask);
        }

        public async Task Send(string caller, CancellationToken? token = null, bool expectSuccess = true)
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
            clientProxy.SetupGet(x => x.All).Returns(_proxy.Object);
            var hubContext = new Mock<IHubContext<ChatHub>>(); hubContext.SetupGet(x => x.Clients).Returns(clientProxy.Object);
            if (caller == "hub")
            {
                var clients = new Mock<IHubCallerClients>();
                clients.Setup(x => x.Group(It.IsAny<string>())).Returns(_proxy.Object);
                clients.SetupGet(x => x.Caller).Returns(_proxy.Object);
                var groups = new Mock<IGroupManager>(); groups.Setup(x => x.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
                var hub = new ChatHub(NullLogger<ChatHub>.Instance, Definitions.Object, factory, resolver, _configuration, _logs.Object)
                { Context = new TestHubContext(cancellation), Clients = clients.Object, Groups = groups.Object };
                await hub.SendMessage("Synthetic user", "Synthetic current question", ConversationId, Definition.Name);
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
                else result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(503);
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

    private sealed class TestHubContext(CancellationToken cancellation) : HubCallerContext
    {
        public override string ConnectionId => "synthetic-connection";
        public override string? UserIdentifier => "synthetic-owner";
        public override ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => cancellation;
        public override void Abort() { }
    }
}

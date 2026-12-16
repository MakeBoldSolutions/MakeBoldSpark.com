using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PromptSpark.Domain.Service;
using WebSpark.Portal.Middleware;
using WebSpark.Portal.Services.Seo;
using WebSpark.Portal.Utilities;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class EnhancedChatDeliveryTests
{
    [TestMethod]
    [DataRow("POST")]
    [DataRow("PUT")]
    [DataRow("PATCH")]
    [DataRow("DELETE")]
    public async Task Normalization_PreservesRequestMethodAndBody(string method)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = "/PromptSpark/EnhancedChat/SendMessage/";
        context.Request.Body = new MemoryStream("message=synthetic"u8.ToArray());
        var called = false;
        var middleware = Middleware(async request =>
        {
            called = true;
            request.Request.Method.Should().Be(method);
            using var reader = new StreamReader(request.Request.Body);
            (await reader.ReadToEndAsync()).Should().Be("message=synthetic");
        });
        await middleware.InvokeAsync(context);
        called.Should().BeTrue();
        context.Response.Headers.Location.ToString().Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("GET")]
    [DataRow("HEAD")]
    public async Task Normalization_StillCanonicalizesPageReads(string method)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = "/PromptSpark/EnhancedChat/";
        context.Request.QueryString = new QueryString("?filter=All");
        var middleware = Middleware(_ => throw new AssertFailedException("Expected canonical redirect"));
        await middleware.InvokeAsync(context);
        context.Response.StatusCode.Should().Be(301);
        context.Response.Headers.Location.ToString().Should().Be("/promptspark/enhancedchat?filter=All");
    }

    [TestMethod]
    public async Task ConnectedBrowser_JoinsOnlyItsServerSessionGroup()
    {
        var http = new DefaultHttpContext { Session = new BrowserSession() };
        var features = new FeatureCollection();
        features.Set<IHttpContextFeature>(new ConnectionHttpContext { HttpContext = http });
        var context = new Mock<HubCallerContext>();
        context.SetupGet(x => x.ConnectionId).Returns("synthetic-connection");
        context.SetupGet(x => x.UserIdentifier).Returns("synthetic-owner");
        context.SetupGet(x => x.Features).Returns(features);
        var groups = new Mock<IGroupManager>();
        groups.Setup(x => x.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var proxy = new Mock<ISingleClientProxy>();
        proxy.Setup(x => x.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var clients = new Mock<IHubCallerClients>();
        clients.Setup(x => x.Client("synthetic-connection")).Returns(proxy.Object);
        var hub = new ChatHub(NullLogger<ChatHub>.Instance, Mock.Of<IGPTDefinitionService>(),
            Mock.Of<IModelChatClientFactory>(), Mock.Of<IModelProfileResolver>(), new ConfigurationBuilder().Build(),
            Mock.Of<IConversationLogService>())
        { Context = context.Object, Groups = groups.Object, Clients = clients.Object };
        await hub.OnConnectedAsync();
        groups.Verify(x => x.AddToGroupAsync("synthetic-connection", ChatHub.SessionGroupName(http.Session.Id),
            It.IsAny<CancellationToken>()), Times.Once);
        groups.VerifyNoOtherCalls();
    }

    private static UrlNormalizationMiddleware Middleware(RequestDelegate next) => new(next,
        Options.Create(new SeoOptions { EnforceLowercaseUrls = true, RemoveTrailingSlash = true }),
        NullLogger<UrlNormalizationMiddleware>.Instance);

    private sealed class ConnectionHttpContext : IHttpContextFeature
    {
        public HttpContext? HttpContext { get; set; }
    }

    private sealed class BrowserSession : ISession
    {
        public string Id => "synthetic-server-session";
        public bool IsAvailable => true;
        public IEnumerable<string> Keys => [];
        public void Clear() { }
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) { }
        public void Set(string key, byte[] value) { }
        public bool TryGetValue(string key, out byte[] value) { value = []; return false; }
    }
}

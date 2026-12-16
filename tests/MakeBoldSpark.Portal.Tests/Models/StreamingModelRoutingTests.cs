using System.Net;
using System.Text;
using Microsoft.SemanticKernel.ChatCompletion;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class StreamingModelRoutingTests
{
    [TestMethod]
    public async Task ActualStream_UsesRequestedSettingsAndProviderIdentity()
    {
        using var handler = new StreamTransport(); using var http = new HttpClient(handler);
        var settings = ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.PromptSparkChat);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        using var deadline = ResolvedModelSettings.CreateDeadline(CancellationToken.None);
        var chunks = new List<Microsoft.SemanticKernel.StreamingChatMessageContent>();
        await foreach (var chunk in ModelClientFactoryTests.Factory(http).GetChatClient(settings).GetStreamingChatMessageContentsAsync(history,
            OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings), cancellationToken: deadline.Token)) chunks.Add(chunk);
        handler.Attempts.Should().Be(1); handler.Body.Should().Contain("gpt-6-luna").And.Contain("none");
        string.Concat(chunks.Select(x => x.Content)).Should().Be("Synthetic advice");
        chunks.Select(x => x.InnerContent).OfType<OpenAI.Chat.StreamingChatCompletionUpdate>().First().Model.Should().Be("provider-stream-model");
    }

    internal sealed class StreamTransport : HttpMessageHandler
    {
        public string Content { get; init; } = "Synthetic advice";
        public string Finish { get; init; } = "stop";
        public bool IncludeUsage { get; init; }
        public bool IncludeRefusal { get; init; }
        public int Attempts { get; private set; }
        public string? Body { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Attempts++; Body = await request.Content!.ReadAsStringAsync(ct);
            var stream = """
                data: {"id":"fake","object":"chat.completion.chunk","created":1,"model":"provider-stream-model","choices":[{"index":0,"delta":{"role":"assistant","content":"Synthetic advice"},"finish_reason":null}]}

                data: {"id":"fake","object":"chat.completion.chunk","created":1,"model":"provider-stream-model","choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}

                data: [DONE]

                """;
            stream = stream.Replace("\"finish_reason\":\"stop\"", "\"finish_reason\":\"" + Finish + "\"");
            stream = stream.Replace("\"Synthetic advice\"", System.Text.Json.JsonSerializer.Serialize(Content));
            if (IncludeRefusal) stream = stream.Replace("\"content\":\"Synthetic advice\"", "\"content\":\"Synthetic advice\",\"refusal\":\"refused\"");
            if (IncludeUsage) stream = stream.Replace("data: [DONE]", "data: {\"id\":\"fake\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"provider-stream-model\",\"choices\":[],\"usage\":{\"prompt_tokens\":3,\"completion_tokens\":2,\"total_tokens\":5}}\n\ndata: [DONE]");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(stream, Encoding.UTF8, "text/event-stream") };
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task DomainConsumer_PreservesTerminalReasonAcrossUsageOnlyTailAndLogsTruthfulUsage(bool usage)
    {
        using var handler = new StreamTransport { IncludeUsage = usage }; using var http = new HttpClient(handler);
        var logger = new TestModelLogger<PromptSpark.Domain.PromptSparkChat.ChatService>();
        var service = new PromptSpark.Domain.PromptSparkChat.ChatService(ModelClientFactoryTests.Factory(http), ModelProfileResolverTests.Resolver(), logger);
        var result = await service.GenerateBotResponse(new ChatHistory("Synthetic system"));
        result.Should().Be("Synthetic advice");
        var log = logger.Messages.Single(x => x.Contains("Stream requested"));
        log.Should().Contain("provider-stream-model").And.Contain("none");
        log.Should().Contain(usage ? "Provider" : "Unavailable");
        if (usage) log.Should().Contain("tokens 5");
        handler.Attempts.Should().Be(1);
    }

    [TestMethod]
    [DataRow("length", false)]
    [DataRow("content_filter", false)]
    [DataRow("stop", true)]
    public async Task DomainConsumer_RejectsIncompleteOrRefusedStreams(string finish, bool refusal)
    {
        using var handler = new StreamTransport { Finish = finish, IncludeRefusal = refusal }; using var http = new HttpClient(handler);
        var service = new PromptSpark.Domain.PromptSparkChat.ChatService(ModelClientFactoryTests.Factory(http), ModelProfileResolverTests.Resolver(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PromptSpark.Domain.PromptSparkChat.ChatService>.Instance);
        Func<Task> call = async () => await service.GenerateBotResponse(new ChatHistory("Synthetic"));
        await call.Should().ThrowAsync<InvalidOperationException>();
        handler.Attempts.Should().Be(1);
    }

    [TestMethod]
    public async Task DomainAgent_PreservesReceiveMessageArgumentsAndCorrelatedMetadata()
    {
        using var handler = new StreamTransport { IncludeUsage = true }; using var http = new HttpClient(handler);
        var logger = new TestModelLogger<PromptSpark.Domain.PromptSparkChat.ChatService>();
        var service = new PromptSpark.Domain.PromptSparkChat.ChatService(ModelClientFactoryTests.Factory(http), ModelProfileResolverTests.Resolver(), logger);
        var proxy = new Mock<Microsoft.AspNetCore.SignalR.IClientProxy>();
        object?[]? arguments = null;
        proxy.Setup(x => x.SendCoreAsync("ReceiveMessage", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, object?[], CancellationToken>((_, args, _) => arguments = args).Returns(Task.CompletedTask);
        await service.EngageChatAgent(new ChatHistory("Synthetic"), "synthetic-conversation", proxy.Object, CancellationToken.None);
        arguments.Should().Equal("PromptSpark", "Synthetic advice", "synthetic-conversation");
        logger.Messages.Should().Contain(x => x.Contains("synthetic-conversation") && x.Contains("provider-stream-model") && x.Contains("tokens 5"));
    }

    [TestMethod]
    [DataRow(503, 4)]
    [DataRow(401, 1)]
    public async Task ActualStream_UsesSdkAttemptCapBeforeFirstChunk(int status, int attempts)
    {
        using var handler = new ModelClientFactoryTests.FailingTransport { Status = (HttpStatusCode)status }; using var http = new HttpClient(handler);
        var service = new PromptSpark.Domain.PromptSparkChat.ChatService(ModelClientFactoryTests.Factory(http), ModelProfileResolverTests.Resolver(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PromptSpark.Domain.PromptSparkChat.ChatService>.Instance);
        Func<Task> call = async () => await service.GenerateBotResponse(new ChatHistory("Synthetic"));
        await call.Should().ThrowAsync<Exception>();
        handler.Attempts.Should().Be(attempts);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ActualStream_CancellationStopsStalledTransportOrBackoff(bool stall)
    {
        using var handler = new ModelClientFactoryTests.FailingTransport { Stall = stall, RetryDelayMilliseconds = 60000 }; using var http = new HttpClient(handler);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        var service = new PromptSpark.Domain.PromptSparkChat.ChatService(ModelClientFactoryTests.Factory(http), ModelProfileResolverTests.Resolver(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PromptSpark.Domain.PromptSparkChat.ChatService>.Instance);
        Func<Task> call = async () => await service.GenerateBotResponse(new ChatHistory("Synthetic"), cancellation.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
        handler.Attempts.Should().Be(1);
    }

    [TestMethod]
    public async Task FailureAfterFirstChunk_IsNotReplayed()
    {
        using var handler = new PartialStreamTransport(); using var http = new HttpClient(handler);
        var settings = ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.PromptSparkChat);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        var visible = new StringBuilder();
        Func<Task> call = async () =>
        {
            await foreach (var chunk in ModelClientFactoryTests.Factory(http).GetChatClient(settings).GetStreamingChatMessageContentsAsync(history,
                OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings))) visible.Append(chunk.Content);
        };
        await call.Should().ThrowAsync<Exception>();
        visible.ToString().Should().Be("partial");
        handler.Attempts.Should().Be(1);
    }

    private sealed class PartialStreamTransport : HttpMessageHandler
    {
        public int Attempts { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Attempts++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new PartialFailureStream()) });
        }
    }

    [TestMethod]
    public async Task DomainStream_OperationDeadlineStopsActualStalledTransport()
    {
        using var handler = new ModelClientFactoryTests.FailingTransport { Stall = true }; using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(90) };
        var service = new PromptSpark.Domain.PromptSparkChat.ChatService(ModelClientFactoryTests.Factory(http), ModelProfileResolverTests.Resolver(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PromptSpark.Domain.PromptSparkChat.ChatService>.Instance);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Func<Task> call = async () => await service.GenerateBotResponse(new ChatHistory("Synthetic"));
        await call.Should().ThrowAsync<OperationCanceledException>();
        watch.Elapsed.TotalSeconds.Should().BeInRange(89, 100);
        handler.Attempts.Should().Be(1);
    }

    private sealed class PartialFailureStream : Stream
    {
        private bool _read;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_read) throw new IOException("Synthetic stream failure");
            _read = true;
            var data = Encoding.UTF8.GetBytes("data: {\"id\":\"fake\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"provider-stream\",\"choices\":[{\"index\":0,\"delta\":{\"role\":\"assistant\",\"content\":\"partial\"},\"finish_reason\":null}]}\n\n");
            data.CopyTo(buffer, offset); return data.Length;
        }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            var data = new byte[buffer.Length]; var count = Read(data, 0, data.Length); data.AsMemory(0, count).CopyTo(buffer); return ValueTask.FromResult(count);
        }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

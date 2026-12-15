using Microsoft.Extensions.Logging;
using PromptSpark.Domain.Service;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Serilog.Sinks.Async;
using MakeBoldSpark.Core.Infrastructure.Logging;
using WebSpark.Portal.Utilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class ModelTelemetryTests
{
    [TestMethod]
    public async Task CompletionTelemetry_DoesNotExposePromptsCredentialsOrSessionTokens()
    {
        var logger = new RecordingLogger<OpenAIChatCompletionService>();
        using var fixture = await DefinitionFixture.Create(logger);
        fixture.Definition.Prompt = "Private system prompt";
        fixture.Response.UserPrompt = "Private user prompt";
        await fixture.Context.SaveChangesAsync();
        await fixture.Service.UpdateGPTResponse(fixture.Response);
        var logs = string.Join("\n", logger.Messages);
        logs.Should().Contain("requested").And.Contain("provider-test-model");
        logs.Should().NotContain("Private system prompt").And.NotContain("Private user prompt").And.NotContain("synthetic-key");
    }

    [TestMethod]
    public async Task LoggerFailure_DoesNotChangeSuccessfulBusinessResult()
    {
        var logger = new RecordingLogger<OpenAIChatCompletionService> { Fail = true };
        using var fixture = await DefinitionFixture.Create(logger);
        var response = await fixture.Service.UpdateGPTResponse(fixture.Response);
        response.SystemResponse.Should().Be("Synthetic answer");
        response.Model.Should().Be("provider-test-model");
    }

    [TestMethod]
    public async Task SinkBackpressure_DoesNotBlockBusinessCompletion()
    {
        using var release = new ManualResetEventSlim();
        var sink = new ControlledSink(release);
        using var log = LoggingUtility.ConfigureBufferedSink(new LoggerConfiguration(), x => x.Sink(sink)).CreateLogger();
        using var provider = new SerilogLoggerProvider(log);
        using var fixture = await DefinitionFixture.Create(new Logger<OpenAIChatCompletionService>(new LoggerFactory([provider])));
        try
        {
            var result = await fixture.Service.UpdateGPTResponse(fixture.Response).WaitAsync(TimeSpan.FromSeconds(5));
            await sink.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            result.SystemResponse.Should().Be("Synthetic answer");
            release.IsSet.Should().BeFalse("business completion must not wait for delivery");
        }
        finally { release.Set(); }
    }

    [TestMethod]
    public async Task ConfiguredSerilogBuffer_IsBoundedDropsOverflowAndDeliversAfterRelease()
    {
        using var release = new ManualResetEventSlim();
        var sink = new ControlledSink(release);
        var monitor = new BufferMonitor();
        var log = LoggingUtility.ConfigureBufferedSink(new LoggerConfiguration(), x => x.Sink(sink), monitor).CreateLogger();
        try
        {
            log.Information("Synthetic first event");
            await sink.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            for (var i = 0; i < LoggingUtility.BufferSize + 10; i++) log.Information("Synthetic queued event {Index}", i);
            monitor.Inspector!.BufferSize.Should().Be(4096);
            monitor.Inspector.Count.Should().Be(4096);
            monitor.Inspector.DroppedMessagesCount.Should().Be(10);
        }
        finally { release.Set(); log.Dispose(); }
        sink.Delivered.Should().Be(4097);
    }

    [TestMethod]
    public async Task ConfiguredSerilogSinkFailure_DoesNotStopLaterDeliveryOrBusinessCompletion()
    {
        var sink = new ControlledSink(null, fail: true);
        using var log = LoggingUtility.ConfigureBufferedSink(new LoggerConfiguration(), x => x.Sink(sink)).CreateLogger();
        using var provider = new SerilogLoggerProvider(log);
        using var factory = new LoggerFactory([provider]);
        using var fixture = await DefinitionFixture.Create(factory.CreateLogger<OpenAIChatCompletionService>());
        await fixture.Service.UpdateGPTResponse(fixture.Response);
        await fixture.Service.UpdateGPTResponse(fixture.Response);
        await WaitUntil(() => sink.Delivered == 2);
        fixture.Response.SystemResponse.Should().Be("Synthetic answer");
    }

    [TestMethod]
    public void ConversationQueue_IsBoundedAndOverflowIsObservableWithoutLoggingOnEnqueue()
    {
        var directory = Path.Combine(Path.GetTempPath(), "webspark-csv-" + Guid.NewGuid());
        using var service = new ConversationLogService(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CsvOutputFolder"] = directory }).Build(), new RecordingLogger<ConversationLogService> { Fail = true });
        try
        {
            var entry = new ConversationLogEntry("synthetic", "user", "Synthetic content", "Synthetic", DateTime.UtcNow);
            for (var i = 0; i < ConversationLogService.QueueCapacity + 10; i++)
                service.EnqueueAsync(entry).IsCompletedSuccessfully.Should().BeTrue();
            service.DroppedEntries.Should().Be(10);
        }
        finally { Directory.Delete(directory, true); }
    }

    [TestMethod]
    public async Task ConversationWriterFailure_IsCountedAndDoesNotBreakEnqueueOrShutdown()
    {
        var directory = Path.Combine(Path.GetTempPath(), "webspark-csv-" + Guid.NewGuid());
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["CsvOutputFolder"] = directory }).Build();
        using var service = new ConversationLogService(configuration, NullLogger<ConversationLogService>.Instance);
        // Make the intended file a directory to force a real file writer failure.
        Directory.CreateDirectory(Path.Combine(directory, "ConversationLogs.csv"));
        try
        {
            await service.StartAsync(CancellationToken.None);
            await service.EnqueueAsync(new ConversationLogEntry("synthetic", "user", "Synthetic", "Synthetic", DateTime.UtcNow));
            await WaitUntil(() => service.FailedEntries == 1);
            await service.EnqueueAsync(new ConversationLogEntry("synthetic", "user", "Later", "Synthetic", DateTime.UtcNow));
            await service.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { Directory.Delete(directory, true); }
    }

    [TestMethod]
    public async Task ConversationWriter_PreservesCsvHeaderAndBackgroundDelivery()
    {
        var directory = Path.Combine(Path.GetTempPath(), "webspark-csv-" + Guid.NewGuid());
        using var service = new ConversationLogService(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CsvOutputFolder"] = directory }).Build(), NullLogger<ConversationLogService>.Instance);
        var path = Path.Combine(directory, "ConversationLogs.csv");
        try
        {
            await service.StartAsync(CancellationToken.None);
            await service.EnqueueAsync(new ConversationLogEntry("synthetic", "user", "Synthetic content", "Synthetic", DateTime.UtcNow));
            await WaitUntil(() => ContainsCsv(path, "[17 characters]"));
            await service.StopAsync(CancellationToken.None);
            var csv = await File.ReadAllTextAsync(path);
            csv.Should().Contain("ConversationId").And.Contain("Sender").And.Contain("DefinitionName");
            csv.Should().NotContain("Synthetic content").And.NotContain("synthetic");
            service.DroppedEntries.Should().Be(0);
            service.FailedEntries.Should().Be(0);
        }
        finally { await service.StopAsync(CancellationToken.None); Directory.Delete(directory, true); }
    }

    private static bool ContainsCsv(string path, string value)
    {
        try
        {
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            return reader.ReadToEnd().Contains(value);
        }
        catch (IOException) { return false; }
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition()) await Task.Delay(10, timeout.Token);
    }

    private sealed class ControlledSink(ManualResetEventSlim? release, bool fail = false) : ILogEventSink
    {
        private int _delivered;
        public int Delivered => Volatile.Read(ref _delivered);
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Emit(LogEvent logEvent)
        {
            Entered.TrySetResult();
            release?.Wait();
            Interlocked.Increment(ref _delivered);
            if (fail) throw new IOException("Synthetic delivery failure");
        }
    }

    private sealed class BufferMonitor : IAsyncLogEventSinkMonitor
    {
        public IAsyncLogEventSinkInspector? Inspector { get; private set; }
        public void StartMonitoring(IAsyncLogEventSinkInspector inspector) => Inspector = inspector;
        public void StopMonitoring(IAsyncLogEventSinkInspector inspector) { }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public bool Fail { get; init; }
        public ManualResetEventSlim? Release { get; init; }
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception)); Entered.TrySetResult(); Release?.Wait();
            if (Fail) throw new IOException("Synthetic sink failure");
        }
    }
}

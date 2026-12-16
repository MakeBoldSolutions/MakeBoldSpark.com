using System.Collections.Concurrent;
using CsvHelper;
using System.Text;
using System.Threading.Channels;

namespace WebSpark.Portal.Utilities;

public interface IConversationLogService
{
    ValueTask EnqueueAsync(ConversationLogEntry entry);
}

public record ConversationLogEntry(string ConversationId, string Sender, string Message, string DefinitionName, DateTime Timestamp);

/// <summary>
/// Asynchronous, concurrency-safe CSV conversation logger using a background queue.
/// </summary>
public class ConversationLogService : BackgroundService, IConversationLogService
{
    public const int QueueCapacity = 4096;
    private long _droppedEntries;
    private long _failedEntries;
    public long DroppedEntries => Interlocked.Read(ref _droppedEntries);
    public long FailedEntries => Interlocked.Read(ref _failedEntries);
    private readonly Channel<ConversationLogEntry> _channel;
    private readonly ILogger<ConversationLogService> _logger;
    private readonly string _csvPath;
    private static readonly CsvWriterOptions CsvOptions = new() { Quoting = CsvQuoting.Always };
    private static readonly string[] CsvHeader =
        [nameof(ConversationLogEntry.ConversationId), nameof(ConversationLogEntry.Sender), nameof(ConversationLogEntry.Message), nameof(ConversationLogEntry.DefinitionName), nameof(ConversationLogEntry.Timestamp)];

    public ConversationLogService(IConfiguration configuration, ILogger<ConversationLogService> logger)
    {
        _logger = logger;
        var folder = configuration.GetValue<string>("CsvOutputFolder") ?? Path.Combine(AppContext.BaseDirectory, "logs");
        Directory.CreateDirectory(folder);
        _csvPath = Path.Combine(folder, "ConversationLogs.csv");
        _channel = Channel.CreateBounded<ConversationLogEntry>(new BoundedChannelOptions(QueueCapacity)
        {
            SingleReader = true, SingleWriter = false, FullMode = BoundedChannelFullMode.DropWrite,
            AllowSynchronousContinuations = false
        }, _ => Interlocked.Increment(ref _droppedEntries));
    }

    public ValueTask EnqueueAsync(ConversationLogEntry entry)
    {
        entry = entry with { ConversationId = string.Empty, Sender = entry.Sender is "user" or "assistant" ? entry.Sender : "participant", Message = $"[{entry.Message.Length} characters]", DefinitionName = string.Empty };
        if (!_channel.Writer.TryWrite(entry))
        {
            Interlocked.Increment(ref _droppedEntries);
        }
        return ValueTask.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { _logger.LogInformation("ConversationLogService started writing to {Path}", _csvPath); } catch { }
        while (!stoppingToken.IsCancellationRequested)
        {
            var pendingCount = 0;
            try
            {
                while (await _channel.Reader.WaitToReadAsync(stoppingToken))
                {
                    var batch = new List<ConversationLogEntry>(256);
                    while (batch.Count < 256 && _channel.Reader.TryRead(out var entry))
                    {
                        batch.Add(entry);
                    }
                    if (batch.Count == 0) continue;
                    pendingCount = batch.Count;
                    await WriteBatchAsync(batch, stoppingToken);
                    pendingCount = 0;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                Interlocked.Add(ref _failedEntries, pendingCount);
                try { _logger.LogError("Conversation log delivery failed ({FailureType}); lost {EntryCount} entries", ex.GetType().Name, pendingCount); } catch { }
                try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            }
        }
    }

    private async Task WriteBatchAsync(IEnumerable<ConversationLogEntry> entries, CancellationToken ct)
    {
        bool fileExists = File.Exists(_csvPath);
        using var stream = new StreamWriter(_csvPath, append: true, encoding: new UTF8Encoding(true));
        using var csv = CsvWriter.Create(stream, CsvOptions);
        if (!fileExists)
        {
            csv.WriteHeader(CsvHeader);
        }
        foreach (var e in entries)
        {
            ct.ThrowIfCancellationRequested();
            // Field order must match CsvHeader
            csv.WriteField(e.ConversationId);
            csv.WriteField(e.Sender);
            csv.WriteField(e.Message);
            csv.WriteField(e.DefinitionName);
            csv.WriteField(e.Timestamp, "MM/dd/yyyy HH:mm:ss");
            await csv.EndRecordAsync(ct);
        }
    }
}

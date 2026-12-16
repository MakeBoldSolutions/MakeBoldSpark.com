using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Serilog.Configuration;
using Serilog.Sinks.Async;

namespace MakeBoldSpark.Core.Infrastructure.Logging;

public static class LoggingUtility
{
    public const int BufferSize = 4096;
    private static readonly BufferedSinkMonitor SinkMonitor = new();
    public static long DroppedMessagesCount => SinkMonitor.Inspector?.DroppedMessagesCount ?? 0;
    public static int BufferedMessagesCount => SinkMonitor.Inspector?.Count ?? 0;

    public static LoggerConfiguration ConfigureBufferedSink(LoggerConfiguration configuration,
        Action<LoggerSinkConfiguration> configureSink, IAsyncLogEventSinkMonitor? monitor = null) =>
        configuration.WriteTo.Async(configureSink, bufferSize: BufferSize, blockWhenFull: false, monitor: monitor ?? SinkMonitor);

    private sealed class BufferedSinkMonitor : IAsyncLogEventSinkMonitor
    {
        public IAsyncLogEventSinkInspector? Inspector { get; private set; }
        public void StartMonitoring(IAsyncLogEventSinkInspector inspector) => Inspector = inspector;
        public void StopMonitoring(IAsyncLogEventSinkInspector inspector) { }
    }

    public static void ConfigureLogging(WebApplicationBuilder builder, string applicationName)
    {
        // Get log path from configuration or use default
        string logPath = builder.Configuration.GetValue<string>("MakeBoldSpark:LogFilePath")
                         ?? Path.Combine(builder.Environment.ContentRootPath, "logs", $"{applicationName}-log-.txt");

        // Clear existing logging providers
        builder.Logging.ClearProviders();

        // Enable Serilog self-log for troubleshooting in Development environment only
        if (builder.Environment.IsDevelopment())
        {
            Serilog.Debugging.SelfLog.Enable(msg => Console.WriteLine($"Serilog: {msg}"));
        }

        // Configure Serilog
        var configuration = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .MinimumLevel.Information() // Set minimum level to Information
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning);
        Log.Logger = ConfigureBufferedSink(configuration, sink => sink.Console()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, restrictedToMinimumLevel: LogEventLevel.Information))
            .CreateLogger();

        // Add Serilog to the logging providers
        builder.Logging.AddProvider(new SerilogLoggerProvider(Log.Logger, dispose: true));

        // Add filtering for EF Core logging
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);

        // Log a test entry to confirm setup
        Log.Information("Logger setup complete. This is a test log entry.");
    }
}

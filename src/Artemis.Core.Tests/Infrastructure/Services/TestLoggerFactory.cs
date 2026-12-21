using System.Collections.Concurrent;
using Artemis.Core.DryIoc.Factories;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace Artemis.Core.Tests.Infrastructure.Services;

/// <summary>
///     Creates loggers that write to the output of the running test instead of to log files in the Artemis data folder.
/// </summary>
internal sealed class TestLoggerFactory : IArtemisLoggerFactory
{
    private readonly ConcurrentQueue<LogEvent> _events = new();
    private readonly ILogger _logger;

    public TestLoggerFactory()
    {
        _logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Sink(new TestOutputSink(_events))
            .CreateLogger();
    }

    /// <summary>
    ///     Gets everything logged through this factory so far
    /// </summary>
    public IReadOnlyCollection<LogEvent> Events => _events;

    public ILogger CreateLogger(Type type)
    {
        return _logger.ForContext(type);
    }

    public Microsoft.Extensions.Logging.ILoggerFactory CreateMicrosoftLoggerFactory()
    {
        return new SerilogLoggerFactory(_logger);
    }

    private sealed class TestOutputSink(ConcurrentQueue<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent)
        {
            events.Enqueue(logEvent);
            string source = logEvent.Properties.TryGetValue(Serilog.Core.Constants.SourceContextPropertyName, out LogEventPropertyValue? value) ? value.ToString().Trim('"') : "";
            TestContext.Current.TestOutputHelper?.WriteLine($"[{logEvent.Level}] {source}: {logEvent.RenderMessage()}{(logEvent.Exception != null ? Environment.NewLine + logEvent.Exception : "")}");
        }
    }
}

using System;
using System.IO;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace Artemis.Core.DryIoc.Factories;

internal class ArtemisLoggerFactory : IArtemisLoggerFactory
{
    internal static readonly ArtemisLoggingLevels Levels = new();

    internal static readonly ILogger Logger = Levels.Apply(new LoggerConfiguration())
        .Enrich.FromLogContext()
        .WriteTo.File(Path.Combine(Constants.LogsFolder, "Artemis log-.log"),
            fileSizeLimitBytes: 5 * 1024 * 1024,
            rollOnFileSizeLimit: true,
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14,
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}")
        .WriteTo.Console()
#if DEBUG
        .WriteTo.Debug()
#endif
        .WriteTo.Sink<ArtemisSink>()
        .CreateLogger();

    /// <inheritdoc />
    public ILogger CreateLogger(Type type)
    {
        return Logger.ForContext(type);
    }

    /// <inheritdoc />
    public Microsoft.Extensions.Logging.ILoggerFactory CreateMicrosoftLoggerFactory()
    {
        return new SerilogLoggerFactory(Logger);
    }
}

internal class ArtemisSink : ILogEventSink
{
    /// <inheritdoc />
    public void Emit(LogEvent logEvent)
    {
        LogStore.Emit(logEvent);
    }
}

internal interface IArtemisLoggerFactory
{
    ILogger CreateLogger(Type type);

    /// <summary>
    ///     Creates a Microsoft.Extensions.Logging logger factory that writes to the same logger, for libraries such as RGB.NET
    /// </summary>
    Microsoft.Extensions.Logging.ILoggerFactory CreateMicrosoftLoggerFactory();
}
using Artemis.Core.DryIoc.Factories;
using Artemis.Core.Tests.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace Artemis.Core.Tests.Services;

public class LoggingTests : IDisposable
{
    private readonly ServiceHarness _services = new();

    [Fact]
    public void MicrosoftLogger_FromTheContainer_WritesToTheArtemisLogger()
    {
        TestLoggerFactory artemisLoggerFactory = (TestLoggerFactory) _services.Resolve<IArtemisLoggerFactory>();
        ILoggerFactory loggerFactory = _services.Resolve<ILoggerFactory>();

        loggerFactory.CreateLogger("RGB.NET.Core.RGBSurface").LogWarning("Device {Name} failed", "Keyboard");

        LogEvent logEvent = artemisLoggerFactory.Events.ShouldHaveSingleItem();
        logEvent.Level.ShouldBe(LogEventLevel.Warning);
        logEvent.RenderMessage().ShouldBe("Device \"Keyboard\" failed");
        logEvent.Properties[Serilog.Core.Constants.SourceContextPropertyName].ToString().ShouldBe("\"RGB.NET.Core.RGBSurface\"");
    }

    [Fact]
    public void MicrosoftLoggerFactory_IsASingleton()
    {
        _services.Resolve<ILoggerFactory>().ShouldBeSameAs(_services.Resolve<ILoggerFactory>());
    }

    [Theory]
    [InlineData(LogEventLevel.Verbose, LogEventLevel.Verbose)]
    [InlineData(LogEventLevel.Debug, LogEventLevel.Information)]
    [InlineData(LogEventLevel.Information, LogEventLevel.Information)]
    [InlineData(LogEventLevel.Warning, LogEventLevel.Warning)]
    [InlineData(LogEventLevel.Error, LogEventLevel.Error)]
    [InlineData(LogEventLevel.Fatal, LogEventLevel.Fatal)]
    public void RgbNetLevel_FollowsTheArtemisLevel_ButShowsDebugOnlyAtVerbose(LogEventLevel artemisLevel, LogEventLevel expected)
    {
        ArtemisLoggingLevels levels = new();

        levels.SetMinimumLevel(artemisLevel);

        levels.Default.MinimumLevel.ShouldBe(artemisLevel);
        levels.RgbNet.MinimumLevel.ShouldBe(expected);
    }

    [Fact]
    public void RgbNetMessages_AreFilteredByTheRgbNetLevel()
    {
        ArtemisLoggingLevels levels = new();
        List<string> messages = [];
        using Logger logger = levels.Apply(new Serilog.LoggerConfiguration()).WriteTo.Sink(new CaptureSink(messages)).CreateLogger();
        using SerilogLoggerFactory loggerFactory = new(logger);
        ILogger rgbNet = loggerFactory.CreateLogger("RGB.NET.Devices.Corsair.CorsairDeviceProvider");
        ILogger artemis = loggerFactory.CreateLogger("Artemis.Core.Services.DeviceService");

        levels.SetMinimumLevel(LogEventLevel.Debug);
        rgbNet.LogDebug("RGB.NET debug at Debug");
        rgbNet.LogInformation("RGB.NET information at Debug");
        artemis.LogDebug("Artemis debug at Debug");

        levels.SetMinimumLevel(LogEventLevel.Verbose);
        rgbNet.LogTrace("RGB.NET trace at Verbose");

        levels.SetMinimumLevel(LogEventLevel.Warning);
        rgbNet.LogInformation("RGB.NET information at Warning");
        rgbNet.LogWarning("RGB.NET warning at Warning");

        messages.ShouldBe([
            "RGB.NET information at Debug",
            "Artemis debug at Debug",
            "RGB.NET trace at Verbose",
            "RGB.NET warning at Warning"
        ]);
    }

    public void Dispose()
    {
        _services.Dispose();
    }

    private sealed class CaptureSink(List<string> messages) : ILogEventSink
    {
        public void Emit(LogEvent logEvent)
        {
            messages.Add(logEvent.RenderMessage());
        }
    }
}

using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Artemis.Core.DryIoc.Factories;

/// <summary>
///     Controls the minimum levels of Artemis' logger: one for Artemis and plugins, and one for RGB.NET, which logs through
///     Microsoft.Extensions.Logging with categories starting with <see cref="RgbNetSource" />.
/// </summary>
internal sealed class ArtemisLoggingLevels
{
    /// <summary>
    ///     The source context prefix RGB.NET's loggers use
    /// </summary>
    public const string RgbNetSource = "RGB.NET";

    /// <summary>
    ///     Gets the switch for everything except RGB.NET
    /// </summary>
    public LoggingLevelSwitch Default { get; } = new(LogEventLevel.Verbose);

    /// <summary>
    ///     Gets the switch for RGB.NET, see <see cref="GetRgbNetLevel" />
    /// </summary>
    public LoggingLevelSwitch RgbNet { get; } = new(LogEventLevel.Information);

    /// <summary>
    ///     Sets the minimum level of Artemis and the matching level of RGB.NET
    /// </summary>
    public void SetMinimumLevel(LogEventLevel level)
    {
        Default.MinimumLevel = level;
        RgbNet.MinimumLevel = GetRgbNetLevel(level);
    }

    /// <summary>
    ///     Applies both switches to a logger configuration
    /// </summary>
    public LoggerConfiguration Apply(LoggerConfiguration configuration)
    {
        return configuration
            .MinimumLevel.ControlledBy(Default)
            .MinimumLevel.Override(RgbNetSource, RgbNet);
    }

    /// <summary>
    ///     Gets the level RGB.NET logs at for the given Artemis level: Information or higher, so its debug messages such as
    ///     unknown USB ids don't fill the log at Artemis' default level of Debug, and everything at Verbose.
    /// </summary>
    public static LogEventLevel GetRgbNetLevel(LogEventLevel level)
    {
        if (level == LogEventLevel.Verbose)
            return LogEventLevel.Verbose;
        return level < LogEventLevel.Information ? LogEventLevel.Information : level;
    }
}

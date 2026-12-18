using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Logging;
using RGB.NET.Core;

namespace Artemis.Core.DeviceProviders;

/// <summary>
///     What a <see cref="DeviceProvider" /> gets to create its RGB.NET provider with, see
///     <see cref="DeviceProvider.CreateRgbDeviceProvider" />.
/// </summary>
public sealed class DeviceProviderContext
{
    /// <summary>
    ///     How long Artemis waits for an RGB.NET provider to find its devices. Enabling a plugin feature may take 15 seconds,
    ///     this leaves room for the rest.
    /// </summary>
    public static readonly TimeSpan DefaultStartTimeout = TimeSpan.FromSeconds(8);

    internal DeviceProviderContext(ILoggerFactory loggerFactory, TimeProvider timeProvider, DirectoryInfo pluginDirectory)
    {
        LoggerFactory = loggerFactory;
        TimeProvider = timeProvider;
        PluginDirectory = pluginDirectory;
    }

    /// <summary>
    ///     Gets the logger factory to pass to the RGB.NET provider, its messages end up in the Artemis log.
    /// </summary>
    public ILoggerFactory LoggerFactory { get; }

    /// <summary>
    ///     Gets the time provider the RGB.NET provider should use.
    /// </summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>
    ///     Gets the folder of the plugin the device provider belongs to.
    /// </summary>
    public DirectoryInfo PluginDirectory { get; }

    /// <summary>
    ///     Applies the settings Artemis needs to the options of an RGB.NET provider: the <see cref="TimeProvider" />, the
    ///     <see cref="DefaultStartTimeout" /> and, for providers using a native SDK, the plugin folder as the first place to look
    ///     for the SDK. Call this before creating the provider, RGB.NET copies the options when the provider is created.
    ///     <para>Settings changed after calling this are kept, so a provider can still use another start timeout.</para>
    /// </summary>
    /// <param name="options">The options to configure.</param>
    /// <returns>The same options.</returns>
    public T Configure<T>(T options) where T : RGBDeviceProviderOptions
    {
        ArgumentNullException.ThrowIfNull(options);

        options.TimeProvider = TimeProvider;
        options.StartTimeout = DefaultStartTimeout;
        if (options is NativeSdkProviderOptions nativeOptions)
        {
            nativeOptions.LibrarySearchPaths ??= new List<string>();
            if (!nativeOptions.LibrarySearchPaths.Contains(PluginDirectory.FullName))
                nativeOptions.LibrarySearchPaths.Insert(0, PluginDirectory.FullName);
        }

        return options;
    }
}

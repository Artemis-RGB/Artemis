using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Artemis.Core.DryIoc.Factories;
using Artemis.Core.Services;
using DryIoc;
using RGB.NET.Core;

namespace Artemis.Core.DeviceProviders;

/// <inheritdoc />
/// <summary>
///     Allows you to implement and register your own device provider.
///     <para>
///         Every time the feature is enabled, Artemis creates a new RGB.NET provider through
///         <see cref="CreateRgbDeviceProvider" />, starts it and adds its devices. Disabling the feature removes the devices
///         and stops and disposes the RGB.NET provider again. <see cref="PluginFeature.Enable" /> runs before the RGB.NET
///         provider is created and <see cref="PluginFeature.Disable" /> after it is disposed, overriding them is optional.
///     </para>
/// </summary>
public abstract class DeviceProvider : PluginFeature
{
    // Enabling, disabling and restarting one at a time
    private readonly Lock _lifecycleLock = new();
    private PluginSetting<bool>? _turnOffLedsOnStopSetting;

    /// <summary>
    ///     Gets the RGB.NET device provider backing this Artemis device provider, or <see langword="null" /> while the feature
    ///     is disabled
    /// </summary>
    public IRGBDeviceProvider? RgbDeviceProvider { get; private set; }

    /// <summary>
    ///     Gets the state of the RGB.NET provider, <see cref="ProviderState.Stopped" /> while the feature is disabled.
    ///     <para>
    ///         A provider that couldn't connect when it started, for example because a vendor service isn't running, stays
    ///         enabled as <see cref="ProviderState.Unavailable" /> while RGB.NET keeps trying to connect.
    ///     </para>
    /// </summary>
    public ProviderState State => RgbDeviceProvider?.State ?? ProviderState.Stopped;

    /// <summary>
    ///     Gets the problem that keeps the RGB.NET provider from being <see cref="ProviderState.Ready" />, if any.
    /// </summary>
    public ProviderProblem? Problem => RgbDeviceProvider?.Problem;

    /// <summary>
    ///     Gets the problems the RGB.NET provider reported the last time it started, kept after the feature is disabled. A
    ///     problem that keeps the provider from working at all, a missing SDK, denied access or an invalid configuration,
    ///     fails enabling the feature.
    /// </summary>
    public IReadOnlyList<ProviderProblem> StartProblems
    {
        get;
        internal set
        {
            field = value;
            StartProblemsChanged?.Invoke(this, EventArgs.Empty);
        }
    } = [];

    /// <summary>
    ///     Occurs when the <see cref="State" /> of the RGB.NET provider changes.
    ///     <para>
    ///         Raised on an RGB.NET thread. Handlers must be quick and must not wait for the device provider, post to the UI
    ///         thread to update a view.
    ///     </para>
    /// </summary>
    public event EventHandler<ProviderStateChangedEventArgs>? StateChanged;

    /// <summary>
    ///     Occurs when <see cref="StartProblems" /> changed, each time the RGB.NET provider started. That's after its
    ///     <see cref="StateChanged" /> to <see cref="ProviderState.Ready" />, if it got that far.
    ///     <para>
    ///         Raised on the thread that enabled or restarted the device provider. Post to the UI thread to update a view.
    ///     </para>
    /// </summary>
    public event EventHandler? StartProblemsChanged;

    /// <summary>
    ///     Gets or sets a boolean indicating whether adding missing LEDs defined in a layout but missing on the device is
    ///     supported
    ///     <para>Note: Defaults to <see langword="true" />.</para>
    /// </summary>
    public bool CreateMissingLedsSupported { get; protected set; } = true;

    /// <summary>
    ///     Gets or sets a boolean indicating whether removing excess LEDs present in the device but missing in the layout is
    ///     supported
    ///     <para>Note: Defaults to <see langword="true" />.</para>
    /// </summary>
    public bool RemoveExcessiveLedsSupported { get; protected set; } = true;

    /// <summary>
    ///     Loads a layout for the specified device from <c>Layouts/{Manufacturer}/{DeviceType}</c> in the plugin folder and
    ///     wraps it in an <see cref="ArtemisLayout" />. The file is looked for in this order:
    ///     <list type="number">
    ///         <item>a JSON layout listing the USB ID of the device</item>
    ///         <item><c>{name}.json</c>, which contains the variants of keyboards for other physical layouts</item>
    ///         <item><c>{name}-{physical layout}.json</c> and <c>{name}-{physical layout}.xml</c>, for keyboards only</item>
    ///         <item><c>{name}.xml</c></item>
    ///         <item>a JSON layout listing the model of the device as its model or one of its other models</item>
    ///     </list>
    ///     The name is the one <see cref="GetDeviceLayoutName" /> returns.
    /// </summary>
    /// <param name="device">The device to load the layout for</param>
    /// <returns>
    ///     The resulting Artemis layout. If there is no layout file it is invalid, with the path of <c>{name}.json</c> as its
    ///     <see cref="ArtemisLayout.FilePath" />.
    /// </returns>
    public virtual ArtemisLayout LoadLayout(ArtemisDevice device)
    {
        return LoadLayout(device, Path.Combine(Plugin.Directory.FullName, "Layouts"));
    }

    /// <summary>
    ///     Loads a layout for the specified device from <c>{Manufacturer}/{DeviceType}</c> in the <c>User Layouts</c> folder
    ///     and wraps it in an <see cref="ArtemisLayout" />, the file is looked for like <see cref="LoadLayout(ArtemisDevice)" />
    ///     does. The default layout of a device prefers this layout over the one of the plugin.
    /// </summary>
    /// <param name="device">The device to load the layout for</param>
    /// <returns>
    ///     The resulting Artemis layout. If there is no layout file it is invalid, with the path of <c>{name}.json</c> as its
    ///     <see cref="ArtemisLayout.FilePath" />.
    /// </returns>
    public virtual ArtemisLayout LoadUserLayout(ArtemisDevice device)
    {
        return LoadLayout(device, UserLayoutsFolder);
    }

    /// <summary>
    ///     Gets or sets the folder <see cref="LoadUserLayout" /> looks in, the <c>User Layouts</c> folder unless a test
    ///     changes it.
    /// </summary>
    internal string UserLayoutsFolder { get; set; } = Constants.LayoutsFolder;

    private ArtemisLayout LoadLayout(ArtemisDevice device, string layoutsFolder)
    {
        IRGBDeviceInfo deviceInfo = device.RgbDevice.DeviceInfo;
        string directory = Path.Combine(layoutsFolder, deviceInfo.Manufacturer, device.DeviceType.ToString());
        string name = LayoutFileFinder.RemoveExtension(GetDeviceLayoutName(device));
        string? physicalLayout = deviceInfo.DeviceType == RGBDeviceType.Keyboard ? device.PhysicalLayout.ToString().ToUpper() : null;

        string? filePath = LayoutFileFinder.Find(directory, name, physicalLayout, deviceInfo.Model, deviceInfo.UsbId);
        return new ArtemisLayout(filePath ?? Path.Combine(directory, name + ".json"));
    }

    /// <summary>
    ///     Called when a keyboard is set up, to detect its logical layout: the language of its key legends.
    ///     <para>
    ///         By default this is the logical layout RGB.NET reports in <see cref="IKeyboardDeviceInfo.LogicalLayout" />.
    ///         Override it if the plugin knows the logical layout of devices RGB.NET can't tell, and return
    ///         <c>base.GetLogicalLayout(keyboard)</c> for the others.
    ///     </para>
    /// </summary>
    /// <param name="keyboard">The device to detect the layout for, always a device of the type <see cref="RGBDeviceType.Keyboard" /></param>
    /// <returns>
    ///     The logical layout, like <c>US</c> or <c>DE</c>, or <see langword="null" /> if it can't be told for this device. The
    ///     device then keeps the logical layout it had and the user selects it, see
    ///     <see cref="ArtemisDevice.IsLogicalLayoutDetected" />.
    /// </returns>
    public virtual string? GetLogicalLayout(IRGBDevice keyboard)
    {
        return (keyboard.DeviceInfo as IKeyboardDeviceInfo)?.LogicalLayout;
    }

    /// <summary>
    ///     Called when a keyboard is set up, to detect its physical layout: the shape of its keys, like ANSI or ISO.
    ///     <para>
    ///         By default this is the physical layout RGB.NET reports in <see cref="IKeyboardDeviceInfo.Layout" />. Override
    ///         it if the plugin knows the physical layout of devices RGB.NET can't tell, and return
    ///         <c>base.GetPhysicalLayout(keyboard)</c> for the others.
    ///     </para>
    /// </summary>
    /// <param name="keyboard">The device to detect the layout for, always a device of the type <see cref="RGBDeviceType.Keyboard" /></param>
    /// <returns>
    ///     The physical layout, or <see cref="KeyboardLayoutType.Unknown" /> if it can't be told for this device. The device then
    ///     keeps the physical layout it had and the user selects it, see <see cref="ArtemisDevice.IsPhysicalLayoutDetected" />.
    /// </returns>
    public virtual KeyboardLayoutType GetPhysicalLayout(IRGBDevice keyboard)
    {
        return keyboard.DeviceInfo is IKeyboardDeviceInfo keyboardInfo ? (KeyboardLayoutType) keyboardInfo.Layout : KeyboardLayoutType.Unknown;
    }

    /// <summary>
    ///     Called when determining which file name to use when loading the layout of the specified
    ///     <paramref name="device"></paramref>, see <see cref="LoadLayout(ArtemisDevice)" /> for the files that are tried
    ///     with it.
    /// </summary>
    /// <param name="device">The device to determine the layout file name for.</param>
    /// <returns>
    ///     A file name without an extension and, for keyboards, without the physical layout, by default the model of the
    ///     device. A <c>.json</c> or <c>.xml</c> extension is ignored.
    /// </returns>
    public virtual string GetDeviceLayoutName(ArtemisDevice device)
    {
        // Take out invalid file name chars, may not be perfect but neither are you
        return Path.GetInvalidFileNameChars().Aggregate(device.RgbDevice.DeviceInfo.Model, (current, c) => current.Replace(c, '-'));
    }

    /// <summary>
    ///     Called the first time a device is seen that Artemis has no settings for under its device ID. Return the
    ///     identifiers Artemis may have stored the device under before RGB.NET 4, if they differ from
    ///     <c>"{DeviceName}-{Manufacturer}-{Model}-{DeviceType}"</c> of its current device info, which Artemis tries first.
    ///     <para>
    ///         Artemis takes over the settings of the first identifier it has stored for this plugin and moves them to the
    ///         device ID. Profiles referring to the device by that identifier keep their LEDs.
    ///     </para>
    /// </summary>
    /// <param name="device">The RGB.NET device to return the legacy identifiers for</param>
    /// <returns>The identifiers to try, most likely first</returns>
    public virtual IEnumerable<string> GetLegacyIdentifiers(IRGBDevice device)
    {
        return [];
    }

    /// <summary>
    ///     Gets whether Artemis turns off the LEDs of this provider's devices before the provider stops: when the feature is
    ///     disabled and when Artemis exits. Otherwise the devices keep the last colors they got, or the vendor software takes
    ///     over. Disabled devices are left alone, and so are the devices when the provider restarts, see
    ///     <see cref="RestartAsync" />.
    ///     <para>
    ///         The user decides it with <see cref="TurnOffLedsOnStopSetting" />, <see cref="TurnOffLedsOnStopDefault" /> is the
    ///         value until then. Override it only if the plugin decides it itself, the setting does nothing then.
    ///     </para>
    /// </summary>
    public virtual bool TurnOffLedsOnStop => TurnOffLedsOnStopSetting?.Value ?? TurnOffLedsOnStopDefault;

    /// <summary>
    ///     Gets the setting the user turns <see cref="TurnOffLedsOnStop" /> on and off with in the plugin settings, stored with
    ///     the settings of the plugin. <see langword="null" /> if the provider isn't part of a plugin Artemis loaded.
    /// </summary>
    public PluginSetting<bool>? TurnOffLedsOnStopSetting => _turnOffLedsOnStopSetting ??= CreateTurnOffLedsOnStopSetting();

    /// <summary>
    ///     Gets whether <see cref="TurnOffLedsOnStop" /> is on until the user changes it, <see langword="false" /> unless
    ///     overridden.
    /// </summary>
    protected virtual bool TurnOffLedsOnStopDefault => false;

    /// <summary>
    ///     Called after Artemis released the control over the devices of this provider, like before the system goes to
    ///     sleep or while the session is locked. RGB.NET already stopped writing the devices and handed them back to the
    ///     vendor software if the provider can. Override it for anything else the vendor software needs.
    /// </summary>
    public virtual Task OnControlReleasedAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    ///     Called before Artemis takes back the control over the devices of this provider, like after the system woke up or
    ///     the session was unlocked.
    /// </summary>
    public virtual Task OnControlResumingAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    ///     Creates the RGB.NET provider for this device provider. Called every time the feature is enabled, RGB.NET providers
    ///     can't be started again once stopped. Pass the context's <see cref="DeviceProviderContext.LoggerFactory" /> to the
    ///     provider and configure its options with <see cref="DeviceProviderContext.Configure{T}" />.
    ///     <para>Don't start the provider, Artemis starts it and adds its devices.</para>
    /// </summary>
    /// <param name="context">The logger factory, time provider and plugin folder for the RGB.NET provider.</param>
    /// <returns>A new RGB.NET provider that hasn't been started.</returns>
    protected abstract IRGBDeviceProvider CreateRgbDeviceProvider(DeviceProviderContext context);

    /// <inheritdoc />
    public override void Enable()
    {
    }

    /// <inheritdoc />
    public override void Disable()
    {
    }

    /// <summary>
    ///     Stops the RGB.NET provider and starts a new one created by <see cref="CreateRgbDeviceProvider" />, like after
    ///     settings that go into the RGB.NET provider's options changed. Await it from the settings handler instead of
    ///     disabling and enabling the feature.
    ///     <list type="bullet">
    ///         <item>The devices are removed and added again, they keep their stored settings.</item>
    ///         <item><see cref="PluginFeature.Enable" /> and <see cref="PluginFeature.Disable" /> aren't called.</item>
    ///         <item>Does nothing while the feature is disabled.</item>
    ///         <item>
    ///             If the new RGB.NET provider can't start for a reason that fails enabling the feature too, the feature is
    ///             disabled and the exception is thrown.
    ///         </item>
    ///     </list>
    /// </summary>
    protected Task RestartAsync()
    {
        return Task.Run(() =>
        {
            try
            {
                lock (_lifecycleLock)
                {
                    // Without a provider it's disabled, or about to be: IsEnabled changes after the provider stopped
                    if (!IsEnabled || RgbDeviceProvider == null)
                        return;

                    // The devices come back right away, turning them off would only flash them
                    StopRgbDeviceProvider(false);
                    StartRgbDeviceProvider();
                }
            }
            catch (Exception e)
            {
                Info.LoadException = e;
                Plugin.Resolve<IPluginManagementService>().DisablePluginFeature(this, false);
                throw;
            }
        });
    }

    internal override void InternalEnable()
    {
        Enable();
        lock (_lifecycleLock)
        {
            StartRgbDeviceProvider();
        }
    }

    internal override void InternalDisable()
    {
        if (!IsEnabled)
            return;

        try
        {
            lock (_lifecycleLock)
            {
                StopRgbDeviceProvider(TurnOffLedsOnStop);
            }
        }
        finally
        {
            Disable();
        }
    }

    // Lifecycle lock
    private PluginSetting<bool>? CreateTurnOffLedsOnStopSetting()
    {
        // Without the Artemis services there are no settings, for example for a provider that isn't loaded as a plugin
        IPluginSettingsFactory? settingsFactory = Plugin?.Container?.Resolve<IPluginSettingsFactory>(IfUnresolved.ReturnDefault);
        return settingsFactory?.CreatePluginSettings(Plugin!).GetSetting($"TurnOffLedsOnStop.{GetType().Name}", TurnOffLedsOnStopDefault);
    }

    private void StartRgbDeviceProvider()
    {
        DeviceService deviceService = GetDeviceService();
        DeviceProviderContext context = new(
            Plugin.Resolve<Microsoft.Extensions.Logging.ILoggerFactory>(),
            TimeProvider.System,
            Plugin.Directory
        );

        IRGBDeviceProvider rgbDeviceProvider = CreateRgbDeviceProvider(context);
        rgbDeviceProvider.StateChanged += RgbDeviceProviderOnStateChanged;
        RgbDeviceProvider = rgbDeviceProvider;
        try
        {
            deviceService.AddDeviceProvider(this);
        }
        catch
        {
            RgbDeviceProvider = null;
            DisposeRgbDeviceProvider(rgbDeviceProvider);
            throw;
        }
    }

    // Lifecycle lock
    private void StopRgbDeviceProvider(bool turnOffLeds)
    {
        IRGBDeviceProvider? rgbDeviceProvider = RgbDeviceProvider;
        if (rgbDeviceProvider == null)
            return;

        try
        {
            GetDeviceService().RemoveDeviceProvider(this, turnOffLeds);
        }
        finally
        {
            RgbDeviceProvider = null;
            DisposeRgbDeviceProvider(rgbDeviceProvider);
        }
    }

    private DeviceService GetDeviceService()
    {
        return Plugin.Resolve<IDeviceService>() as DeviceService
               ?? throw new ArtemisPluginException(Plugin, "Device providers can only be enabled with Artemis' own device service");
    }

    private void DisposeRgbDeviceProvider(IRGBDeviceProvider rgbDeviceProvider)
    {
        try
        {
            // On the thread pool, so a caller on the UI thread can't deadlock the wait
            Task.Run(() => rgbDeviceProvider.DisposeAsync().AsTask()).GetAwaiter().GetResult();
        }
        finally
        {
            rgbDeviceProvider.StateChanged -= RgbDeviceProviderOnStateChanged;
        }
    }

    private void RgbDeviceProviderOnStateChanged(object? sender, ProviderStateChangedEventArgs e)
    {
        StateChanged?.Invoke(this, e);
    }
}
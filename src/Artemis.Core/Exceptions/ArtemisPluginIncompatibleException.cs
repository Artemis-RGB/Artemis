namespace Artemis.Core;

/// <summary>
///     An exception thrown when a plugin can't be used with this version of Artemis or on the current operating system
/// </summary>
public class ArtemisPluginIncompatibleException : ArtemisPluginException
{
    internal ArtemisPluginIncompatibleException(PluginInfo pluginInfo, string reason) : base(reason)
    {
        PluginInfo = pluginInfo;
    }

    /// <summary>
    ///     Gets the info of the plugin that isn't compatible, <see cref="PluginInfo.IncompatibilityReason" /> holds the reason
    /// </summary>
    public PluginInfo PluginInfo { get; }
}

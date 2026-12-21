using System.Collections.Generic;
using System.Threading;
using Artemis.Storage.Entities.Plugins;
using Artemis.Storage.Repositories.Interfaces;

namespace Artemis.Core;

/// <summary>
///     <para>This contains all the settings for your plugin. To access a setting use <see cref="GetSetting{T}" />.</para>
///     <para>To use this class, inject it into the constructor of your plugin.</para>
/// </summary>
public class PluginSettings
{
    private readonly IPluginRepository _pluginRepository;
    private readonly Dictionary<string, IPluginSetting> _settingEntities;
    private readonly Lock _settingEntitiesLock = new();

    internal PluginSettings(Plugin plugin, IPluginRepository pluginRepository)
    {
        Plugin = plugin;
        Plugin.Settings = this;

        _pluginRepository = pluginRepository;
        _settingEntities = new Dictionary<string, IPluginSetting>();
    }

    /// <summary>
    ///     Gets the plugin these settings belong to
    /// </summary>
    public Plugin Plugin { get; }

    /// <summary>
    ///     Gets the setting with the provided name. If the setting does not exist yet, it is created.
    /// </summary>
    /// <typeparam name="T">The type of the setting, can be any serializable type</typeparam>
    /// <param name="name">The name of the setting, may not be longer than 128 characters</param>
    /// <param name="defaultValue">The default value to use if the setting does not exist yet, or can't be read as <typeparamref name="T" /></param>
    public PluginSetting<T> GetSetting<T>(string name, T? defaultValue = default)
    {
        if (name.Length > 128)
            throw new ArtemisCoreException("Setting name cannot be longer than 128 characters");

        lock (_settingEntitiesLock)
        {
            // Return cached value if available
            if (_settingEntities.ContainsKey(name))
                return (PluginSetting<T>) _settingEntities[name];
            // Try to find in database
            PluginSettingEntity? settingEntity = _pluginRepository.GetSettingByNameAndGuid(name, Plugin.Guid);
            // If not found, create a new one
            if (settingEntity == null)
            {
                settingEntity = new PluginSettingEntity
                {
                    Name = name,
                    PluginGuid = Plugin.Guid,
                    Value = CoreJson.Serialize(defaultValue)
                };
                _pluginRepository.SaveSetting(settingEntity);
            }

            PluginSetting<T> pluginSetting = new(_pluginRepository, settingEntity, defaultValue);

            // This overrides null with the default value, I'm not sure if that's desirable because you
            // might expect something to go null and you might not
            // if (pluginSetting.Value == null && defaultValue != null)
            //    pluginSetting.Value = defaultValue;

            _settingEntities.Add(name, pluginSetting);
            return pluginSetting;
        }
    }

    /// <summary>
    ///     Saves all currently loaded settings
    /// </summary>
    public void SaveAllSettings()
    {
        foreach ((string _, IPluginSetting? pluginSetting) in _settingEntities)
            pluginSetting.Save();
    }

    internal void ClearSettings()
    {
        _settingEntities.Clear();
    }
}
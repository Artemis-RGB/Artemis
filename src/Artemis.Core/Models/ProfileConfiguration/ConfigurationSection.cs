using System;
using System.Collections.ObjectModel;
using System.Linq;
using Artemis.Storage.Entities.Profile.Configuration;

namespace Artemis.Core;

/// <summary>
///     Represents a configuration section that contains a collection of configuration items.
/// </summary>
public class ConfigurationSection : CorePropertyChanged
{
    /// <summary>
    ///     Creates a new instance of the <see cref="ProfileConfiguration" /> class.
    /// </summary>
    /// <param name="profileConfiguration">The profile configuration this section belongs to.</param>
    public ConfigurationSection(ProfileConfiguration profileConfiguration)
    {
        ProfileConfiguration = profileConfiguration;
    }

    /// <summary>
    ///     Gets the profile configuration this section belongs to.
    /// </summary>
    public ProfileConfiguration ProfileConfiguration { get; }

    /// <summary>
    ///     Gets or sets the name of the configuration section.
    /// </summary>
    public required string Name
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets or sets the ID of the setting this section depends on, <see langword="null" /> if it always applies.
    /// </summary>
    public Guid? DependsOnId
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets or sets the value the setting this section depends on must have for this section to apply, as stored JSON.
    /// </summary>
    public string? DependsOnValue
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets the collection of configuration items in this section.
    /// </summary>
    public ObservableCollection<IConfigurationItem> Items { get; } = [];

    /// <summary>
    ///     Adds a copy of the provided item, with its own ID, right after it.
    /// </summary>
    /// <returns>The copy that was added.</returns>
    public IConfigurationItem DuplicateItem(IConfigurationItem item)
    {
        int index = Items.IndexOf(item);
        if (index == -1)
            throw new ArtemisCoreException("Cannot duplicate an item that is not part of this section");

        IConfigurationItemEntity entity = SaveItem(item);
        entity.Id = Guid.NewGuid();
        if (entity is ConfigurationInputItemEntity inputEntity)
            inputEntity.Name += " copy";
        if (entity is ConfigurationZoneItemEntity zoneEntity)
            zoneEntity.ColorIndex = null;

        IConfigurationItem copy = LoadItem(entity)!;
        if (copy is ConfigurationInputItem copyInput && item is ConfigurationInputItem input)
            copyInput.DeserializeValue(input.SerializeValue());

        Items.Insert(index + 1, copy);
        return copy;
    }

    #region Storage

    internal static ConfigurationSection Load(ProfileConfiguration profileConfiguration, ConfigurationSectionEntity entity)
    {
        ConfigurationSection section = new(profileConfiguration) {Name = entity.Name, DependsOnId = entity.DependsOnId, DependsOnValue = entity.DependsOnValue};
        foreach (IConfigurationItemEntity itemEntity in entity.Items)
        {
            IConfigurationItem? item = LoadItem(itemEntity);
            if (item != null)
                section.Items.Add(item);
        }

        return section;
    }

    internal ConfigurationSectionEntity Save()
    {
        return new ConfigurationSectionEntity {Name = Name, Items = Items.Select(SaveItem).ToList(), DependsOnId = DependsOnId, DependsOnValue = DependsOnValue};
    }

    private static IConfigurationItem? LoadItem(IConfigurationItemEntity entity)
    {
        ConfigurationInputItem? inputItem = entity switch
        {
            ConfigurationStringItemEntity e => new ConfigurationStringItem {Id = e.Id, Name = e.Name},
            ConfigurationBooleanItemEntity e => new ConfigurationBooleanItem {Id = e.Id, Name = e.Name, TrueText = e.TrueText, FalseText = e.FalseText},
            ConfigurationNumericItemEntity e => new ConfigurationNumericItem {Id = e.Id, Name = e.Name, Minimum = e.Minimum, Maximum = e.Maximum, Slider = e.Slider, Step = e.Step, Unit = e.Unit},
            ConfigurationSKColorItemEntity e => new ConfigurationSKColorItem {Id = e.Id, Name = e.Name},
            ConfigurationColorGradientItemEntity e => new ConfigurationColorGradientItem {Id = e.Id, Name = e.Name},
            ConfigurationZoneItemEntity e => new ConfigurationZoneItem {Id = e.Id, Name = e.Name},
            _ => null
        };

        if (inputItem != null)
        {
            inputItem.Load((ConfigurationInputItemEntity) entity);
            return inputItem;
        }

        if (entity is ConfigurationTextItemEntity textItemEntity)
            return new ConfigurationTextItem {Id = textItemEntity.Id, Text = textItemEntity.Text};
        return null;
    }

    private static IConfigurationItemEntity SaveItem(IConfigurationItem item)
    {
        if (item is ConfigurationTextItem textItem)
            return new ConfigurationTextItemEntity {Id = textItem.Id, Text = textItem.Text};

        ConfigurationInputItemEntity entity = item switch
        {
            ConfigurationStringItem => new ConfigurationStringItemEntity(),
            ConfigurationBooleanItem booleanItem => new ConfigurationBooleanItemEntity {TrueText = booleanItem.TrueText, FalseText = booleanItem.FalseText},
            ConfigurationNumericItem numericItem => new ConfigurationNumericItemEntity {Minimum = numericItem.Minimum, Maximum = numericItem.Maximum, Slider = numericItem.Slider, Step = numericItem.Step, Unit = numericItem.Unit},
            ConfigurationSKColorItem => new ConfigurationSKColorItemEntity(),
            ConfigurationColorGradientItem => new ConfigurationColorGradientItemEntity(),
            ConfigurationZoneItem => new ConfigurationZoneItemEntity(),
            _ => throw new ArtemisCoreException($"Unknown configuration item type: {item.GetType()}")
        };

        ((ConfigurationInputItem) item).Save(entity);
        return entity;
    }

    #endregion
}
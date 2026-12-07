using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;
using Artemis.UI.Shared;
using DynamicData;
using DynamicData.Binding;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Section;

public partial class ConfigurationSectionViewModel : ActivatableViewModelBase
{
    [Notify] private ReadOnlyObservableCollection<ConfigurationItemContainerViewModel>? _items;
    [Notify] private bool _isFolded;
    [Notify] private bool _showFoldedMessage;
    [Notify] private string? _foldedMessage;
    [Notify] private string? _unfoldText;

    public ConfigurationSectionViewModel(ConfigurationSection configurationSection, IDeviceService deviceService)
    {
        ConfigurationSection = configurationSection;

        this.WhenActivated(d =>
        {
            ProfileConfiguration profileConfiguration = configurationSection.ProfileConfiguration;
            ConfigurationSection.Items
                .ToObservableChangeSet()
                .Transform(i => new ConfigurationItemContainerViewModel(i, ConfigurationItemViewModelFactory.Create(i, profileConfiguration, deviceService, Preview), profileConfiguration))
                .Bind(out ReadOnlyObservableCollection<ConfigurationItemContainerViewModel> items)
                .Subscribe(_ => Update())
                .DisposeWith(d);

            Items = items;
            Update();

            // Settings and the section itself follow the values of the settings they depend on
            Observable.FromEventPattern(h => profileConfiguration.ConfigurationChanged += h, h => profileConfiguration.ConfigurationChanged -= h)
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ => Update())
                .DisposeWith(d);
        });
    }

    public ConfigurationSection ConfigurationSection { get; }

    /// <summary>
    ///     Gets or sets the preview zones show and edit their LEDs on.
    /// </summary>
    public PreviewViewModel? Preview { get; set; }

    /// <summary>
    ///     Gives the setting the section depends on the value that makes the section apply.
    /// </summary>
    public void Unfold()
    {
        ConfigurationInputItem? dependency = GetDependency();
        if (dependency != null)
            ConfigurationSection.ProfileConfiguration.RestoreConfigurationValues(new Dictionary<Guid, string?> {[dependency.Id] = ConfigurationSection.DependsOnValue});
    }

    private ConfigurationInputItem? GetDependency()
    {
        return ConfigurationSection.ProfileConfiguration.ConfigurationInputItems.FirstOrDefault(i => i.Id == ConfigurationSection.DependsOnId);
    }

    private void Update()
    {
        if (Items == null)
            return;

        ProfileConfiguration profileConfiguration = ConfigurationSection.ProfileConfiguration;
        IsFolded = !profileConfiguration.IsSectionEnabled(ConfigurationSection);
        ConfigurationInputItem? dependency = IsFolded ? GetDependency() : null;

        // While folded only the setting it depends on stays, if it's in here; otherwise a line says how to unfold it
        ShowFoldedMessage = dependency != null && !ConfigurationSection.Items.Contains(dependency);
        string? choice = dependency?.GetChoices().FirstOrDefault(c => c.Value == ConfigurationSection.DependsOnValue).Name;
        FoldedMessage = dependency != null ? $"These apply when {dependency.Name} is {choice ?? "set differently"}." : null;
        UnfoldText = dependency != null && choice != null && profileConfiguration.IsItemEnabled(dependency) ? GetUnfoldText(dependency, choice) : null;

        ConfigurationItemContainerViewModel? lastShown = null;
        foreach (ConfigurationItemContainerViewModel item in Items)
        {
            item.IsFoldedAway = IsFolded && item.Item != dependency;
            item.ShowSeparator = false;
            item.Update();
            if (item.IsFoldedAway)
                continue;

            if (lastShown != null)
                lastShown.ShowSeparator = true;
            lastShown = item;
        }
    }

    private string GetUnfoldText(ConfigurationInputItem dependency, string choice)
    {
        if (dependency is ConfigurationBooleanItem)
            return ConfigurationSection.DependsOnValue == "true" ? "Turn on" : "Turn off";
        return $"Pick {choice}";
    }
}

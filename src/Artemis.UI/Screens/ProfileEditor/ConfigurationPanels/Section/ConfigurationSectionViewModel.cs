using System;
using System.Collections.ObjectModel;
using System.Reactive.Disposables.Fluent;
using Artemis.Core;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;
using Artemis.UI.Shared;
using DynamicData;
using DynamicData.Binding;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Section;

public partial class ConfigurationSectionViewModel : ActivatableViewModelBase
{
    [Notify] private ReadOnlyObservableCollection<ActivatableViewModelBase>? _items;

    public ConfigurationSectionViewModel(ConfigurationSection configurationSection)
    {
        ConfigurationSection = configurationSection;

        this.WhenActivated(d =>
        {
            ConfigurationSection.Items
                .ToObservableChangeSet()
                .Transform(ConfigurationItemViewModelFactory.Create)
                .Bind(out ReadOnlyObservableCollection<ActivatableViewModelBase> items)
                .Subscribe()
                .DisposeWith(d);

            Items = items;
        });
    }

    public ConfigurationSection ConfigurationSection { get; }
}

using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.UI.Shared;
using DynamicData;
using DynamicData.Binding;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Section;

/// <summary>
///     A configuration section as users see it, with selectable items, while designing.
/// </summary>
public partial class DesignSectionViewModel : ActivatableViewModelBase
{
    private readonly DesignProfileViewModel _designer;
    [Notify] private ReadOnlyObservableCollection<DesignItemViewModel>? _items;
    [Notify] private bool _isSelected;
    [Notify] private bool _isEmpty;
    [Notify] private string? _dependencyText;

    public DesignSectionViewModel(ConfigurationSection section, DesignProfileViewModel designer)
    {
        _designer = designer;
        Section = section;
        IsSelected = ReferenceEquals(designer.Selection, section);

        this.WhenActivated(d =>
        {
            Section.Items
                .ToObservableChangeSet()
                .Transform(i => new DesignItemViewModel(i, _designer))
                .Bind(out ReadOnlyObservableCollection<DesignItemViewModel> items)
                .Subscribe(_ => IsEmpty = Section.Items.Count == 0)
                .DisposeWith(d);

            Items = items;
            IsEmpty = Section.Items.Count == 0;
            UpdateDependencyText();

            // Show settings that depend on another setting the way users would see them with the current values
            ProfileConfiguration configuration = Section.ProfileConfiguration;
            Observable.FromEventPattern(h => configuration.ConfigurationChanged += h, h => configuration.ConfigurationChanged -= h)
                .Throttle(TimeSpan.FromMilliseconds(100))
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ =>
                {
                    UpdateDependencyText();
                    foreach (DesignItemViewModel item in items)
                        item.Update();
                })
                .DisposeWith(d);
        });
    }

    public ConfigurationSection Section { get; }

    public void Select()
    {
        _designer.Selection = Section;
    }

    private void UpdateDependencyText()
    {
        ConfigurationInputItem? dependency = Section.ProfileConfiguration.ConfigurationInputItems.FirstOrDefault(i => i.Id == Section.DependsOnId);
        string? choice = dependency?.GetChoices().FirstOrDefault(c => c.Value == Section.DependsOnValue).Name;
        DependencyText = dependency != null ? $"Folded up unless {dependency.Name} is {choice ?? "set differently"}" : null;
    }

    /// <summary>
    ///     Moves the item, from this or another section, to the provided position in this section.
    /// </summary>
    public void MoveItemHere(IConfigurationItem item, int index)
    {
        _designer.MoveItemTo(item, Section, index);
    }

    /// <summary>
    ///     Updates which of the section and its items show as selected.
    /// </summary>
    public void UpdateSelection(object? selection)
    {
        IsSelected = ReferenceEquals(selection, Section);
        if (Items == null)
            return;

        foreach (DesignItemViewModel item in Items)
            item.IsSelected = ReferenceEquals(selection, item.Item);
    }
}

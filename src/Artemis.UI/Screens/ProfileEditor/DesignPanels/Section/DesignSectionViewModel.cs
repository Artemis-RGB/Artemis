using System;
using System.Collections.ObjectModel;
using System.Reactive.Disposables.Fluent;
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
        });
    }

    public ConfigurationSection Section { get; }

    public void Select()
    {
        _designer.Selection = Section;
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

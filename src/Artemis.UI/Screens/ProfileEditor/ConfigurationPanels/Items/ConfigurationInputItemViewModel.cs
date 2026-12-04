using System;
using System.ComponentModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.UI.Shared;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;

public abstract class ConfigurationInputItemViewModel<TItem, T> : ActivatableViewModelBase where TItem : ConfigurationInputItem<T>
{
    protected ConfigurationInputItemViewModel(TItem item)
    {
        Item = item;
        ResetToDefault = ReactiveCommand.Create(() => Item.ResetToDefault());

        this.WhenActivated(d =>
        {
            Observable.FromEventPattern<PropertyChangedEventHandler, PropertyChangedEventArgs>(h => Item.PropertyChanged += h, h => Item.PropertyChanged -= h)
                .Select(e => e.EventArgs.PropertyName)
                .Where(p => p is nameof(ConfigurationInputItem<T>.Value) or nameof(ConfigurationInputItem<T>.DefaultValue) or nameof(ConfigurationInputItem<T>.DropdownValues))
                .Subscribe(_ =>
                {
                    this.RaisePropertyChanged(nameof(HasDropdown));
                    this.RaisePropertyChanged(nameof(SelectedDropdownValue));
                    this.RaisePropertyChanged(nameof(IsChanged));
                    OnValueChanged();
                })
                .DisposeWith(d);
        });
    }

    public TItem Item { get; }

    /// <summary>
    ///     Gets a value indicating whether the user picks the value from a dropdown instead of entering it.
    /// </summary>
    public bool HasDropdown => Item.DropdownValues.Count > 0;

    /// <summary>
    ///     Gets a value indicating whether the user changed the value away from the default.
    /// </summary>
    public bool IsChanged => !Equals(Item.Value, Item.DefaultValue);

    public ConfigurationDropdownValue<T>? SelectedDropdownValue
    {
        get => Item.DropdownValues.FirstOrDefault(d => Equals(d.Value, Item.Value));
        set
        {
            if (value != null)
                Item.Value = value.Value;
        }
    }

    /// <summary>
    ///     Gets the command that resets the value to the default value.
    /// </summary>
    /// <remarks>
    ///     A command rather than a method on purpose: Avalonia shares one method-binding trampoline between all closed
    ///     types of a generic class, which then fails to cast every view model but the first.
    /// </remarks>
    public ReactiveCommand<Unit, Unit> ResetToDefault { get; }

    /// <summary>
    ///     Called when the value, default value or dropdown values of the item changed.
    /// </summary>
    protected virtual void OnValueChanged()
    {
    }
}

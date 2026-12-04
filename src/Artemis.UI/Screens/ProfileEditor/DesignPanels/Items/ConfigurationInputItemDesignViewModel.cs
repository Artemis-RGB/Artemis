using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

/// <summary>
///     The type specific part of the inspector of a configuration item that accepts user input.
/// </summary>
public abstract class ConfigurationInputItemDesignViewModel : ConfigurationItemDesignViewModel
{
    protected ConfigurationInputItemDesignViewModel(ConfigurationInputItem item) : base(item)
    {
    }

    /// <summary>
    ///     Gets the dropdown options of the item.
    /// </summary>
    public ObservableCollection<DropdownOptionViewModel> Options { get; } = [];

    /// <summary>
    ///     Gets a value indicating whether users pick the value from a dropdown instead of entering it.
    /// </summary>
    public abstract bool HasDropdown { get; }

    public abstract void AddDropdownValue();
}

public abstract class ConfigurationInputItemDesignViewModel<TItem, T> : ConfigurationInputItemDesignViewModel where TItem : ConfigurationInputItem<T>
{
    private ConfigurationDropdownValue<T>? _defaultOption;

    protected ConfigurationInputItemDesignViewModel(TItem item) : base(item)
    {
        InputItem = item;
        SyncOptions();

        this.WhenActivated(d =>
        {
            Observable.FromEventPattern<PropertyChangedEventHandler, PropertyChangedEventArgs>(h => InputItem.PropertyChanged += h, h => InputItem.PropertyChanged -= h)
                .Select(e => e.EventArgs.PropertyName)
                .Subscribe(p =>
                {
                    // While designing, the value follows the default so that the preview shows what users will initially get
                    if (p == nameof(ConfigurationInputItem<T>.DefaultValue))
                        InputItem.ResetToDefault();
                    if (p is nameof(ConfigurationInputItem<T>.DefaultValue) or nameof(ConfigurationInputItem<T>.DropdownValues))
                    {
                        SyncOptions();
                        this.RaisePropertyChanged(nameof(HasDropdown));
                    }

                    OnItemPropertyChanged(p);
                })
                .DisposeWith(d);
        });
    }

    public TItem InputItem { get; }

    /// <inheritdoc />
    public override bool HasDropdown => InputItem.DropdownValues.Count > 0;

    /// <inheritdoc />
    public override void AddDropdownValue()
    {
        int number = InputItem.DropdownValues.Count + 1;
        ConfigurationDropdownValue<T> dropdownValue = new() {DisplayName = $"Option {number}", Value = CreateDropdownValue(number)};
        InputItem.DropdownValues.Add(dropdownValue);
    }

    /// <summary>
    ///     Gets a value indicating whether option values are numbers rather than text.
    /// </summary>
    protected virtual bool IsNumeric => false;

    /// <summary>
    ///     Creates the value of a newly added dropdown option.
    /// </summary>
    /// <param name="number">The number of the new option, starting at 1.</param>
    protected virtual T CreateDropdownValue(int number)
    {
        throw new NotSupportedException($"{GetType().Name} does not support dropdown values");
    }

    /// <summary>
    ///     Called when a property of the item changed.
    /// </summary>
    protected virtual void OnItemPropertyChanged(string? propertyName)
    {
    }

    private void SyncOptions()
    {
        List<ConfigurationDropdownValue<T>> options = InputItem.DropdownValues.ToList();

        // The default is always one of the options, and follows it when its value is edited
        ConfigurationDropdownValue<T>? matching = options.FirstOrDefault(o => Equals(o.Value, InputItem.DefaultValue));
        if (matching != null)
            _defaultOption = matching;
        else if (_defaultOption != null && options.Contains(_defaultOption))
            InputItem.DefaultValue = _defaultOption.Value;
        else if (options.Count > 0)
            InputItem.DefaultValue = options[0].Value;

        // Rebuilding while an option is being typed in would steal focus, only rebuild when options were added or removed
        if (!Options.Select(o => o.Option).SequenceEqual(options))
        {
            Options.Clear();
            foreach (ConfigurationDropdownValue<T> option in options)
            {
                Options.Add(new DropdownOptionViewModel(
                    option,
                    IsNumeric,
                    () => Equals(option.Value, InputItem.DefaultValue),
                    () => InputItem.DefaultValue = option.Value,
                    () => InputItem.DropdownValues.Remove(option)
                ));
            }
        }

        foreach (DropdownOptionViewModel option in Options)
            option.Refresh();
    }
}

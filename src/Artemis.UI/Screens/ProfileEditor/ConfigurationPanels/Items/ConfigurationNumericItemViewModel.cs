using System;
using System.ComponentModel;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;

public class ConfigurationNumericItemViewModel : ConfigurationInputItemViewModel<ConfigurationNumericItem, Numeric>
{
    public ConfigurationNumericItemViewModel(ConfigurationNumericItem item) : base(item)
    {
        this.WhenActivated(d => Observable.FromEventPattern<PropertyChangedEventHandler, PropertyChangedEventArgs>(h => Item.PropertyChanged += h, h => Item.PropertyChanged -= h)
            .Where(e => e.EventArgs.PropertyName is nameof(ConfigurationNumericItem.Unit) or nameof(ConfigurationNumericItem.Step))
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(ValueText));
                this.RaisePropertyChanged(nameof(UnitText));
            })
            .DisposeWith(d));
    }

    /// <summary>
    ///     Gets the value as shown next to the slider, with its unit.
    /// </summary>
    public string ValueText => Item.FormatValue(Item.Value);

    /// <summary>
    ///     Gets the unit shown after the number box, or <see langword="null" /> without a unit.
    /// </summary>
    public string? UnitText => string.IsNullOrWhiteSpace(Item.Unit) ? null : Item.Unit.Trim();

    /// <inheritdoc />
    protected override void OnValueChanged()
    {
        this.RaisePropertyChanged(nameof(ValueText));
    }
}

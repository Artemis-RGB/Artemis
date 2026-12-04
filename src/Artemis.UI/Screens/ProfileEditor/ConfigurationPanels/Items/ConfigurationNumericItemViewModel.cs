using System.Globalization;
using Artemis.Core;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;

public class ConfigurationNumericItemViewModel(ConfigurationNumericItem item) : ConfigurationInputItemViewModel<ConfigurationNumericItem, Numeric>(item)
{
    /// <summary>
    ///     Gets the value as shown next to the slider.
    /// </summary>
    public string ValueText => ((float) Item.Value).ToString("0.##", CultureInfo.CurrentCulture);

    /// <inheritdoc />
    protected override void OnValueChanged()
    {
        this.RaisePropertyChanged(nameof(ValueText));
    }
}

using Artemis.Core;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Section;
using Artemis.UI.Screens.ProfileEditor.DesignPanels;
using Artemis.UI.Shared;
using PropertyChanged.SourceGenerator;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Section;

/// <summary>
///     A configuration item as users see it, selectable while designing.
/// </summary>
public partial class DesignItemViewModel : ViewModelBase
{
    private readonly DesignProfileViewModel _designer;
    [Notify] private bool _isSelected;
    [Notify] private bool _isEnabled = true;
    [Notify] private string? _dependencyText;
    [Notify] private string? _warning;

    public DesignItemViewModel(IConfigurationItem item, DesignProfileViewModel designer)
    {
        _designer = designer;
        Item = item;
        UserView = ConfigurationItemViewModelFactory.Create(item, designer.ProfileConfiguration!, designer.DeviceService);
        IsSelected = ReferenceEquals(designer.Selection, item);
        Update();
    }

    public IConfigurationItem Item { get; }
    public ActivatableViewModelBase UserView { get; }

    public void Select()
    {
        _designer.Selection = Item;
    }

    /// <summary>
    ///     Updates whether the item applies with the current values, call when the configuration changed.
    /// </summary>
    public void Update()
    {
        if (Item is not ConfigurationInputItem inputItem || _designer.ProfileConfiguration == null)
            return;

        IsEnabled = _designer.ProfileConfiguration.IsItemEnabled(inputItem);
        DependencyText = ConfigurationItemContainerViewModel.Describe(_designer.ProfileConfiguration, inputItem);
        Warning = SettingUsages.GetWarning(_designer.ProfileConfiguration, inputItem);
    }
}

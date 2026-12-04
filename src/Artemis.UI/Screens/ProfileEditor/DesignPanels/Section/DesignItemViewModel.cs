using Artemis.Core;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;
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

    public DesignItemViewModel(IConfigurationItem item, DesignProfileViewModel designer)
    {
        _designer = designer;
        Item = item;
        UserView = ConfigurationItemViewModelFactory.Create(item);
        IsSelected = ReferenceEquals(designer.Selection, item);
    }

    public IConfigurationItem Item { get; }
    public ActivatableViewModelBase UserView { get; }

    public void Select()
    {
        _designer.Selection = Item;
    }
}

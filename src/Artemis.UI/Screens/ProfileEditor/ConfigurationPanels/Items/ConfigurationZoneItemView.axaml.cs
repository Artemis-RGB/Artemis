using Avalonia.Input;
using ReactiveUI.Avalonia;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;

public partial class ConfigurationZoneItemView : ReactiveUserControl<ConfigurationZoneItemViewModel>
{
    public ConfigurationZoneItemView()
    {
        InitializeComponent();
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        ViewModel?.SetHovered(true);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        ViewModel?.SetHovered(false);
    }
}

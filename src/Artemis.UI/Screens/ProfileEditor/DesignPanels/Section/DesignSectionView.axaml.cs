using Avalonia.Controls;
using Avalonia.Input;
using ReactiveUI.Avalonia;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Section;

public partial class DesignSectionView : ReactiveUserControl<DesignSectionViewModel>
{
    public DesignSectionView()
    {
        InitializeComponent();
    }

    private void SectionTitleOnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ViewModel?.Select();
    }

    private void ItemOnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control {DataContext: DesignItemViewModel item})
            item.Select();
    }
}

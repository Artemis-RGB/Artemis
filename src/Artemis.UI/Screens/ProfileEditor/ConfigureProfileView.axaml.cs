using Avalonia.Input;
using ReactiveUI.Avalonia;

namespace Artemis.UI.Screens.ProfileEditor;

public partial class ConfigureProfileView : ReactiveUserControl<ConfigureProfileViewModel>
{
    public ConfigureProfileView()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        // Escape ends editing a zone from anywhere on the page, not just the preview
        if (e is {Key: Key.Escape, Handled: false} && ViewModel?.PreviewViewModel.ZoneEditor != null)
        {
            ViewModel.PreviewViewModel.StopEditing();
            e.Handled = true;
        }
    }
}
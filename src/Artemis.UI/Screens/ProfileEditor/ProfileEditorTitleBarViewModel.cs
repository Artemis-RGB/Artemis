using Artemis.UI.Screens.ProfileEditor.MenuBar;
using Artemis.UI.Screens.Root;
using Artemis.UI.Shared;
using PropertyChanged.SourceGenerator;

namespace Artemis.UI.Screens.ProfileEditor;

public partial class ProfileEditorTitleBarViewModel : ViewModelBase
{
    [Notify] private ProfileViewModel? _host;

    public ProfileEditorTitleBarViewModel( MenuBarViewModel menuBarViewModel, DefaultTitleBarViewModel defaultTitleBarViewModel)
    {
        MenuBarViewModel = menuBarViewModel;
        DefaultTitleBarViewModel = defaultTitleBarViewModel;
    }

    public MenuBarViewModel MenuBarViewModel { get; }
    public DefaultTitleBarViewModel DefaultTitleBarViewModel { get; }
}
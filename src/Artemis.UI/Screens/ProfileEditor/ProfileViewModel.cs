using System;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Routing;
using Artemis.WebClient.Workshop.Models;
using Artemis.WebClient.Workshop.Services;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor;

public class ProfileViewModel : RoutableHostScreen<RoutableScreen, ProfileViewModelParameters>, IMainScreenViewModel
{
    private const int EditorTab = 0;
    private const int SettingsTab = 1;

    private readonly IProfileService _profileService;
    private readonly IWorkshopService _workshopService;
    private readonly IRouter _router;
    private readonly ObservableAsPropertyHelper<ViewModelBase?> _titleBarViewModel;
    private readonly ObservableAsPropertyHelper<bool> _showTabs;
    private Guid _profileId;
    private int _selectedTab;

    public ProfileViewModel(IProfileService profileService, IWorkshopService workshopService, IRouter router)
    {
        _profileService = profileService;
        _workshopService = workshopService;
        _router = router;

        _titleBarViewModel = this.WhenAnyValue(vm => vm.Screen).Select(screen => screen as IMainScreenViewModel)
            .Select(mainScreen => mainScreen?.TitleBarViewModel)
            .Do(titleBar =>
            {
                if (titleBar is ProfileEditorTitleBarViewModel profileEditorTitleBar)
                    profileEditorTitleBar.Host = this;
            })
            .ToProperty(this, vm => vm.TitleBarViewModel);

        // Authors switch between the editor and the settings, users only ever see the configure page
        _showTabs = this.WhenAnyValue(vm => vm.Screen)
            .Select(screen => screen is ProfileEditorViewModel or DesignProfileViewModel)
            .ToProperty(this, vm => vm.ShowTabs);
        this.WhenAnyValue(vm => vm.Screen).Subscribe(screen =>
        {
            _selectedTab = screen is DesignProfileViewModel ? SettingsTab : EditorTab;
            this.RaisePropertyChanged(nameof(SelectedTab));
        });
    }

    public ViewModelBase? TitleBarViewModel => _titleBarViewModel.Value;

    /// <summary>
    ///     Gets a value indicating whether the Editor and Settings tabs are shown.
    /// </summary>
    public bool ShowTabs => _showTabs.Value;

    /// <summary>
    ///     Gets or sets the selected tab, selecting another tab navigates to it.
    /// </summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (_selectedTab == value)
                return;

            _selectedTab = value;
            this.RaisePropertyChanged();
            _router.Navigate($"profile/{_profileId}/{(value == SettingsTab ? "design" : "editor")}");
        }
    }

    public void ToggleTab()
    {
        if (ShowTabs)
            SelectedTab = SelectedTab == SettingsTab ? EditorTab : SettingsTab;
    }

    /// <inheritdoc />
    public override async Task OnNavigating(ProfileViewModelParameters parameters, NavigationArguments args, CancellationToken cancellationToken)
    {
        ProfileConfiguration? profileConfiguration = _profileService.ProfileCategories.SelectMany(c => c.ProfileConfigurations).FirstOrDefault(c => c.ProfileId == parameters.ProfileId);

        // If the profile doesn't exist, cancel navigation
        if (profileConfiguration == null)
        {
            args.Cancel();
            return;
        }

        _profileId = parameters.ProfileId;

        // Redirect to the correct sub-page if no sub-page is specified
        if (args.PathSegments.Length >= 3)
            return;

        // If the profile has settings, go to the settings page
        if (profileConfiguration.IsConfigurable)
        {
            await args.Router.Navigate($"profile/{parameters.ProfileId}/configure");
        }
        // Otherwise either the workshop notice or the editor
        else
        {
            InstalledEntry? workshopEntry = _workshopService.GetInstalledEntryByProfile(profileConfiguration);
            if (workshopEntry != null && workshopEntry.AutoUpdate)
                await args.Router.Navigate($"profile/{parameters.ProfileId}/workshop");
            else
                await args.Router.Navigate($"profile/{parameters.ProfileId}/editor");
        }
    }
}

public class ProfileViewModelParameters
{
    public Guid ProfileId { get; set; }
}

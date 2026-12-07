using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Shared.Routing;
using Artemis.UI.Shared.Services;
using PropertyChanged.SourceGenerator;

namespace Artemis.UI.Screens.ProfileEditor;

/// <summary>
///     The page shown instead of a profile that failed to load.
/// </summary>
public partial class ProfileLoadFailedViewModel : RoutableScreen<ProfileViewModelParameters>
{
    private readonly IProfileService _profileService;
    private readonly IWindowService _windowService;
    private readonly IRouter _router;

    [Notify] private ProfileConfiguration? _profileConfiguration;
    [Notify] private string _title = string.Empty;
    [Notify] private string _message = string.Empty;

    public ProfileLoadFailedViewModel(IProfileService profileService, IWindowService windowService, IRouter router)
    {
        _profileService = profileService;
        _windowService = windowService;
        _router = router;
        ParameterSource = ParameterSource.Route;
    }

    public async Task TryAgain()
    {
        if (ProfileConfiguration != null)
            await _router.Navigate($"profile/{ProfileConfiguration.ProfileId}");
    }

    public void ShowDetails()
    {
        if (ProfileConfiguration?.BrokenStateException != null)
            _windowService.ShowExceptionDialog(Title, ProfileConfiguration.BrokenStateException);
    }

    /// <inheritdoc />
    public override Task OnNavigating(ProfileViewModelParameters parameters, NavigationArguments args, CancellationToken cancellationToken)
    {
        ProfileConfiguration = _profileService.ProfileCategories.SelectMany(c => c.ProfileConfigurations).FirstOrDefault(c => c.ProfileId == parameters.ProfileId);
        if (ProfileConfiguration == null)
        {
            args.Cancel();
            return Task.CompletedTask;
        }

        Title = $"{ProfileConfiguration.Name} couldn't be loaded";
        Message = ProfileConfiguration.BrokenStateException?.Message ?? ProfileConfiguration.BrokenState ?? "Something went wrong while loading the profile.";
        return Task.CompletedTask;
    }
}

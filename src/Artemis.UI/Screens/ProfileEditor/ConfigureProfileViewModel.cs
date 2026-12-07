using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Section;
using Artemis.UI.Services.Interfaces;
using Artemis.UI.Shared.Routing;
using Artemis.UI.Shared.Services;
using Artemis.UI.Shared.Services.Builders;
using Artemis.UI.Shared.Services.ProfileEditor;
using Artemis.WebClient.Workshop;
using Artemis.WebClient.Workshop.Models;
using Artemis.WebClient.Workshop.Services;
using Avalonia.Threading;
using DynamicData;
using DynamicData.Binding;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using Serilog;
using StrawberryShake;

namespace Artemis.UI.Screens.ProfileEditor;

public partial class ConfigureProfileViewModel : RoutableScreen<ProfileViewModelParameters>
{
    private readonly IProfileService _profileService;
    private readonly IProfileEditorService _profileEditorService;
    private readonly IRouter _router;
    private readonly INotificationService _notificationService;
    private readonly IWindowService _windowService;
    private readonly IWorkshopService _workshopService;
    private readonly IWorkshopUpdateService _workshopUpdateService;
    private readonly IWorkshopClient _workshopClient;
    private readonly ILogger _logger;

    [Notify] private ProfileConfiguration? _profileConfiguration;
    [Notify] private string? _turnedOffMessage;
    [Notify] private string? _conditionMessage;
    [Notify] private bool _canResetAll;
    [Notify] private ReadOnlyObservableCollection<ConfigurationSectionViewModel>? _sections;
    [Notify] private InstalledEntry? _workshopEntry;
    [Notify] private string? _workshopText;
    [Notify] private string? _updateMessage;
    [Notify] private bool _isUpdating;

    public ConfigureProfileViewModel(IProfileService profileService, IProfileEditorService profileEditorService, PreviewViewModel previewViewModel,
        Func<ConfigurationSection, ConfigurationSectionViewModel> getConfigurationSectionViewModel, IRouter router, INotificationService notificationService,
        IWindowService windowService, IWorkshopService workshopService, IWorkshopUpdateService workshopUpdateService, IWorkshopClient workshopClient, ILogger logger)
    {
        _profileService = profileService;
        _profileEditorService = profileEditorService;
        _router = router;
        _notificationService = notificationService;
        _windowService = windowService;
        _workshopService = workshopService;
        _workshopUpdateService = workshopUpdateService;
        _workshopClient = workshopClient;
        _logger = logger;
        ParameterSource = ParameterSource.Route;

        PreviewViewModel = previewViewModel;

        this.WhenActivated(d =>
        {
            this.WhenAnyValue(vm => vm.ProfileConfiguration)
                .Select(p => p?.ConfigurationSections.ToObservableChangeSet() ?? Observable.Empty<IChangeSet<ConfigurationSection>>())
                .Switch()
                .Transform(s =>
                {
                    ConfigurationSectionViewModel section = getConfigurationSectionViewModel(s);
                    section.Preview = PreviewViewModel;
                    return section;
                })
                .Bind(out ReadOnlyObservableCollection<ConfigurationSectionViewModel> sections)
                .Subscribe()
                .DisposeWith(d);

            Sections = sections;

            this.WhenAnyValue(vm => vm.ProfileConfiguration)
                .Select(p => p != null
                    ? Observable.FromEventPattern(h => p.ConfigurationChanged += h, h => p.ConfigurationChanged -= h).Select(_ => p)
                    : Observable.Empty<ProfileConfiguration>())
                .Switch()
                .Throttle(TimeSpan.FromMilliseconds(500))
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(p => _profileService.SaveProfileCategory(p.Category))
                .DisposeWith(d);

            this.WhenAnyValue(vm => vm.ProfileConfiguration)
                .Select(p => p != null
                    ? Observable.FromEventPattern(h => p.ConfigurationChanged += h, h => p.ConfigurationChanged -= h).Select(_ => p).StartWith(p)
                    : Observable.Return<ProfileConfiguration?>(null))
                .Switch()
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(p => CanResetAll = p?.ConfigurationInputItems.Any(i => i.IsChanged) ?? false)
                .DisposeWith(d);

            // Settings only show on devices while the profile runs, say so when it won't
            this.WhenAnyValue(vm => vm.ProfileConfiguration, vm => vm.ProfileConfiguration!.IsSuspended, vm => vm.ProfileConfiguration!.Category.IsSuspended)
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ => UpdateMessages())
                .DisposeWith(d);
        });
    }

    public PreviewViewModel PreviewViewModel { get; }

    public async Task ViewOnWorkshop()
    {
        if (WorkshopEntry != null)
            await _workshopService.NavigateToEntry(WorkshopEntry.Id, WorkshopEntry.EntryType);
    }

    public async Task Update()
    {
        InstalledEntry? entry = WorkshopEntry;
        ProfileConfiguration? configuration = ProfileConfiguration;
        if (entry == null || configuration == null || IsUpdating)
            return;

        // Don't lose changes that are still waiting on the throttled save, the update copies the settings over
        _profileService.SaveProfileCategory(configuration.Category);

        IsUpdating = true;
        try
        {
            // The update removes the old profile, which Core refuses while it's being edited
            await _profileEditorService.ChangeCurrentProfileConfiguration(null);

            bool updated = await _workshopUpdateService.AutoUpdateEntry(entry);
            // The update replaces the profile with a new one, which has its own ID
            InstalledEntry? updatedEntry = _workshopService.GetInstalledEntry(entry.Id);
            if (!updated || updatedEntry == null || !updatedEntry.TryGetMetadata("ProfileId", out Guid profileId))
            {
                _logger.Warning("Updating workshop profile {Entry} from its settings page didn't go through", entry.Name);
                await _profileEditorService.ChangeCurrentProfileConfiguration(configuration);
                _profileEditorService.ChangeSuspendedEditing(true);
                _notificationService.CreateNotification()
                    .WithTitle("Couldn't update the profile")
                    .WithMessage("The workshop may be unreachable, or the new version needs a newer version of Artemis.")
                    .WithSeverity(NotificationSeverity.Warning)
                    .Show();
                return;
            }

            _notificationService.CreateNotification()
                .WithTitle("Profile updated")
                .WithMessage($"{configuration.Name} is now on version {updatedEntry.ReleaseVersion}, your settings came along.")
                .WithSeverity(NotificationSeverity.Success)
                .Show();
            // The new version may not have settings anymore, the profile page picks where to go
            await _router.Navigate($"profile/{profileId}");
        }
        finally
        {
            IsUpdating = false;
        }
    }

    public void ResetAll()
    {
        ProfileConfiguration? configuration = ProfileConfiguration;
        if (configuration == null)
            return;

        IReadOnlyDictionary<Guid, string?> previous = configuration.CaptureConfigurationValues();
        configuration.ResetConfigurationToDefaults();
        _notificationService.CreateNotification()
            .WithTitle("Settings reset")
            .WithMessage($"Every setting of {configuration.Name} is back to how the profile came.")
            .WithTimeout(TimeSpan.FromSeconds(10))
            .HavingButton(b => b.WithText("Undo").WithAction(() => configuration.RestoreConfigurationValues(previous)))
            .Show();
    }

    public void TurnOn()
    {
        if (ProfileConfiguration == null)
            return;

        ProfileConfiguration.IsSuspended = false;
        ProfileConfiguration.Category.IsSuspended = false;
        _profileService.SaveProfileCategory(ProfileConfiguration.Category);
        UpdateMessages();
    }

    private void UpdateMessages()
    {
        ProfileConfiguration? configuration = ProfileConfiguration;
        if (configuration == null)
        {
            TurnedOffMessage = null;
            ConditionMessage = null;
            return;
        }

        if (configuration.IsSuspended)
            TurnedOffMessage = "This profile is turned off, so your settings won't show on your devices until you turn it on.";
        else if (configuration.Category.IsSuspended)
            TurnedOffMessage = $"The {configuration.Category.Name} category is turned off, so your settings won't show on your devices until you turn it on.";
        else
            TurnedOffMessage = null;

        if (configuration.Module != null)
            ConditionMessage = $"This profile only shows while {configuration.Module.Info.Name} is active.";
        else if (configuration.ActivationCondition.ExitNodeConnected)
            ConditionMessage = "This profile only shows at certain times, set by its activation conditions.";
        else
            ConditionMessage = null;
    }

    public async Task OpenEditor()
    {
        if (ProfileConfiguration == null)
            return;

        // Updates replace the whole profile, which would throw away whatever the user changed in the editor
        if (WorkshopEntry is {AutoUpdate: true} entry)
        {
            bool confirmed = await _windowService.ShowConfirmContentDialog(
                "Turn off automatic updates?",
                "This profile updates itself from the workshop, and an update would undo any changes you make in the editor. " +
                "To edit it, automatic updates have to be turned off. The settings on this page always carry over.",
                "Turn off and edit"
            );
            if (!confirmed)
                return;

            _workshopService.SetAutoUpdate(entry, false);
        }

        await _router.Navigate($"profile/{ProfileConfiguration.ProfileId}/editor");
    }

    private void LoadWorkshopEntry(ProfileConfiguration profileConfiguration)
    {
        WorkshopEntry = _workshopService.GetInstalledEntryByProfile(profileConfiguration);
        UpdateWorkshopTexts();
        if (WorkshopEntry == null)
            return;

        // Find out whether there's a newer version without holding up the page
        InstalledEntry entry = WorkshopEntry;
        Task.Run(async () =>
        {
            try
            {
                IOperationResult<IGetEntrySummaryByIdResult> result = await _workshopClient.GetEntrySummaryById.ExecuteAsync(entry.Id);
                if (result.Data?.Entry == null)
                    return;

                entry.ApplyEntrySummary(result.Data.Entry);
                _workshopService.SaveInstalledEntry(entry);
                Dispatcher.UIThread.Post(() =>
                {
                    if (WorkshopEntry == entry)
                        UpdateWorkshopTexts();
                });
            }
            catch (Exception e)
            {
                _logger.Debug(e, "Failed to check the workshop for a newer version of {Entry}", entry.Name);
            }
        });
    }

    private void UpdateWorkshopTexts()
    {
        InstalledEntry? entry = WorkshopEntry;
        WorkshopText = entry != null ? $"by {entry.Author} · v{entry.ReleaseVersion}" : null;

        if (entry?.LatestReleaseId == null || entry.LatestReleaseId == entry.ReleaseId)
            UpdateMessage = null;
        else if (entry.AutoUpdate)
            UpdateMessage = "A new version of this profile is on the workshop. Your settings carry over.";
        else
            UpdateMessage = "A new version of this profile is on the workshop. Your settings carry over, changes you made in the editor don't.";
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

        try
        {
            await _profileEditorService.ChangeCurrentProfileConfiguration(profileConfiguration);
        }
        catch (Exception)
        {
            await args.Router.Navigate($"profile/{parameters.ProfileId}/load-failed");
            return;
        }

        // Let the profile run normally so the preview and devices follow the settings
        _profileEditorService.ChangeSuspendedEditing(true);
        ProfileConfiguration = profileConfiguration;
        LoadWorkshopEntry(profileConfiguration);
    }

    /// <inheritdoc />
    public override async Task OnClosing(NavigationArguments args)
    {
        // Don't lose changes that are still waiting on the throttled save
        if (ProfileConfiguration != null)
            _profileService.SaveProfileCategory(ProfileConfiguration.Category);

        if (!args.Path.StartsWith("profile"))
        {
            ProfileConfiguration = null;
            await _profileEditorService.ChangeCurrentProfileConfiguration(null);
        }
    }
}
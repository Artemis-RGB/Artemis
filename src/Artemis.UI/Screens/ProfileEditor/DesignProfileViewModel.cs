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
using Artemis.UI.Screens.ProfileEditor.DesignPanels;
using Artemis.UI.Screens.ProfileEditor.DesignPanels.Inspector;
using Artemis.UI.Screens.ProfileEditor.DesignPanels.Section;
using Artemis.UI.Screens.ProfileEditor.DesignPanels.Section;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Routing;
using Artemis.UI.Shared.Services;
using Artemis.UI.Shared.Services.ProfileEditor;
using Artemis.UI.Shared.Services.ProfileEditor.Commands;
using DynamicData;
using DynamicData.Binding;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using SkiaSharp;

namespace Artemis.UI.Screens.ProfileEditor;

public partial class DesignProfileViewModel : RoutableScreen<ProfileViewModelParameters>, IMainScreenViewModel
{
    private readonly IProfileEditorService _profileEditorService;
    private readonly IProfileService _profileService;
    private readonly IRouter _router;
    private readonly IWindowService _windowService;

    [Notify] private ProfileConfiguration? _profileConfiguration;
    [Notify] private ReadOnlyObservableCollection<DesignSectionViewModel>? _sections;
    [Notify] private object? _selection;
    [Notify] private ActivatableViewModelBase? _inspector;

    public DesignProfileViewModel(IProfileService profileService, IProfileEditorService profileEditorService, IRouter router, IWindowService windowService,
        PreviewViewModel previewViewModel, ProfileEditorTitleBarViewModel titleBarViewModel, IDeviceService deviceService)
    {
        TitleBarViewModel = titleBarViewModel;
        DeviceService = deviceService;
        _profileService = profileService;
        _profileEditorService = profileEditorService;
        _router = router;
        _windowService = windowService;
        ParameterSource = ParameterSource.Route;

        PreviewViewModel = previewViewModel;
        this.WhenAnyValue(vm => vm.Selection).Subscribe(UpdateSelection);
        this.WhenAnyValue(vm => vm.Selection).Subscribe(s => PreviewViewModel.HighlightZone(s as ConfigurationZoneItem));

        this.WhenActivated(d =>
        {
            this.WhenAnyValue(vm => vm.ProfileConfiguration)
                .Select(p => p?.ConfigurationSections.ToObservableChangeSet() ?? Observable.Empty<IChangeSet<ConfigurationSection>>())
                .Switch()
                .Transform(s => new DesignSectionViewModel(s, this))
                .Bind(out ReadOnlyObservableCollection<DesignSectionViewModel> sections)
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
        });
    }

    public PreviewViewModel PreviewViewModel { get; }

    /// <inheritdoc />
    public ViewModelBase? TitleBarViewModel { get; }

    /// <summary>
    ///     Gets the device service, the zones shown to users list the devices of the user.
    /// </summary>
    public IDeviceService DeviceService { get; }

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

        // Let the profile run normally so the preview follows the defaults being edited
        _profileEditorService.ChangeSuspendedEditing(true);
        if (ProfileConfiguration != profileConfiguration)
            Selection = null;
        ProfileConfiguration = profileConfiguration;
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

    #region Header

    public async Task PreviewAsUser()
    {
        if (ProfileConfiguration != null)
            await _router.Navigate($"profile/{ProfileConfiguration.ProfileId}/configure");
    }

    public async Task Done()
    {
        if (ProfileConfiguration != null)
            await _router.Navigate($"profile/{ProfileConfiguration.ProfileId}/editor");
    }

    #endregion

    #region Adding

    public void AddToggle()
    {
        AddItem(new ConfigurationBooleanItem {Name = "New toggle", TrueText = "On", FalseText = "Off", DefaultValue = true});
    }

    public void AddNumber()
    {
        AddItem(new ConfigurationNumericItem {Name = "New number", Minimum = 0, Maximum = 100, Slider = true, DefaultValue = 50});
    }

    public void AddChoice()
    {
        ConfigurationStringItem item = new() {Name = "New choice"};
        item.DropdownValues.Add(new ConfigurationDropdownValue<string> {DisplayName = "Option 1", Value = "option-1"});
        item.DropdownValues.Add(new ConfigurationDropdownValue<string> {DisplayName = "Option 2", Value = "option-2"});
        item.DefaultValue = "option-1";
        AddItem(item);
    }

    public void AddText()
    {
        AddItem(new ConfigurationStringItem {Name = "New text", DefaultValue = string.Empty});
    }

    public void AddColor()
    {
        AddItem(new ConfigurationSKColorItem {Name = "New color", DefaultValue = SKColors.White});
    }

    public void AddGradient()
    {
        AddItem(new ConfigurationColorGradientItem {Name = "New gradient"});
    }

    public void AddZone()
    {
        // A new zone starts empty, with the author painting it right away
        ConfigurationZoneItem zone = new() {Name = "New zone"};
        zone.PickDefaultLeds([], PreviewViewModel.Devices);
        AddItem(zone);
        PreviewViewModel.StartEditing(zone, true);
    }

    public void AddTextBlock()
    {
        AddItem(new ConfigurationTextItem {Text = "Explain something about these settings."});
    }

    public void AddSection()
    {
        if (ProfileConfiguration == null)
            return;

        ConfigurationSection section = new(ProfileConfiguration) {Name = $"New section {ProfileConfiguration.ConfigurationSections.Count + 1}"};
        ProfileConfiguration.ConfigurationSections.Add(section);
        Selection = section;
    }

    private void AddItem(IConfigurationItem item)
    {
        if (ProfileConfiguration == null)
            return;

        // New settings go into the selected section, or the last one, creating one if there is none
        ConfigurationSection? section = Selection as ConfigurationSection ?? (Selection is IConfigurationItem selected ? FindSection(selected) : null);
        section ??= ProfileConfiguration.ConfigurationSections.LastOrDefault();
        if (section == null)
        {
            section = new ConfigurationSection(ProfileConfiguration) {Name = "General"};
            ProfileConfiguration.ConfigurationSections.Add(section);
        }

        if (item is ConfigurationInputItem inputItem)
            inputItem.ResetToDefault();
        section.Items.Add(item);
        Selection = item;
    }

    #endregion

    #region Editing

    /// <summary>
    ///     Puts the layer in the zone, or takes it out of its zone, as an editor command that can be undone.
    /// </summary>
    public void AssignLayerToZone(Layer layer, ConfigurationZoneItem? zone)
    {
        _profileEditorService.ExecuteCommand(new ChangeLayerZone(layer, zone));

        // Layers aren't part of the settings, so the warnings about zones without layers don't update by themselves
        foreach (DesignItemViewModel item in Sections?.SelectMany(s => s.Items ?? Enumerable.Empty<DesignItemViewModel>()) ?? [])
            item.Update();
    }

    /// <summary>
    ///     Moves the item to the provided position in the provided section.
    /// </summary>
    /// <param name="item">The item to move.</param>
    /// <param name="target">The section to move the item to, which may be the section it is in.</param>
    /// <param name="index">The position to insert the item at, counted before the item is taken out of its section.</param>
    public void MoveItemTo(IConfigurationItem item, ConfigurationSection target, int index)
    {
        ConfigurationSection? source = FindSection(item);
        if (source == null)
            return;

        if (source == target)
        {
            int from = source.Items.IndexOf(item);
            int to = index > from ? index - 1 : index;
            if (to == from)
                return;
            source.Items.Move(from, Math.Clamp(to, 0, source.Items.Count - 1));
        }
        else
        {
            source.Items.Remove(item);
            target.Items.Insert(Math.Clamp(index, 0, target.Items.Count), item);
        }

        // The inspector shows the section of the item, give it the new one
        Selection = null;
        Selection = item;
    }

    public void DuplicateItem(IConfigurationItem item)
    {
        ConfigurationSection? section = FindSection(item);
        if (section != null)
            Selection = section.DuplicateItem(item);
    }

    public async Task RemoveItem(IConfigurationItem item)
    {
        ConfigurationSection? section = FindSection(item);
        if (section == null || ProfileConfiguration == null)
            return;

        if (item is ConfigurationInputItem inputItem)
        {
            List<SettingUsageViewModel> usages = SettingUsages.Describe(ProfileConfiguration, inputItem);
            if (usages.Count > 0)
            {
                string what = item is ConfigurationZoneItem ? "These layers go back to their own LEDs" : "These stop getting its value";
                bool confirmed = await _windowService.ShowConfirmContentDialog(
                    $"Remove {inputItem.Name}",
                    $"{inputItem.Name} is used in:\n{string.Join("\n", usages.Select(u => $"• {u.Text}"))}\n\n{what}."
                );
                if (!confirmed)
                    return;
            }

            // Settings and sections that depended on it apply from now on
            foreach (ConfigurationInputItem dependent in ProfileConfiguration.ConfigurationInputItems.Where(i => i.DependsOnId == inputItem.Id))
            {
                dependent.DependsOnId = null;
                dependent.DependsOnValue = null;
            }

            foreach (ConfigurationSection dependent in ProfileConfiguration.ConfigurationSections.Where(s => s.DependsOnId == inputItem.Id))
            {
                dependent.DependsOnId = null;
                dependent.DependsOnValue = null;
            }
        }

        int index = section.Items.IndexOf(item);
        section.Items.Remove(item);
        Selection = section.Items.Count > 0 ? section.Items[Math.Min(index, section.Items.Count - 1)] : section;
    }

    public void MoveSection(ConfigurationSection section, int offset)
    {
        ObservableCollection<ConfigurationSection>? sections = ProfileConfiguration?.ConfigurationSections;
        if (sections == null)
            return;

        int index = sections.IndexOf(section);
        int target = index + offset;
        if (index != -1 && target >= 0 && target < sections.Count)
            sections.Move(index, target);
    }

    public async Task RemoveSection(ConfigurationSection section)
    {
        if (section.Items.Count > 0)
        {
            bool confirmed = await _windowService.ShowConfirmContentDialog(
                "Remove section",
                $"Remove \"{section.Name}\" and the {section.Items.Count} setting(s) in it? Node scripts using those settings will stop getting their values."
            );
            if (!confirmed)
                return;
        }

        ProfileConfiguration?.ConfigurationSections.Remove(section);
        Selection = null;
    }

    #endregion

    private ConfigurationSection? FindSection(IConfigurationItem item)
    {
        return ProfileConfiguration?.ConfigurationSections.FirstOrDefault(s => s.Items.Contains(item));
    }

    private void UpdateSelection(object? selection)
    {
        Inspector = selection switch
        {
            ConfigurationSection section => new SectionInspectorViewModel(section, this),
            IConfigurationItem item when FindSection(item) is { } section => new ItemInspectorViewModel(item, section, this),
            _ => null
        };

        if (Sections == null)
            return;
        foreach (DesignSectionViewModel section in Sections)
            section.UpdateSelection(selection);
    }
}

using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;
using Artemis.UI.Screens.ProfileEditor.DesignPanels.Inspector;
using Artemis.UI.Screens.ProfileEditor.DesignPanels.Section;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Routing;
using Artemis.UI.Shared.Services;
using Artemis.UI.Shared.Services.ProfileEditor;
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
        PreviewViewModel previewViewModel, ProfileEditorTitleBarViewModel titleBarViewModel)
    {
        TitleBarViewModel = titleBarViewModel;
        _profileService = profileService;
        _profileEditorService = profileEditorService;
        _router = router;
        _windowService = windowService;
        ParameterSource = ParameterSource.Route;

        PreviewViewModel = previewViewModel;
        this.WhenAnyValue(vm => vm.Selection).Subscribe(UpdateSelection);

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

        await _profileEditorService.ChangeCurrentProfileConfiguration(profileConfiguration);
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

    public void MoveItem(IConfigurationItem item, int offset)
    {
        ConfigurationSection? section = FindSection(item);
        if (section == null)
            return;

        int index = section.Items.IndexOf(item);
        int target = index + offset;
        if (target >= 0 && target < section.Items.Count)
        {
            section.Items.Move(index, target);
            return;
        }

        // Past the edge of its section, the item moves into the neighbouring section
        ObservableCollection<ConfigurationSection> sections = ProfileConfiguration!.ConfigurationSections;
        int sectionIndex = sections.IndexOf(section) + offset;
        if (sectionIndex < 0 || sectionIndex >= sections.Count)
            return;

        section.Items.Remove(item);
        if (offset < 0)
            sections[sectionIndex].Items.Add(item);
        else
            sections[sectionIndex].Items.Insert(0, item);
        Selection = null;
        Selection = item;
    }

    public void DuplicateItem(IConfigurationItem item)
    {
        ConfigurationSection? section = FindSection(item);
        if (section != null)
            Selection = section.DuplicateItem(item);
    }

    public void RemoveItem(IConfigurationItem item)
    {
        ConfigurationSection? section = FindSection(item);
        if (section == null)
            return;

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

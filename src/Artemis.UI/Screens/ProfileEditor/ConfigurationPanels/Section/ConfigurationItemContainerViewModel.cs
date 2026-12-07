using System.Linq;
using Artemis.Core;
using Artemis.UI.Shared;
using PropertyChanged.SourceGenerator;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Section;

/// <summary>
///     A configuration item as users see it, dimmed while a setting it depends on has another value.
/// </summary>
public partial class ConfigurationItemContainerViewModel : ViewModelBase
{
    private readonly ProfileConfiguration _profileConfiguration;
    [Notify] private bool _isEnabled = true;
    [Notify] private string? _dependencyText;
    [Notify] private string? _disabledTip;
    [Notify] private bool _isFoldedAway;
    [Notify] private bool _showSeparator;

    public ConfigurationItemContainerViewModel(IConfigurationItem item, ActivatableViewModelBase view, ProfileConfiguration profileConfiguration)
    {
        _profileConfiguration = profileConfiguration;
        Item = item;
        View = view;
        Update();
    }

    public IConfigurationItem Item { get; }
    public ActivatableViewModelBase View { get; }

    /// <summary>
    ///     Updates whether the item applies, call when the configuration changed.
    /// </summary>
    public void Update()
    {
        if (Item is not ConfigurationInputItem inputItem)
            return;

        IsEnabled = _profileConfiguration.IsItemEnabled(inputItem);
        DependencyText = Describe(_profileConfiguration, inputItem);
        // Only while it doesn't apply, a tooltip here would hide the tooltips of the setting itself
        DisabledTip = IsEnabled ? null : DependencyText;
    }

    /// <summary>
    ///     Describes what the provided setting depends on, <see langword="null" /> if it always applies.
    /// </summary>
    public static string? Describe(ProfileConfiguration profileConfiguration, ConfigurationInputItem item)
    {
        if (item.DependsOnId == null)
            return null;

        ConfigurationInputItem? dependency = profileConfiguration.ConfigurationInputItems.FirstOrDefault(i => i.Id == item.DependsOnId);
        if (dependency == null)
            return null;

        string? choice = dependency.GetChoices().FirstOrDefault(c => c.Value == item.DependsOnValue).Name;
        return choice != null ? $"Only applies when {dependency.Name} is {choice}" : $"Only applies depending on {dependency.Name}";
    }
}

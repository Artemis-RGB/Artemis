using System.Threading.Tasks;
using Artemis.Core;
using Artemis.UI.Shared;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Inspector;

/// <summary>
///     The inspector of the selected configuration section.
/// </summary>
public class SectionInspectorViewModel : ActivatableViewModelBase
{
    private readonly DesignProfileViewModel _designer;

    public SectionInspectorViewModel(ConfigurationSection section, DesignProfileViewModel designer)
    {
        _designer = designer;
        Section = section;
        Dependency = new DependencyPickerViewModel(
            section.ProfileConfiguration.ConfigurationInputItems,
            () => section.DependsOnId,
            () => section.DependsOnValue,
            (id, value) =>
            {
                section.DependsOnId = id;
                section.DependsOnValue = value;
            },
            "Users see this section folded up until it applies. When the setting it depends on is in this section, that setting stays visible."
        );
    }

    public ConfigurationSection Section { get; }

    /// <summary>
    ///     Gets the picker for the setting this section depends on.
    /// </summary>
    public DependencyPickerViewModel Dependency { get; }

    public void MoveUp()
    {
        _designer.MoveSection(Section, -1);
    }

    public void MoveDown()
    {
        _designer.MoveSection(Section, 1);
    }

    public async Task Remove()
    {
        await _designer.RemoveSection(Section);
    }
}

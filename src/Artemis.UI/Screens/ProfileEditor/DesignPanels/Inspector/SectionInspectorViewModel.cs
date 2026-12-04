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
    }

    public ConfigurationSection Section { get; }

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

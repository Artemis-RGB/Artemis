using System.Reactive;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.UI.Shared.Services.ProfileEditor;
using Artemis.UI.Shared.Services.ProfileEditor.Commands;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ProfileTree;

/// <summary>
///     Represents one of the zones a layer can be assigned to in the context menu of the profile tree.
/// </summary>
/// <remarks>
///     Deliberately not a view model base, the menu shows <see cref="ToString" /> instead of looking up a view.
/// </remarks>
public class LayerZoneOptionViewModel
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="LayerZoneOptionViewModel" /> class.
    /// </summary>
    /// <param name="name">The text of the option.</param>
    /// <param name="layer">The layer the option assigns.</param>
    /// <param name="zone">The zone to assign the layer to, <see langword="null" /> for the own LEDs of the layer.</param>
    /// <param name="profileEditorService">The editor service that executes the assignment.</param>
    /// <param name="isEnabled">Whether the option can be picked.</param>
    public LayerZoneOptionViewModel(string name, Layer layer, ConfigurationZoneItem? zone, IProfileEditorService profileEditorService, bool isEnabled = true)
    {
        Name = name;
        IsChecked = isEnabled && layer.ZoneId == zone?.Id;
        Assign = ReactiveCommand.Create(() => profileEditorService.ExecuteCommand(new ChangeLayerZone(layer, zone)), Observable.Return(isEnabled));
    }

    /// <summary>
    ///     Gets the text of the option.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets a value indicating whether the layer currently uses this option.
    /// </summary>
    public bool IsChecked { get; }

    /// <summary>
    ///     Gets the command that assigns the layer.
    /// </summary>
    public ReactiveCommand<Unit, Unit> Assign { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Name;
    }
}

using System.Reactive;
using Artemis.Core;
using Artemis.UI.Shared.Services.PropertyInput;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.Properties.Tree;

public interface ITreePropertyViewModel : IReactiveObject
{
    ILayerProperty BaseLayerProperty { get; }
    PropertyInputViewModel? PropertyInputViewModel { get; }
    ReactiveCommand<Unit, Unit> ResetToDefault { get; }
    bool KeyframesEnabled { get; set; }
    bool KeyframesSupported { get; }
    bool DataBindingEnabled { get; }
    double GetDepth();
    void ToggleCurrentLayerProperty();
}
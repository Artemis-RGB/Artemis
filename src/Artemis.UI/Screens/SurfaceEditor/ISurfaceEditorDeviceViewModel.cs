using System.Reactive;
using Artemis.Core;
using ReactiveUI;

namespace Artemis.UI.Screens.SurfaceEditor;

/// <summary>
///     A device shown in the surface editor, either on the surface or in the device list.
/// </summary>
public interface ISurfaceEditorDeviceViewModel
{
    ArtemisDevice Device { get; }
    ReactiveCommand<Unit, Unit> DetectInput { get; }
}

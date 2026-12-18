using System.Collections.Generic;
using System.Linq;
using Artemis.Core.DeviceProviders;
using Material.Icons;
using RGB.NET.Core;

namespace Artemis.UI.Shared.Utilities;

/// <summary>
///     Describes the state of an enabled device provider that isn't working as it should, for badges and tooltips
/// </summary>
/// <param name="Label">A short label for a badge</param>
/// <param name="Description">A sentence explaining what happened and what Artemis does about it, for a tooltip</param>
/// <param name="Icon">An icon for the state</param>
public sealed record DeviceProviderStateDescription(string Label, string Description, MaterialIconKind Icon)
{
    /// <summary>
    ///     Describes the current state of the provided device provider
    /// </summary>
    /// <returns>
    ///     The description, or <see langword="null" /> if the device provider is disabled, or ready without problems
    /// </returns>
    public static DeviceProviderStateDescription? For(DeviceProvider deviceProvider)
    {
        return For(deviceProvider.State, deviceProvider.Problem, deviceProvider.StartProblems);
    }

    /// <summary>
    ///     Describes the provided state of a device provider
    /// </summary>
    /// <param name="state">The state of the RGB.NET provider</param>
    /// <param name="problem">The problem that keeps the RGB.NET provider from being ready, if any</param>
    /// <param name="startProblems">The problems the RGB.NET provider reported the last time it started</param>
    /// <returns>
    ///     The description, or <see langword="null" /> for <see cref="ProviderState.Stopped" /> and for
    ///     <see cref="ProviderState.Ready" /> without devices that failed to load
    /// </returns>
    public static DeviceProviderStateDescription? For(ProviderState state, ProviderProblem? problem, IReadOnlyList<ProviderProblem> startProblems)
    {
        DeviceProviderStateDescription? description = state switch
        {
            ProviderState.Stopped => null,
            ProviderState.Ready => ForFailedDevices(startProblems),
            ProviderState.Connecting => new DeviceProviderStateDescription("Connecting",
                "The device provider is connecting to the software or service of its devices.", MaterialIconKind.TimerSand),
            ProviderState.Unavailable when problem?.Kind == ProviderProblemKind.Timeout => new DeviceProviderStateDescription("Not responding",
                "The software or service of the devices didn't answer in time. Artemis keeps trying to connect.", MaterialIconKind.AlertCircleOutline),
            ProviderState.Unavailable => new DeviceProviderStateDescription("Not available",
                "The software or service of the devices isn't running or can't be reached. Artemis keeps trying to connect.", MaterialIconKind.LinkVariantOff),
            ProviderState.Lost => new DeviceProviderStateDescription("Connection lost",
                "The device provider lost the connection to the software or service of its devices. Artemis reconnects when it's back.", MaterialIconKind.LinkVariantOff),
            ProviderState.Stopping => new DeviceProviderStateDescription("Stopping",
                "The device provider is stopping.", MaterialIconKind.TimerSand),
            _ => new DeviceProviderStateDescription(state.ToString(), $"The device provider is {state.ToString().ToLowerInvariant()}.", MaterialIconKind.HelpCircleOutline)
        };

        if (description != null && state != ProviderState.Ready && !string.IsNullOrWhiteSpace(problem?.Message))
            description = description with {Description = $"{description.Description}\n\nError: {problem.Message}"};
        return description;
    }

    private static DeviceProviderStateDescription? ForFailedDevices(IReadOnlyList<ProviderProblem> startProblems)
    {
        // Problems of the provider itself are over once it's ready, like a service that wasn't running yet
        List<ProviderProblem> deviceProblems = startProblems.Where(p => p.Device != null).ToList();
        if (deviceProblems.Count == 0)
            return null;

        string label = deviceProblems.Count == 1 ? "1 device failed" : $"{deviceProblems.Count} devices failed";
        string problems = string.Join("\n", deviceProblems.Select(p => $"• {p.Message}"));
        return new DeviceProviderStateDescription(label,
            $"The device provider is working, but couldn't load some devices when it started:\n{problems}", MaterialIconKind.AlertOutline);
    }
}

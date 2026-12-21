using System.Collections.Generic;
using System.Linq;
using Artemis.Core;
using Artemis.Core.DeviceProviders;
using Material.Icons;
using RGB.NET.Core;

namespace Artemis.UI.Shared.Utilities;

/// <summary>
///     Describes the state of an enabled plugin feature that isn't working as it should, for badges and tooltips: a
///     problem the feature reported about itself, or the state of a device provider
/// </summary>
/// <param name="Label">A short label for a badge</param>
/// <param name="Description">A sentence explaining what happened and what Artemis or the user can do about it, for a tooltip</param>
/// <param name="Icon">An icon for the state</param>
public sealed record PluginFeatureStateDescription(string Label, string Description, MaterialIconKind Icon)
{
    /// <summary>
    ///     Describes the current state of the provided plugin feature: the problem it reported about itself and, for a
    ///     device provider, the state of its RGB.NET provider
    /// </summary>
    /// <returns>
    ///     The description, or <see langword="null" /> if the feature didn't report a problem and isn't a device provider
    ///     that is enabled and not working as it should
    /// </returns>
    public static PluginFeatureStateDescription? For(PluginFeature feature)
    {
        PluginFeatureStateDescription? providerState = feature is DeviceProvider deviceProvider
            ? For(deviceProvider.State, deviceProvider.Problem, deviceProvider.StartProblems)
            : null;
        return For(feature.ReportedProblem, providerState);
    }

    /// <summary>
    ///     Combines the problem a feature reported about itself with the state of its device provider. The reported problem
    ///     is the more specific one, so it gets the badge and the device provider state follows in the tooltip.
    /// </summary>
    /// <param name="reportedProblem">The problem the feature reported about itself, if any</param>
    /// <param name="providerState">The description of the device provider state, if any</param>
    /// <returns>The description, or <see langword="null" /> if there is neither</returns>
    public static PluginFeatureStateDescription? For(PluginFeatureProblem? reportedProblem, PluginFeatureStateDescription? providerState)
    {
        if (reportedProblem == null)
            return providerState;

        string description = providerState == null
            ? reportedProblem.Description
            : $"{reportedProblem.Description}\n\n{providerState.Label}: {providerState.Description}";
        return new PluginFeatureStateDescription(reportedProblem.Label, description, MaterialIconKind.AlertCircleOutline);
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
    public static PluginFeatureStateDescription? For(ProviderState state, ProviderProblem? problem, IReadOnlyList<ProviderProblem> startProblems)
    {
        PluginFeatureStateDescription? description = state switch
        {
            ProviderState.Stopped => null,
            ProviderState.Ready => ForFailedDevices(startProblems),
            ProviderState.Connecting => new PluginFeatureStateDescription("Connecting",
                "The device provider is connecting to the software or service of its devices.", MaterialIconKind.TimerSand),
            ProviderState.Unavailable when problem?.Kind == ProviderProblemKind.Timeout => new PluginFeatureStateDescription("Not responding",
                "The software or service of the devices didn't answer in time. Artemis keeps trying to connect.", MaterialIconKind.AlertCircleOutline),
            ProviderState.Unavailable => new PluginFeatureStateDescription("Not available",
                "The software or service of the devices isn't running or can't be reached. Artemis keeps trying to connect.", MaterialIconKind.LinkVariantOff),
            ProviderState.Lost => new PluginFeatureStateDescription("Connection lost",
                "The device provider lost the connection to the software or service of its devices. Artemis reconnects when it's back.", MaterialIconKind.LinkVariantOff),
            ProviderState.Stopping => new PluginFeatureStateDescription("Stopping",
                "The device provider is stopping.", MaterialIconKind.TimerSand),
            _ => new PluginFeatureStateDescription(state.ToString(), $"The device provider is {state.ToString().ToLowerInvariant()}.", MaterialIconKind.HelpCircleOutline)
        };

        if (description != null && state != ProviderState.Ready && !string.IsNullOrWhiteSpace(problem?.Message))
            description = description with {Description = $"{description.Description}\n\nError: {problem.Message}"};
        return description;
    }

    private static PluginFeatureStateDescription? ForFailedDevices(IReadOnlyList<ProviderProblem> startProblems)
    {
        // Problems of the provider itself are over once it's ready, like a service that wasn't running yet
        List<ProviderProblem> deviceProblems = startProblems.Where(p => p.Device != null).ToList();
        if (deviceProblems.Count == 0)
            return null;

        string label = deviceProblems.Count == 1 ? "1 device failed" : $"{deviceProblems.Count} devices failed";
        string problems = string.Join("\n", deviceProblems.Select(p => $"• {p.Message}"));
        return new PluginFeatureStateDescription(label,
            $"The device provider is working, but couldn't load some devices when it started:\n{problems}", MaterialIconKind.AlertOutline);
    }
}

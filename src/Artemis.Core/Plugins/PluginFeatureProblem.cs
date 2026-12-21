namespace Artemis.Core;

/// <summary>
///     A problem a plugin feature reports about itself, such as software it needs that isn't running, shown next to the
///     feature on its plugin's page
/// </summary>
/// <param name="Label">A short label for a badge, for example "Proxy not running"</param>
/// <param name="Description">One or two sentences explaining the problem and what the user can do about it, for a tooltip</param>
public sealed record PluginFeatureProblem(string Label, string Description);

namespace Artemis.Core;

/// <summary>
///     Represents a place in a profile where a node script reads the value of a configuration item.
/// </summary>
/// <param name="Element">The profile element the script belongs to, <see langword="null" /> for the activation condition of the profile.</param>
/// <param name="Location">Where on the element the script is, such as its display condition or the data binding of one of its properties.</param>
public record ConfigurationItemUsage(RenderProfileElement? Element, string Location);

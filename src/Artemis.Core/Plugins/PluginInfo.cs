using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Artemis.Core;

/// <summary>
/// Represents basic info about a plugin and contains a reference to the instance of said plugin
/// </summary>
public class PluginInfo : IPrerequisitesSubject
{
    [JsonConstructor]
    internal PluginInfo()
    {
    }

    /// <summary>
    /// The plugins GUID
    /// </summary>
    [JsonRequired]
    [JsonInclude]
    public Guid Guid { get; internal init; }

    /// <summary>
    /// The name of the plugin
    /// </summary>
    [JsonRequired]
    [JsonInclude]
    public string Name { get; internal init; } = null!;

    /// <summary>
    /// The version of the plugin
    /// </summary>
    [JsonRequired]
    [JsonInclude]
    public string Version { get; internal init; } = null!;

    /// <summary>
    /// The main entry DLL, should contain a class implementing Plugin
    /// </summary>
    [JsonRequired]
    [JsonInclude]
    public string Main { get; internal init; } = null!;

    /// <summary>
    /// A short description of the plugin
    /// </summary>
    [JsonInclude]
    public string? Description { get; internal init; }

    /// <summary>
    /// Gets or sets the author of this plugin
    /// </summary>
    [JsonInclude]
    public string? Author { get; internal init; }

    /// <summary>
    /// Gets or sets the website of this plugin or its author
    /// </summary>
    [JsonInclude]
    public Uri? Website { get; internal init; }

    /// <summary>
    /// Gets or sets the repository of this plugin
    /// </summary>
    [JsonInclude]
    public Uri? Repository { get; internal init; }

    /// <summary>
    /// Gets or sets the help page of this plugin
    /// </summary>
    [JsonInclude]
    public Uri? HelpPage { get; internal init; }

    /// <summary>
    /// Gets or sets the help page of this plugin
    /// </summary>
    [JsonInclude]
    public Uri? License { get; internal init; }

    /// <summary>
    /// Gets or sets the author of this plugin
    /// </summary>
    [JsonInclude]
    public string? LicenseName { get; internal init; }

    /// <summary>
    /// The plugins display icon that's shown in the settings see <see href="https://materialdesignicons.com" /> for
    /// available icons
    /// </summary>
    [JsonInclude]
    public string? Icon { get; internal init; }

    /// <summary>
    /// Gets a boolean indicating whether this plugin requires elevated admin privileges
    /// </summary>
    [JsonInclude]
    public bool RequiresAdmin { get; internal init; }

    /// <summary>
    /// Gets or sets a boolean indicating whether hot reloading this plugin is supported
    /// </summary>
    [JsonInclude]
    public bool HotReloadSupported { get; internal init; } = true;

    /// <summary>
    /// Gets
    /// </summary>
    [JsonInclude]
    public PluginPlatform? Platforms { get; internal init; }
    
    /// <summary>
    /// Gets the minimum version of Artemis required by this plugin
    /// </summary>
    [JsonInclude]
    public Version? MinimumVersion { get; internal init; }

    /// <summary>
    /// Gets the plugin this info is associated with
    /// </summary>
    [JsonIgnore]
    public Plugin? Plugin { get; internal set; }

    /// <summary>
    /// Gets a string representing either a full path pointing to an svg or the markdown icon
    /// </summary>
    [JsonIgnore]
    public string? ResolvedIcon => Icon == null ? null : Icon.Contains('.') ? Plugin?.ResolveRelativePath(Icon) : Icon;

    /// <summary>
    /// Gets a boolean indicating whether this plugin is compatible with the current operating system and API version
    /// </summary>
    [JsonIgnore]
    public bool IsCompatible => IncompatibilityReason == null;

    /// <summary>
    ///     Gets the reason this plugin can't be used with this version of Artemis on the current operating system, or
    ///     <see langword="null" /> if it is compatible
    /// </summary>
    [JsonIgnore]
    public string? IncompatibilityReason => GetIncompatibilityReason(Constants.CurrentVersion);

    /// <inheritdoc />
    [JsonIgnore]
    public List<PluginPrerequisite> Prerequisites { get; } = [];

    /// <inheritdoc />
    [JsonIgnore]
    public IEnumerable<PluginPrerequisite> PlatformPrerequisites => Prerequisites.Where(p => p.AppliesToPlatform());
    
    /// <summary>
    ///     Gets the exception thrown while loading
    /// </summary>
    [JsonIgnore]
    public Exception? LoadException { get; internal set; }

    /// <summary>
    ///     Gets or sets the reason the plugin's assemblies can't be used, if they were built against libraries Artemis replaced.
    /// </summary>
    [JsonIgnore]
    internal string? AssemblyIncompatibilityReason { get; set; }

    [JsonIgnore]
    internal string PreferredPluginDirectory => $"{Main.Split(".dll")[0].Replace("/", "").Replace("\\", "")}-{Guid.ToString().Substring(0, 8)}";

    /// <inheritdoc />
    public bool ArePrerequisitesMet()
    {
        return PlatformPrerequisites.All(p => p.IsMet());
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{Name} v{Version} - {Guid}";
    }

    /// <summary>
    ///     Gets the reason this plugin is incompatible with the current operating system, the given Artemis version or the
    ///     libraries this version of Artemis comes with.
    /// </summary>
    /// <param name="currentVersion">The Artemis version to check against, usually <see cref="Constants.CurrentVersion" />.</param>
    /// <returns>The reason, or <see langword="null" /> if the plugin is compatible.</returns>
    internal string? GetIncompatibilityReason(string currentVersion)
    {
        if (!Platforms.MatchesCurrentOperatingSystem())
            return $"This plugin only supports the following operating system(s): {Platforms}";
        if (!VersionUtilities.MeetsMinimumVersion(currentVersion, MinimumVersion))
            return $"This plugin requires Artemis v{MinimumVersion} or later";
        return AssemblyIncompatibilityReason;
    }

    /// <summary>
    ///     Returns a boolean indicating whether this plugin info matches the provided search string
    /// </summary>
    /// <param name="search">The search string to match</param>
    /// <returns>A boolean indicating whether this plugin info matches the provided search string</returns>
    public bool MatchesSearch(string search)
    {
        return Name.Contains(search, StringComparison.InvariantCultureIgnoreCase) ||
               (Description != null && Description.Contains(search, StringComparison.InvariantCultureIgnoreCase));
    }
}
using System;
using System.Diagnostics.CodeAnalysis;

namespace Artemis.Core;

/// <summary>
///     Provides utilities for Artemis version strings, which carry a suffix like <c>-feature-x</c> on builds of branches other than master.
/// </summary>
public static class VersionUtilities
{
    /// <summary>
    ///     Parses the numeric part of a version string, ignoring a prerelease suffix (<c>-feature-x</c>) or build metadata (<c>+abc</c>).
    /// </summary>
    /// <param name="version">The version string to parse, e.g. <c>1.2026.1215.1-feature-x</c>.</param>
    /// <param name="result">The numeric part of the version, e.g. <c>1.2026.1215.1</c>.</param>
    /// <returns><see langword="true" /> if the numeric part could be parsed; otherwise <see langword="false" />.</returns>
    public static bool TryParseNumeric(string? version, [NotNullWhen(true)] out Version? result)
    {
        if (version == null)
        {
            result = null;
            return false;
        }

        ReadOnlySpan<char> span = version.AsSpan().Trim();
        int suffixStart = span.IndexOfAny('-', '+');
        if (suffixStart >= 0)
            span = span[..suffixStart];

        return Version.TryParse(span, out result);
    }

    /// <summary>
    ///     Determines whether an Artemis version meets a minimum version.
    ///     Local builds and versions that can't be parsed meet every minimum version.
    /// </summary>
    /// <param name="currentVersion">The Artemis version, usually <see cref="Constants.CurrentVersion" />.</param>
    /// <param name="minimumVersion">The minimum version; <see langword="null" /> means there is no minimum.</param>
    /// <returns><see langword="true" /> if the version meets the minimum version; otherwise <see langword="false" />.</returns>
    public static bool MeetsMinimumVersion(string currentVersion, Version? minimumVersion)
    {
        if (minimumVersion == null || currentVersion == "local")
            return true;

        return !TryParseNumeric(currentVersion, out Version? current) || current >= minimumVersion;
    }

    /// <summary>
    ///     Determines whether an Artemis version meets a minimum version given as a string.
    ///     A minimum version that can't be parsed is ignored, like a missing one.
    /// </summary>
    /// <param name="currentVersion">The Artemis version, usually <see cref="Constants.CurrentVersion" />.</param>
    /// <param name="minimumVersion">The minimum version; <see langword="null" /> means there is no minimum.</param>
    /// <returns><see langword="true" /> if the version meets the minimum version; otherwise <see langword="false" />.</returns>
    public static bool MeetsMinimumVersion(string currentVersion, string? minimumVersion)
    {
        return !TryParseNumeric(minimumVersion, out Version? minimum) || MeetsMinimumVersion(currentVersion, minimum);
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Artemis.Core;

/// <summary>
///     Finds plugins that were built against libraries this version of Artemis replaced (RGB.NET 3, HPPH 1), without loading
///     their assemblies.
/// </summary>
internal static class PluginAssemblyCheck
{
    private const string OUTDATED = "This plugin was built for an older version of Artemis";

    // RGB.NET 3 and older have the assembly version 0.0.1.0, RGB.NET 4 has 4.0.0.0
    private static readonly Version RgbNetVersion = new(4, 0, 0, 0);

    // ScreenCapture.NET 3 is built on HPPH 1
    private static readonly Version ScreenCaptureVersion = new(4, 0, 0, 0);

    // Every HPPH release has the assembly version 0.0.1.0, so its version can only be read from the copy a plugin comes with
    private const int HPPH_MAJOR_VERSION = 2;

    /// <summary>
    ///     Checks every assembly in the directory and its subdirectories.
    /// </summary>
    /// <returns>The reason the plugin can't be used, or <see langword="null" /> if none of its assemblies is outdated.</returns>
    public static string? GetIncompatibilityReason(DirectoryInfo directory)
    {
        foreach (FileInfo file in directory.EnumerateFiles("*.dll", SearchOption.AllDirectories).OrderBy(f => f.FullName, StringComparer.OrdinalIgnoreCase))
        {
            string? reason;
            try
            {
                using FileStream stream = file.OpenRead();
                reason = GetIncompatibilityReason(file.Name, stream);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            if (reason != null)
                return reason;
        }

        return null;
    }

    /// <summary>
    ///     Checks every assembly in the archive below <paramref name="directory" />, the archive folder holding the plugin.json.
    /// </summary>
    /// <returns>The reason the plugin can't be used, or <see langword="null" /> if none of its assemblies is outdated.</returns>
    public static string? GetIncompatibilityReason(ZipArchive archive, string directory)
    {
        IEnumerable<ZipArchiveEntry> entries = archive.Entries
            .Where(e => e.FullName.StartsWith(directory, StringComparison.Ordinal) && e.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase);

        foreach (ZipArchiveEntry entry in entries)
        {
            // Reading the metadata needs a seekable stream
            using MemoryStream stream = new();
            using (Stream entryStream = entry.Open())
                entryStream.CopyTo(stream);
            stream.Position = 0;

            string? reason = GetIncompatibilityReason(entry.Name, stream);
            if (reason != null)
                return reason;
        }

        return null;
    }

    /// <summary>
    ///     Checks one file. Files that aren't .NET assemblies, such as native libraries, are skipped.
    /// </summary>
    /// <param name="fileName">The file name, used in the reason.</param>
    /// <param name="stream">A seekable stream with the file's content.</param>
    /// <returns>The reason the plugin can't be used, or <see langword="null" /> if the assembly isn't outdated.</returns>
    public static string? GetIncompatibilityReason(string fileName, Stream stream)
    {
        try
        {
            using PEReader peReader = new(stream, PEStreamOptions.LeaveOpen);
            if (!peReader.HasMetadata)
                return null;

            MetadataReader reader = peReader.GetMetadataReader();
            if (!reader.IsAssembly)
                return null;

            foreach (AssemblyReferenceHandle handle in reader.AssemblyReferences)
            {
                AssemblyReference reference = reader.GetAssemblyReference(handle);
                string? reason = GetReferenceIncompatibility(fileName, reader.GetString(reference.Name), reference.Version);
                if (reason != null)
                    return reason;
            }

            return GetDefinitionIncompatibility(reader);
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }

    private static string? GetReferenceIncompatibility(string fileName, string name, Version version)
    {
        if (name == "RGB.NET.Presets")
            return $"{OUTDATED}: {fileName} uses RGB.NET.Presets, which Artemis no longer includes";
        if (name.StartsWith("RGB.NET.", StringComparison.Ordinal) && version < RgbNetVersion)
            return $"{OUTDATED}: {fileName} uses an older version of {name}";
        if (name.StartsWith("ScreenCapture.NET", StringComparison.Ordinal) && version < ScreenCaptureVersion)
            return $"{OUTDATED}: {fileName} uses an older version of {name}";
        return null;
    }

    private static string? GetDefinitionIncompatibility(MetadataReader reader)
    {
        string name = reader.GetString(reader.GetAssemblyDefinition().Name);
        if (name != "HPPH" && !name.StartsWith("HPPH.", StringComparison.Ordinal))
            return null;

        string? version = GetInformationalVersion(reader);
        if (version == null || !int.TryParse(version.Split('.')[0], out int major) || major >= HPPH_MAJOR_VERSION)
            return null;

        return $"{OUTDATED}: it comes with {name} {version.Split('+')[0]}, which Artemis can't use";
    }

    private static string? GetInformationalVersion(MetadataReader reader)
    {
        foreach (CustomAttributeHandle handle in reader.GetAssemblyDefinition().GetCustomAttributes())
        {
            CustomAttribute attribute = reader.GetCustomAttribute(handle);
            if (attribute.Constructor.Kind != HandleKind.MemberReference)
                continue;

            MemberReference constructor = reader.GetMemberReference((MemberReferenceHandle) attribute.Constructor);
            if (constructor.Parent.Kind != HandleKind.TypeReference)
                continue;

            TypeReference type = reader.GetTypeReference((TypeReferenceHandle) constructor.Parent);
            if (reader.GetString(type.Name) != "AssemblyInformationalVersionAttribute")
                continue;

            // The value is the constructor's only argument, after the 0x0001 prolog
            BlobReader value = reader.GetBlobReader(attribute.Value);
            if (value.ReadUInt16() != 1)
                return null;
            return value.ReadSerializedString();
        }

        return null;
    }
}

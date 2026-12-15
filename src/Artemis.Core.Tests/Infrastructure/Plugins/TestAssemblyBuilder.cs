using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Artemis.Core.Tests.Infrastructure.Plugins;

/// <summary>
///     Writes minimal .NET assemblies that only consist of their name, version attributes and assembly references, to test
///     code that reads assembly metadata without loading it.
/// </summary>
public static class TestAssemblyBuilder
{
    /// <summary>
    ///     Builds an assembly with the given name that references the given assemblies.
    /// </summary>
    /// <param name="name">The assembly name.</param>
    /// <param name="informationalVersion">The value of its AssemblyInformationalVersionAttribute, or <see langword="null" /> to leave it out.</param>
    /// <param name="references">The assemblies it references.</param>
    public static byte[] Build(string name, string? informationalVersion = null, params (string Name, Version Version)[] references)
    {
        MetadataBuilder metadata = new();
        metadata.AddModule(0, metadata.GetOrAddString(name + ".dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        AssemblyDefinitionHandle assembly = metadata.AddAssembly(metadata.GetOrAddString(name), new Version(1, 0, 0, 0), default, default, default, AssemblyHashAlgorithm.None);

        foreach ((string referenceName, Version version) in references)
            metadata.AddAssemblyReference(metadata.GetOrAddString(referenceName), version, default, default, default, default);

        if (informationalVersion != null)
        {
            AssemblyReferenceHandle runtime = metadata.AddAssemblyReference(metadata.GetOrAddString("System.Runtime"), new Version(10, 0, 0, 0), default, default, default, default);
            TypeReferenceHandle attributeType = metadata.AddTypeReference(runtime, metadata.GetOrAddString("System.Reflection"), metadata.GetOrAddString("AssemblyInformationalVersionAttribute"));

            BlobBuilder signature = new();
            new BlobEncoder(signature).MethodSignature(isInstanceMethod: true).Parameters(1, r => r.Void(), p => p.AddParameter().Type().String());
            MemberReferenceHandle constructor = metadata.AddMemberReference(attributeType, metadata.GetOrAddString(".ctor"), metadata.GetOrAddBlob(signature));

            BlobBuilder value = new();
            value.WriteUInt16(1);
            value.WriteSerializedString(informationalVersion);
            value.WriteUInt16(0);
            metadata.AddCustomAttribute(assembly, constructor, metadata.GetOrAddBlob(value));
        }

        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));

        ManagedPEBuilder peBuilder = new(PEHeaderBuilder.CreateLibraryHeader(), new MetadataRootBuilder(metadata), new BlobBuilder());
        BlobBuilder output = new();
        peBuilder.Serialize(output);
        return output.ToArray();
    }

    /// <summary>
    ///     Builds an assembly that references the given assemblies.
    /// </summary>
    public static byte[] Referencing(params (string Name, Version Version)[] references)
    {
        return Build("TestPlugin", null, references);
    }
}

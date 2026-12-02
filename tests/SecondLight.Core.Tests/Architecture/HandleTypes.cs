using System.Reflection.Metadata;
using System.Text;
using System.Text.RegularExpressions;

namespace SecondLight.Core.Tests.Architecture;

/// <summary>The type definitions a handle names: a type, a member's declaring type, an instantiation's arguments, an attribute's.</summary>
/// <param name="reader">The assembly's metadata.</param>
/// <param name="byName">Each type definition by its full name, as a serialized type name in an attribute spells it.</param>
internal sealed partial class HandleTypes(MetadataReader reader, IReadOnlyDictionary<string, TypeDefinitionHandle> byName)
{
    /// <summary>The types a signature names.</summary>
    public SignatureTypes Signatures { get; } = new();

    /// <summary>Every type definition found so far.</summary>
    public IReadOnlySet<TypeDefinitionHandle> Found => Signatures.Found;

    /// <summary>Adds the types <paramref name="handle"/> names; a type of another assembly names none.</summary>
    public void Entity(EntityHandle handle)
    {
        if (handle.IsNil)
        {
            return;
        }

        switch (handle.Kind)
        {
            case HandleKind.TypeDefinition:
                _ = Signatures.Add((TypeDefinitionHandle)handle);
                break;
            case HandleKind.TypeSpecification:
                _ = reader.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(Signatures, null);
                break;
            case HandleKind.MethodDefinition:
                _ = Signatures.Add(reader.GetMethodDefinition((MethodDefinitionHandle)handle).GetDeclaringType());
                break;
            case HandleKind.FieldDefinition:
                _ = Signatures.Add(reader.GetFieldDefinition((FieldDefinitionHandle)handle).GetDeclaringType());
                break;
            default:
                Other(handle);
                break;
        }
    }

    /// <summary>Adds each attribute's type, and every Core type its arguments name: a type argument is stored as its serialized name.</summary>
    public void Attributes(CustomAttributeHandleCollection attributes)
    {
        foreach (CustomAttributeHandle handle in attributes)
        {
            CustomAttribute attribute = reader.GetCustomAttribute(handle);
            Entity(attribute.Constructor);
            foreach (Match name in SerializedName().Matches(Encoding.UTF8.GetString(reader.GetBlobBytes(attribute.Value))))
            {
                if (byName.TryGetValue(name.Value, out TypeDefinitionHandle named))
                {
                    _ = Signatures.Add(named);
                }
            }
        }
    }

    // A member of another type or assembly, a generic method's instantiation, an indirect call's signature.
    private void Other(EntityHandle handle)
    {
        switch (handle.Kind)
        {
            case HandleKind.MemberReference:
                MemberReference member = reader.GetMemberReference((MemberReferenceHandle)handle);
                Entity(member.Parent);
                if (member.GetKind() == MemberReferenceKind.Method)
                {
                    _ = member.DecodeMethodSignature(Signatures, null);
                }
                else
                {
                    _ = member.DecodeFieldSignature(Signatures, null);
                }

                break;
            case HandleKind.MethodSpecification:
                MethodSpecification specification = reader.GetMethodSpecification((MethodSpecificationHandle)handle);
                Entity(specification.Method);
                _ = specification.DecodeSignature(Signatures, null);
                break;
            case HandleKind.StandaloneSignature:
                StandaloneSignature signature = reader.GetStandaloneSignature((StandaloneSignatureHandle)handle);
                if (signature.GetKind() == StandaloneSignatureKind.Method)
                {
                    _ = signature.DecodeMethodSignature(Signatures, null);
                }

                break;
            default:
                // A type of another assembly, a module, an assembly: nothing of Core's.
                break;
        }
    }

    [GeneratedRegex(@"SecondLight\.Core[\w.`+]*")]
    private static partial Regex SerializedName();
}

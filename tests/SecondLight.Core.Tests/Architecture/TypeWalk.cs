using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace SecondLight.Core.Tests.Architecture;

/// <summary>Walks one type definition: what it derives from and implements, its members' signatures and attributes, and its methods' bodies.</summary>
/// <param name="reader">The assembly's metadata.</param>
/// <param name="pe">The assembly, for the method bodies.</param>
/// <param name="found">Where the types named go.</param>
internal sealed class TypeWalk(MetadataReader reader, PEReader pe, HandleTypes found)
{
    private readonly MemberWalk _members = new(reader, found);

    /// <summary>Adds every type <paramref name="handle"/>'s definition names.</summary>
    public void Walk(TypeDefinitionHandle handle)
    {
        TypeDefinition type = reader.GetTypeDefinition(handle);
        found.Entity(type.BaseType);
        foreach (InterfaceImplementationHandle implemented in type.GetInterfaceImplementations())
        {
            InterfaceImplementation implementation = reader.GetInterfaceImplementation(implemented);
            found.Entity(implementation.Interface);
            found.Attributes(implementation.GetCustomAttributes());
        }

        found.Attributes(type.GetCustomAttributes());
        _members.GenericParameters(type.GetGenericParameters());
        foreach (MethodImplementationHandle implemented in type.GetMethodImplementations())
        {
            MethodImplementation implementation = reader.GetMethodImplementation(implemented);
            found.Entity(implementation.MethodBody);
            found.Entity(implementation.MethodDeclaration);
        }

        _members.Walk(type);
        foreach (MethodDefinitionHandle method in type.GetMethods())
        {
            Method(reader.GetMethodDefinition(method));
        }
    }

    private void Method(MethodDefinition method)
    {
        _ = method.DecodeSignature(found.Signatures, null);
        found.Attributes(method.GetCustomAttributes());
        _members.GenericParameters(method.GetGenericParameters());
        foreach (ParameterHandle parameter in method.GetParameters())
        {
            found.Attributes(reader.GetParameter(parameter).GetCustomAttributes());
        }

        if (method.RelativeVirtualAddress != 0)
        {
            BodyWalk.Walk(reader, pe.GetMethodBody(method.RelativeVirtualAddress), found);
        }
    }
}

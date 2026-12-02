using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace SecondLight.Core.Tests.Architecture;

/// <summary>
/// Walks one type definition: what it derives from and implements, its fields', properties', events' and methods' signatures
/// and attributes, and its methods' bodies; generic parameters through <see cref="BodyWalk.GenericParameters"/>.
/// </summary>
/// <param name="reader">The assembly's metadata.</param>
/// <param name="pe">The assembly, for the method bodies.</param>
/// <param name="found">Where the types named go.</param>
internal sealed class TypeWalk(MetadataReader reader, PEReader pe, HandleTypes found)
{
    /// <summary>Adds every type <paramref name="handle"/>'s definition names.</summary>
    public void Walk(TypeDefinitionHandle handle)
    {
        TypeDefinition type = reader.GetTypeDefinition(handle);
        found.Entity(type.BaseType);
        foreach (InterfaceImplementation implementation in type.GetInterfaceImplementations().Select(reader.GetInterfaceImplementation))
        {
            found.Entity(implementation.Interface);
            found.Attributes(implementation.GetCustomAttributes());
        }

        found.Attributes(type.GetCustomAttributes());
        BodyWalk.GenericParameters(reader, type.GetGenericParameters(), found);
        foreach (MethodImplementation implementation in type.GetMethodImplementations().Select(reader.GetMethodImplementation))
        {
            found.Entity(implementation.MethodBody);
            found.Entity(implementation.MethodDeclaration);
        }

        Members(type);
        foreach (MethodDefinition method in type.GetMethods().Select(reader.GetMethodDefinition))
        {
            Method(method);
        }
    }

    private void Members(TypeDefinition type)
    {
        foreach (FieldDefinition field in type.GetFields().Select(reader.GetFieldDefinition))
        {
            _ = field.DecodeSignature(found.Signatures, null);
            found.Attributes(field.GetCustomAttributes());
        }

        foreach (PropertyDefinition property in type.GetProperties().Select(reader.GetPropertyDefinition))
        {
            _ = property.DecodeSignature(found.Signatures, null);
            found.Attributes(property.GetCustomAttributes());
        }

        foreach (EventDefinition definition in type.GetEvents().Select(reader.GetEventDefinition))
        {
            found.Entity(definition.Type);
            found.Attributes(definition.GetCustomAttributes());
        }
    }

    private void Method(MethodDefinition method)
    {
        _ = method.DecodeSignature(found.Signatures, null);
        found.Attributes(method.GetCustomAttributes());
        BodyWalk.GenericParameters(reader, method.GetGenericParameters(), found);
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

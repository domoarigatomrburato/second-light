using System.Reflection.Metadata;

namespace SecondLight.Core.Tests.Architecture;

/// <summary>Walks a type's fields, properties and events, and generic parameters' constraints: their signatures and attributes.</summary>
/// <param name="reader">The assembly's metadata.</param>
/// <param name="found">Where the types named go.</param>
internal sealed class MemberWalk(MetadataReader reader, HandleTypes found)
{
    /// <summary>Adds every type <paramref name="type"/>'s fields, properties and events name.</summary>
    public void Walk(TypeDefinition type)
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

    /// <summary>Adds every type <paramref name="parameters"/>' constraints and attributes name.</summary>
    public void GenericParameters(GenericParameterHandleCollection parameters)
    {
        foreach (GenericParameter parameter in parameters.Select(reader.GetGenericParameter))
        {
            found.Attributes(parameter.GetCustomAttributes());
            foreach (GenericParameterConstraintHandle constraint in parameter.GetConstraints())
            {
                found.Entity(reader.GetGenericParameterConstraint(constraint).Type);
            }
        }
    }
}

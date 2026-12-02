using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace SecondLight.Core.Tests.Architecture;

/// <summary>
/// Which Core namespace references which, read from the built <c>SecondLight.Core</c> assembly's metadata: every type a type
/// names in its base type, interfaces, constraints, signatures, attributes (their type arguments included), generic arguments and
/// method bodies (locals, catch types, every token the IL names), its nested and compiler-generated types counted as its own.
/// A reference the compiler leaves no trace of (a constant inlined) is not read.
/// </summary>
internal static class CoreReferences
{
    /// <summary>The root namespace every Core type lies in.</summary>
    public const string Root = "SecondLight.Core";

    /// <summary>Every pair of Core namespaces one references the other in, once, with the first pair of types (by name) that makes it.</summary>
    public static IReadOnlyList<NamespaceReference> Read()
    {
        using FileStream file = File.OpenRead(typeof(ExceptionChain).Assembly.Location);
        using PEReader pe = new(file);
        return
        [
            .. Types(pe, pe.GetMetadataReader())
                .GroupBy(pair => (From: NamespaceOf(pair.From), To: NamespaceOf(pair.To)))
                .Select(group =>
                {
                    (string fromType, string toType) = group.OrderBy(pair => pair.From, StringComparer.Ordinal).ThenBy(pair => pair.To, StringComparer.Ordinal).First();
                    return new NamespaceReference(group.Key.From, group.Key.To, fromType, toType);
                }),
        ];
    }

    // The namespace of the type named fullName (Namespace.Outer+Nested): its outermost type's.
    private static string NamespaceOf(string fullName)
    {
        string outer = fullName.Split('+')[0];
        return outer[..outer.LastIndexOf('.', StringComparison.Ordinal)];
    }

    // Every (referencing type, referenced type) pair of two Core types, by full name.
    private static List<(string From, string To)> Types(PEReader pe, MetadataReader reader)
    {
        var names = reader.TypeDefinitions.ToDictionary(handle => handle, handle => FullName(reader, handle));
        var byName = names.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);
        List<(string From, string To)> references = [];
        foreach ((TypeDefinitionHandle handle, string name) in names.Where(pair => IsCore(pair.Value)))
        {
            HandleTypes found = new(reader, byName);
            new TypeWalk(reader, pe, found).Walk(handle);
            references.AddRange(found.Signatures.Found.Select(named => names[named]).Where(IsCore).Select(target => (name, target)));
        }

        return references;
    }

    private static bool IsCore(string fullName) => fullName.StartsWith(Root + ".", StringComparison.Ordinal);

    private static string FullName(MetadataReader reader, TypeDefinitionHandle handle)
    {
        TypeDefinition type = reader.GetTypeDefinition(handle);
        string name = reader.GetString(type.Name);
        TypeDefinitionHandle outer = type.GetDeclaringType();
        if (!outer.IsNil)
        {
            return FullName(reader, outer) + "+" + name;
        }

        string space = reader.GetString(type.Namespace);
        return space.Length == 0 ? name : space + "." + name;
    }
}

/// <summary>One Core namespace referencing another, and the first pair of types, by name, that makes it.</summary>
/// <param name="From">The referencing namespace.</param>
/// <param name="To">The referenced namespace.</param>
/// <param name="FromType">A type of <paramref name="From"/> that references <paramref name="ToType"/>.</param>
/// <param name="ToType">A type of <paramref name="To"/>.</param>
internal sealed record NamespaceReference(string From, string To, string FromType, string ToType);

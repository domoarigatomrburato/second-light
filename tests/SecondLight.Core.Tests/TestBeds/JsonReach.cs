using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace SecondLight.Core.Tests.TestBeds;

/// <summary>The types a source-generated JSON context reaches from some roots: their members, elements, keys and nullable underlying types.</summary>
internal static class JsonReach
{
    /// <summary>The enums <paramref name="context"/> reaches from <paramref name="roots"/>; from every type it serializes when none are given.</summary>
    public static List<Type> EnumsReachedBy(JsonSerializerContext context, params IEnumerable<Type> roots) =>
        [.. Reached(context, roots).Where(type => type.IsEnum)];

    /// <summary>Every type <paramref name="context"/> reaches from <paramref name="roots"/>; from every type it serializes when none are given.</summary>
    public static HashSet<Type> Reached(JsonSerializerContext context, params IEnumerable<Type> roots)
    {
        Queue<Type> pending = new(roots.Any() ? roots : Serialized(context));
        HashSet<Type> seen = [];
        while (pending.TryDequeue(out Type? type))
        {
            if (Nullable.GetUnderlyingType(type) is { } underlying)
            {
                pending.Enqueue(underlying);
                continue;
            }

            if (!seen.Add(type) || context.GetTypeInfo(type) is not { } info)
            {
                continue;
            }

            foreach (Type next in info.Properties.Select(property => property.PropertyType).Append(info.ElementType).Append(info.KeyType).OfType<Type>())
            {
                pending.Enqueue(next);
            }
        }

        return seen;
    }

    // The types of the context's JsonTypeInfo properties.
    private static IEnumerable<Type> Serialized(JsonSerializerContext context) =>
        context.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(property => property.PropertyType.IsAssignableTo(typeof(JsonTypeInfo)))
            .Select(property => ((JsonTypeInfo)property.GetValue(context)!).Type);
}

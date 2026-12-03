namespace SecondLight.Core.Tests.Architecture;

/// <summary>
/// The directions between Core's namespaces, read from the built assembly's metadata (<see cref="CoreReferences"/>): a
/// namespace of a rule, with its children, references no type of the namespaces the rule puts above it, nor of their children.
/// </summary>
[TestClass]
public sealed class NamespaceDirectionTests
{
    private static readonly Lazy<IReadOnlyList<NamespaceReference>> _references = new(CoreReferences.Read);

    /// <summary>Each rule: its name, the namespaces it holds, and the namespaces they reference none of; each with its children.</summary>
    public static IEnumerable<object[]> Rules =>
    [
        ["the record's contract lies below install, the games service, the library, graphics, routes and components", (string[])["Records"], (string[])["Install", "Games", "Library", "Graphics", "Routes", "Components"]],
        ["the library, graphics and routes lie below install and the games service", (string[])["Library", "Graphics", "Routes"], (string[])["Install", "Games"]],
        ["the DLSS update lies above routes, executables, components, the network, the platform, storage, the record's contract, graphics, install and the library", (string[])["Routes", "Executables", "Components", "Net", "Platform", "Storage", "Records", "Graphics", "Install", "Library"], (string[])["DlssUpdates"]],
        ["the games service lies above the DLSS update", (string[])["DlssUpdates"], (string[])["Games"]],
        ["the DLSS update references nothing of the route install's plans", (string[])["DlssUpdates"], (string[])["Install.Plans"]],
    ];

    [TestMethod]
    [DynamicData(nameof(Rules))]
    public void A_namespace_references_no_type_its_rule_puts_above_it(string rule, string[] from, string[] above)
    {
        foreach (string held in from)
        {
            Assert.IsTrue(_references.Value.Any(reference => IsIn(reference.From, held)), $"{CoreReferences.Root}.{held} references nothing: the rule would read nothing");
        }

        string[] violations =
        [
            .. _references.Value
                .Where(reference => from.Any(held => IsIn(reference.From, held)) && above.Any(space => IsIn(reference.To, space)))
                .Select(reference => $"{reference.FromType} references {reference.ToType}")
                .Order(StringComparer.Ordinal),
        ];

        Assert.IsEmpty(violations, $"Rule \"{rule}\" is broken:\n{string.Join('\n', violations)}");
    }

    [TestMethod]
    public void The_diagnosis_is_a_leaf_referencing_nothing_of_ours_outside_it()
    {
        Assert.IsTrue(_references.Value.Any(reference => IsIn(reference.From, "Diagnosis")), $"{CoreReferences.Root}.Diagnosis references nothing: the rule would read nothing");

        string[] violations =
        [
            .. _references.Value
                .Where(reference => IsIn(reference.From, "Diagnosis") && !IsIn(reference.To, "Diagnosis"))
                .Select(reference => $"{reference.FromType} references {reference.ToType}")
                .Order(StringComparer.Ordinal),
        ];

        Assert.IsEmpty(violations, $"The diagnosis references outside itself:\n{string.Join('\n', violations)}");
    }

    // Whether the namespace space is Root.relative or below it.
    private static bool IsIn(string space, string relative)
    {
        string named = $"{CoreReferences.Root}.{relative}";
        return space == named || space.StartsWith(named + ".", StringComparison.Ordinal);
    }
}

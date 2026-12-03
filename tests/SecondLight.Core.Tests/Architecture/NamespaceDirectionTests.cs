namespace SecondLight.Core.Tests.Architecture;

/// <summary>
/// The directions between Core's namespaces, read from the built assembly's metadata (<see cref="CoreReferences"/>): a
/// namespace of a rule, with its children, references no type of the namespaces the rule puts above it, nor of their children.
/// </summary>
[TestClass]
public sealed class NamespaceDirectionTests
{
    // The namespaces the diagnosis's evidence readers read the machine, the record and the state through, besides the diagnosis and its texts.
    private static readonly string[] _evidenceMayReference = ["Diagnosis", "Resources", "Platform", "Records", "State", "Library", "Install", "Routes", "Net", "Storage"];

    // The namespaces the diagnosis's rules read their typed inputs from, besides the diagnosis, its evidence and its texts.
    private static readonly string[] _rulesMayReference = ["Diagnosis", "Resources", "Records", "State", "Routes", "Platform", "Install"];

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
        string[] violations = Violations(from, reference => above.Any(space => IsIn(reference.To, space)));

        Assert.IsEmpty(violations, $"Rule \"{rule}\" is broken:\n{string.Join('\n', violations)}");
    }

    [TestMethod]
    public void The_diagnosis_references_nothing_of_ours_but_its_texts_and_its_evidence_readers()
    {
        string[] violations = Violations(
            ["Diagnosis"],
            reference => !IsIn(reference.From, "Diagnosis.Evidence") && !IsIn(reference.From, "Diagnosis.Rules") && !IsIn(reference.To, "Diagnosis") && !IsIn(reference.To, "Resources"));

        Assert.IsEmpty(violations, $"The diagnosis references outside itself and the resources:\n{string.Join('\n', violations)}");
    }

    [TestMethod]
    public void The_rules_reference_the_diagnosis_the_texts_the_record_the_state_the_routes_the_platform_and_install_only()
    {
        string[] violations = Violations(["Diagnosis.Rules"], reference => !_rulesMayReference.Any(space => IsIn(reference.To, space)));

        Assert.IsEmpty(violations, $"The rules reference outside their allowance:\n{string.Join('\n', violations)}");
    }

    [TestMethod]
    public void The_evidence_readers_reference_the_diagnosis_the_texts_the_platform_the_record_the_state_and_the_library_only()
    {
        string[] violations = Violations(["Diagnosis.Evidence"], reference => !_evidenceMayReference.Any(space => IsIn(reference.To, space)));

        Assert.IsEmpty(violations, $"The evidence readers reference outside their allowance:\n{string.Join('\n', violations)}");
    }

    // Every reference out of the namespaces from (and their children) that broken says breaks the rule, by type; each of
    // from must reference something, or the rule would read nothing.
    private static string[] Violations(string[] from, Func<NamespaceReference, bool> broken)
    {
        foreach (string held in from)
        {
            Assert.IsTrue(_references.Value.Any(reference => IsIn(reference.From, held)), $"{CoreReferences.Root}.{held} references nothing: the rule would read nothing");
        }

        return
        [
            .. _references.Value
                .Where(reference => from.Any(held => IsIn(reference.From, held)) && broken(reference))
                .Select(reference => $"{reference.FromType} references {reference.ToType}")
                .Order(StringComparer.Ordinal),
        ];
    }

    // Whether the namespace space is Root.relative or below it.
    private static bool IsIn(string space, string relative)
    {
        string named = $"{CoreReferences.Root}.{relative}";
        return space == named || space.StartsWith(named + ".", StringComparison.Ordinal);
    }
}

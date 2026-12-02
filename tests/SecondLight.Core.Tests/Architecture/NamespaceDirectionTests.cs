namespace SecondLight.Core.Tests.Architecture;

/// <summary>
/// The directions between Core's namespaces, read from the built assembly's metadata (<see cref="CoreReferences"/>): a
/// namespace of a rule, with its children, references no type of the namespaces the rule puts above it, nor of their children.
/// </summary>
[TestClass]
public sealed class NamespaceDirectionTests
{
    private const string RecordsBelow = "the record's contract lies below install, the games service, the library, graphics, routes and components";
    private const string AreasBelowInstall = "the library, graphics and routes lie below install and the games service";

    // Each rule: the namespaces it holds, and the namespaces they reference none of; each with its children.
    private static readonly Dictionary<string, (string[] From, string[] Above)> _rules = new(StringComparer.Ordinal)
    {
        [RecordsBelow] = (["Records"], ["Install", "Games", "Library", "Graphics", "Routes", "Components"]),
        [AreasBelowInstall] = (["Library", "Graphics", "Routes"], ["Install", "Games"]),
    };

    private static readonly Lazy<IReadOnlyList<(string From, string To)>> _references = new(CoreReferences.Read);

    [TestMethod]
    [DataRow(RecordsBelow)]
    [DataRow(AreasBelowInstall)]
    public void A_namespace_references_no_type_its_rule_puts_above_it(string rule)
    {
        (string[] from, string[] above) = _rules[rule];
        foreach (string held in from)
        {
            Assert.IsTrue(_references.Value.Any(reference => IsIn(reference.From, held)), $"{CoreReferences.Root}.{held} references nothing: the rule would read nothing");
        }

        string[] violations =
        [
            .. _references.Value
                .Where(reference => from.Any(held => IsIn(reference.From, held)) && above.Any(space => IsIn(reference.To, space)))
                .Select(reference => $"{reference.From} references {reference.To}")
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        Assert.IsEmpty(violations, $"Rule \"{rule}\" is broken:\n{string.Join('\n', violations)}");
    }

    // Whether the type named fullName lies in Root.relative or below it.
    private static bool IsIn(string fullName, string relative)
    {
        string space = CoreReferences.NamespaceOf(fullName);
        string named = $"{CoreReferences.Root}.{relative}";
        return space == named || space.StartsWith(named + ".", StringComparison.Ordinal);
    }
}

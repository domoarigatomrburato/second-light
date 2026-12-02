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

    // Each rule: the namespaces it holds, and the namespaces they reference none of, each with its children; and the types above
    // still referenced while the work that removes them is pending, each of which must still be referenced.
    private static readonly Dictionary<string, (string[] From, string[] Above, string[] Pending)> _rules = new(StringComparer.Ordinal)
    {
        // Pending: the record's replay (route, choices, the game's API and kind), still typed in the contract and read through
        // install's JSON context, until install takes its typed reading and the reader reads it leniently (M5 c1's replay).
        [RecordsBelow] = (
            ["Records"],
            ["Install", "Games", "Library", "Graphics", "Routes", "Components"],
            [
                "SecondLight.Core.Graphics.GraphicsApi",
                "SecondLight.Core.Install.InstallJsonContext",
                "SecondLight.Core.Library.Stores.GameSource",
                "SecondLight.Core.Routes.RouteId",
                "SecondLight.Core.Routes.RouteSettings",
            ]),
        [AreasBelowInstall] = (["Library", "Graphics", "Routes"], ["Install", "Games"], []),
    };

    private static readonly Lazy<IReadOnlyList<(string From, string To)>> _references = new(CoreReferences.Read);

    [TestMethod]
    [DataRow(RecordsBelow)]
    [DataRow(AreasBelowInstall)]
    public void A_namespace_references_no_type_its_rule_puts_above_it(string rule)
    {
        (string[] from, string[] above, string[] pending) = _rules[rule];
        foreach (string held in from)
        {
            Assert.IsTrue(_references.Value.Any(reference => IsIn(reference.From, held)), $"{CoreReferences.Root}.{held} references nothing: the rule would read nothing");
        }

        (string From, string To)[] crossing = Crossing(from, above);
        string[] violations = Named(crossing.Where(reference => !pending.Contains(reference.To, StringComparer.Ordinal)));

        Assert.IsEmpty(violations, $"Rule \"{rule}\" is broken:\n{string.Join('\n', violations)}");
        string[] done = [.. pending.Where(type => !crossing.Any(reference => reference.To == type))];
        Assert.IsEmpty(done, $"Rule \"{rule}\" no longer references these: take them off its pending list:\n{string.Join('\n', done)}");
    }

    // Every reference from a type of from to a type of above.
    private static (string From, string To)[] Crossing(string[] from, string[] above) =>
        [.. _references.Value.Where(reference => from.Any(held => IsIn(reference.From, held)) && above.Any(space => IsIn(reference.To, space)))];

    // Each reference as a line naming both types, once, sorted.
    private static string[] Named(IEnumerable<(string From, string To)> references) =>
        [.. references.Select(reference => $"{reference.From} references {reference.To}").Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    // Whether the type named fullName lies in Root.relative or below it.
    private static bool IsIn(string fullName, string relative)
    {
        string space = CoreReferences.NamespaceOf(fullName);
        string named = $"{CoreReferences.Root}.{relative}";
        return space == named || space.StartsWith(named + ".", StringComparison.Ordinal);
    }
}

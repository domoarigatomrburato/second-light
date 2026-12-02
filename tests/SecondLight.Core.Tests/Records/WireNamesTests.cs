using System.Text.Json;
using System.Text.Json.Serialization;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.Storage;

namespace SecondLight.Core.Tests.Records;

/// <summary>
/// Every enum value a format-1 record holds keeps its wire name forever (install.md, "Format 1 is frozen"): the names are
/// pinned in <c>Records/Format1/wire-names.txt</c>, a line <c>Type.Member = "wire-name"</c> per value of every enum the
/// record's context and install's context reach (the record's strict part, its replay and the choices), routes by their
/// stable ids. A member may be added, with its line; none is renamed or removed while format 1 is read.
/// </summary>
[TestClass]
public sealed class WireNamesTests
{
    private static readonly JsonSerializerContext[] _contexts = [RecordJsonContext.Default, InstallJsonContext.Default];

    // Each enum the two contexts reach, by name, with the first context reaching it.
    private static readonly Dictionary<string, (Type Type, JsonSerializerContext Context)> _reached = Reached();

    private static IEnumerable<WireName> Pinned =>
        File.ReadAllLines(Path.Join(Format1Case.Root, "wire-names.txt")).Where(line => line.Length > 0).Select(WireName.Parse);

    [TestMethod]
    public void Every_pinned_wire_name_still_writes_and_reads_its_value()
    {
        foreach (WireName pinned in Pinned)
        {
            Assert.IsTrue(_reached.TryGetValue(pinned.Type, out (Type Type, JsonSerializerContext Context) reached), $"{pinned.Type} is no longer in the record");
            Assert.IsTrue(Enum.TryParse(reached.Type, pinned.Member, out object? value), $"{pinned.Type}.{pinned.Member} is no longer a member");
            string json = JsonSerializer.Serialize(value, reached.Context.GetTypeInfo(reached.Type)!);

            Assert.AreEqual(pinned.Json, json, $"{pinned.Type}.{pinned.Member} is written as {json}");
            Assert.AreEqual(value, JsonSerializer.Deserialize(pinned.Json, reached.Context.GetTypeInfo(reached.Type)!), $"{pinned.Json} reads as another {pinned.Type}");
        }
    }

    [TestMethod]
    public void Every_member_of_every_enum_the_record_holds_has_its_wire_name_pinned()
    {
        HashSet<string> pinned = [.. Pinned.Select(line => $"{line.Type}.{line.Member}")];

        string[] missing = [.. _reached.Values.SelectMany(reached => Enum.GetNames(reached.Type).Select(member => $"{reached.Type.Name}.{member}")).Where(name => !pinned.Contains(name))];

        Assert.IsEmpty(missing, "add a line to wire-names.txt for: " + string.Join(", ", missing));
    }

    private static Dictionary<string, (Type, JsonSerializerContext)> Reached()
    {
        Dictionary<string, (Type, JsonSerializerContext)> reached = [];
        foreach (JsonSerializerContext context in _contexts)
        {
            foreach (Type type in JsonContextEnumTests.EnumsReachedBy(context))
            {
                if (reached.TryGetValue(type.Name, out (Type Type, JsonSerializerContext) found))
                {
                    Assert.AreEqual(found.Type, type, $"two enums named {type.Name}");
                    continue;
                }

                reached[type.Name] = (type, context);
            }
        }

        return reached;
    }

    /// <summary>One line of the file: the enum's name, its member (or members, for flags), and the JSON it is written as.</summary>
    private sealed record WireName(string Type, string Member, string Json)
    {
        public static WireName Parse(string line)
        {
            int dot = line.IndexOf('.', StringComparison.Ordinal);
            int equals = line.IndexOf(" = ", StringComparison.Ordinal);
            return new(line[..dot], line[(dot + 1)..equals], line[(equals + 3)..]);
        }
    }
}

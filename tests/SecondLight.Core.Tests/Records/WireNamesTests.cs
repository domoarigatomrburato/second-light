using System.Text.Json;
using System.Text.Json.Serialization;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Records;

/// <summary>
/// Every enum value a format-1 record holds keeps its wire name forever (install.md, "Format 1 is frozen"): the names are
/// pinned in <c>Records/Format1/wire-names.txt</c>, a line <c>Type.Member = "wire-name"</c> per value of every enum the record
/// reaches, its strict part through the record's context and its replay (the route by its stable id, the choices, the game's
/// bitness, API and kind) through install's. A member may be added, with its line; none is renamed or removed while format 1
/// is read.
/// </summary>
[TestClass]
public sealed class WireNamesTests
{
    // The replay's parts, each a root of the enums the replay holds.
    private static readonly Type[] _replayRoots = [typeof(RouteId), typeof(RouteSettings), typeof(Bitness), typeof(GraphicsApi), typeof(GameSource)];

    private static IEnumerable<WireName> Pinned =>
        File.ReadAllLines(Path.Join(Format1Case.Root, "wire-names.txt")).Where(line => line.Length > 0).Select(WireName.Parse);

    [TestMethod]
    public void Every_pinned_wire_name_still_writes_and_reads_its_value()
    {
        Dictionary<string, (Type Type, JsonSerializerContext Context)> reached = Reached();
        foreach (WireName pinned in Pinned)
        {
            Assert.IsTrue(reached.TryGetValue(pinned.Type, out (Type Type, JsonSerializerContext Context) enumType), $"{pinned.Type} is no longer in the record");
            Assert.IsTrue(Enum.TryParse(enumType.Type, pinned.Member, out object? value), $"{pinned.Type}.{pinned.Member} is no longer a member");
            string json = JsonSerializer.Serialize(value, enumType.Context.GetTypeInfo(enumType.Type)!);

            Assert.AreEqual(pinned.Json, json, $"{pinned.Type}.{pinned.Member} is written as {json}");
            Assert.AreEqual(value, JsonSerializer.Deserialize(pinned.Json, enumType.Context.GetTypeInfo(enumType.Type)!), $"{pinned.Json} reads as another {pinned.Type}");
        }
    }

    [TestMethod]
    public void Every_member_of_every_enum_the_record_holds_has_its_wire_name_pinned()
    {
        HashSet<string> pinned = [.. Pinned.Select(line => $"{line.Type}.{line.Member}")];

        string[] missing = [.. Reached().Values.SelectMany(reached => Enum.GetNames(reached.Type).Select(member => $"{reached.Type.Name}.{member}")).Where(name => !pinned.Contains(name))];

        Assert.IsEmpty(missing, "add a line to wire-names.txt for: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void The_replay_roots_are_every_part_of_the_replay()
    {
        Type[] parts = [.. typeof(InstallReplay).GetConstructors().Single().GetParameters().Select(parameter => parameter.ParameterType)];

        CollectionAssert.AreEqual(parts, _replayRoots, "a new part of the replay needs its enums pinned: add it to the roots");
    }

    // Each enum a record holds, by name, with the context that writes it: the strict part's, then the replay's.
    private static Dictionary<string, (Type Type, JsonSerializerContext Context)> Reached()
    {
        (JsonSerializerContext Context, Type[] Roots)[] parts =
        [
            (RecordJsonContext.Default, [typeof(InstallRecord)]),
            (InstallJsonContext.Default, _replayRoots),
        ];
        Dictionary<string, (Type, JsonSerializerContext)> reached = [];
        foreach ((JsonSerializerContext context, Type[] roots) in parts)
        {
            foreach (Type type in JsonReach.EnumsReachedBy(context, roots))
            {
                Assert.IsTrue(reached.TryAdd(type.Name, (type, context)), $"two contexts, or two enums, for {type.Name}");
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

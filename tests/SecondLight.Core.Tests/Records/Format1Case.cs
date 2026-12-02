using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Records;

/// <summary>
/// One checked-in format-1 record (install.md, "Format 1 is frozen"): a folder under <c>Records/Format1</c> holding
/// <list type="bullet">
/// <item><c>second-light.json</c>, the record as the tool wrote it, byte for byte, in the install folder its <c>installFolder</c> names;</item>
/// <item><c>files/</c>, the game folder before the uninstall, backups and held files under the names the record gives them;</item>
/// <item><c>layers/</c>, when there is one, the layer folder (<c>%LOCALAPPDATA%\second-light\reshade-vulkan</c>) before it;</item>
/// <item><c>elsewhere/</c>, when there is one, a folder outside both, which a foreign layer or a link reaches;</item>
/// <item><c>links.txt</c>, when there is one, a line <c>Link -&gt; &lt;elsewhere&gt;</c> per folder link planted in the game folder;</item>
/// <item><c>registry.txt</c>, when there is one, the current user's registry before, a line <c>key | name | dword 0</c> or <c>key | name | string text</c> per value;</item>
/// <item><c>expected.txt</c>, what reading it gives and what uninstalling (or, for an open install, recovering) it does, in <see cref="CaseText"/>'s form.</item>
/// </list>
/// Paths are relative to the game folder with <c>/</c> separators. The full paths a record holds by design (a registration's
/// manifest, a graphics preference's program) are written with a token for the folder they start in, and the rest with
/// <c>/</c>: <c>&lt;game&gt;</c> for the game folder, <c>&lt;layers&gt;</c> for the layer folder, <c>&lt;elsewhere&gt;</c> for the
/// folder outside both. Planting puts the bed's real, fully qualified folders in their place (JSON-escaped in the record);
/// what the run leaves is read with them put back to tokens, so a case runs alike on every host.
/// </summary>
internal sealed class Format1Case
{
    /// <summary>The game folder's token.</summary>
    public const string GameToken = "<game>";

    /// <summary>The layer folder's token.</summary>
    public const string LayersToken = "<layers>";

    /// <summary>The token of the folder outside the game folder and the layer folder.</summary>
    public const string ElsewhereToken = "<elsewhere>";

    private Format1Case(string name, string folder)
    {
        Name = name;
        Folder = folder;
    }

    /// <summary>The folder holding every case, in the test output.</summary>
    public static string Root => Path.Join(AppContext.BaseDirectory, "Records", "Format1");

    /// <summary>The case's folder name: what it shows.</summary>
    public string Name { get; }

    /// <summary>The case's folder.</summary>
    public string Folder { get; }

    /// <summary>The record file's text, as checked in.</summary>
    public string RecordText => File.ReadAllText(Path.Join(Folder, RecordNames.InstallRecord));

    /// <summary>The install folder the record names, relative to the game folder.</summary>
    public string InstallFolder => JsonNode.Parse(RecordText)!["installFolder"]!.GetValue<string>();

    /// <summary>The expected text, line endings normalised.</summary>
    public string ExpectedText => File.ReadAllText(Path.Join(Folder, "expected.txt")).ReplaceLineEndings("\n");

    /// <summary>Every case, one data row each, by folder name.</summary>
    public static IEnumerable<object[]> All() =>
        Directory.GetDirectories(Root).Select(Path.GetFileName).Order(StringComparer.Ordinal).Select(name => new object[] { name! });

    /// <summary>The case named <paramref name="name"/>.</summary>
    public static Format1Case Named(string name) => new(name, Path.Join(Root, name));

    /// <summary>A bed holding the case as it stands before the run: its files, links, layer folder, folder elsewhere, registry and record.</summary>
    public Format1Bed Plant()
    {
        Format1Bed bed = new(InstallFolder);
        CopyFiles(Path.Join(Folder, "files"), bed.Transaction.Tree.Root);
        CopyFiles(Path.Join(Folder, "layers"), bed.LayerFolder);
        CopyFiles(Path.Join(Folder, "elsewhere"), bed.Elsewhere.Root);
        foreach (string line in Lines("links.txt"))
        {
            string[] parts = line.Split(" -> ");
            _ = Directory.CreateSymbolicLink(bed.Transaction.Tree.PathOf(parts[0]), bed.Planted(parts[1]));
        }

        foreach (string line in Lines("registry.txt"))
        {
            (string key, string name, object value) = CaseText.RegistryValue(line);
            _ = bed.Transaction.User().Set(key, bed.Planted(name), value is string text ? bed.Planted(text) : value);
        }

        bed.PlantRecord(RecordText);
        return bed;
    }

    private string[] Lines(string file)
    {
        string path = Path.Join(Folder, file);
        return File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries) : [];
    }

    private static void CopyFiles(string from, string to)
    {
        if (!Directory.Exists(from))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(from, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
        {
            TestFiles.Plant(Path.Join(to, Path.GetRelativePath(from, file)), File.ReadAllBytes(file));
        }
    }
}

/// <summary>A case planted: a transaction bed with its shared places, and a folder elsewhere.</summary>
internal sealed class Format1Bed : IDisposable
{
    public Format1Bed(string installFolder)
    {
        Transaction = new TransactionBed { InstallFolder = installFolder }.WithSharedPlaces();
        _ = Directory.CreateDirectory(LayerFolder);
    }

    public TransactionBed Transaction { get; }

    /// <summary>The folder outside the game folder and the layer folder.</summary>
    public GameTree Elsewhere { get; } = new("Elsewhere");

    public string LayerFolder => Transaction.LayerFolder();

    /// <summary>The record file, full.</summary>
    public string RecordPath => InstallRecords.PathOf(Transaction.Tree.PathOf(Transaction.InstallFolder));

    // The tokens and the bed's folders, the longest folder first, so a folder inside another is put back as its own token.
    private (string Token, string Folder)[] Places =>
    [
        .. new[] { (Format1Case.GameToken, Transaction.Tree.Root), (Format1Case.LayersToken, LayerFolder), (Format1Case.ElsewhereToken, Elsewhere.Root) }
            .OrderByDescending(place => place.Item2.Length),
    ];

    /// <summary><paramref name="text"/> with each token replaced by the bed's folder.</summary>
    public string Planted(string text) => Places.Aggregate(text, (done, place) => done.Replace(place.Token, place.Folder, StringComparison.Ordinal));

    /// <summary><paramref name="text"/> with each of the bed's folders put back as its token.</summary>
    public string Tokened(string text) => Places.Aggregate(text, (done, place) => done.Replace(place.Folder, place.Token, StringComparison.Ordinal));

    /// <summary>Writes the record's text with each token replaced by the bed's folder, JSON-escaped as the writer escapes it.</summary>
    public void PlantRecord(string text) =>
        TestFiles.Plant(RecordPath, Places.Aggregate(text, (done, place) => done.Replace(place.Token, Escaped(place.Folder), StringComparison.Ordinal)));

    /// <summary>The record file's text with each of the bed's folders, JSON-escaped, put back as its token.</summary>
    public string RecordOnDisk() =>
        Places.Aggregate(File.ReadAllText(RecordPath), (done, place) => done.Replace(Escaped(place.Folder), place.Token, StringComparison.Ordinal));

    public void Dispose()
    {
        Transaction.Dispose();
        Elsewhere.Dispose();
    }

    private static string Escaped(string folder) => JsonEncodedText.Encode(folder).ToString();
}

/// <summary>
/// The text a case expects, and the writer of what a run actually gives, in one form: a line per fact, a person can read and
/// a diff can show. Two parts, the read and the run:
/// <code>
/// reads: installed                       the reader's answer
/// entry: written dxgi.dll                each entry read, its state and path
/// replay: optiscaler                     the replay known, by its route; or "replay unknown: " and the parts that do not read
/// run: uninstall                         or "run: recovery", for an open install
/// outcome: finished, removed 3, left 0, complete
/// message: Removed 3 items.
/// line: removed: dxgi.dll                each line of the report
/// record: none                           or "record: removing", with "record entry: stuck nvngx.dll" lines
/// folder: reshade-shaders                each folder left in the game folder
/// file: Game.exe 9f86...                 each file left in the game folder (but the record), with its SHA-256
/// link: Link                             each link left in the game folder
/// layer file: ReShade64.json 9f86...     each file left in the layer folder
/// elsewhere file: a.dll 9f86...          each file left in the folder elsewhere
/// registry: key | name | dword 0         each value left in the current user's registry
/// </code>
/// <see cref="CaseReads"/> and <see cref="CaseRuns"/> write the two parts of what a bed actually gives.
/// </summary>
internal static class CaseText
{
    private const string RunPrefix = "run: ";

    private const string RegistryPrefix = "registry: ";

    /// <summary>The run line of an uninstall, or of the recovery of an open install.</summary>
    public static string RunLine(bool recovery) => RunPrefix + (recovery ? "recovery" : "uninstall") + "\n";

    /// <summary>The read part of <paramref name="text"/>: every line before the run.</summary>
    public static string ReadPart(string text) => text[..RunStart(text)];

    /// <summary>The run part of <paramref name="text"/>: from its <c>run:</c> line on.</summary>
    public static string RunPart(string text) => text[RunStart(text)..];

    /// <summary>Whether <paramref name="text"/> runs the recovery of an open install rather than an uninstall.</summary>
    public static bool IsRecovery(string text) => RunPart(text).StartsWith(RunLine(recovery: true), StringComparison.Ordinal);

    /// <summary>A registry line: its key, its value's name, and its value (an int for a DWORD, a string for a string).</summary>
    public static (string Key, string Name, object Value) RegistryValue(string line)
    {
        string[] parts = line[RegistryPrefix.Length..].Split(" | ");
        string[] value = parts[2].Split(' ', 2);
        return (parts[0], parts[1], value[0] == "dword" ? int.Parse(value[1], CultureInfo.InvariantCulture) : value[1]);
    }

    /// <summary>The registry line of a value.</summary>
    public static string RegistryLine(string key, string name, object? value) =>
        RegistryPrefix + key + " | " + name + " | " + (value is int dword ? "dword " + dword.ToString(CultureInfo.InvariantCulture) : "string " + value) + "\n";

    /// <summary>A line per item of <paramref name="items"/>, after <paramref name="label"/>.</summary>
    public static string Lines(string label, IEnumerable<string> items) => string.Concat(items.Select(item => label + ": " + item + "\n"));

    /// <summary>The wire name of a value the record holds.</summary>
    public static string Wire<T>(T value)
        where T : struct, Enum => JsonSerializer.Serialize(value, (JsonTypeInfo<T>)RecordJsonContext.Default.GetTypeInfo(typeof(T))!).Trim('"');

    /// <summary>The reader's answer, as the expected text names it.</summary>
    public static string Lower(InstallState state) => JsonNamingPolicy.KebabCaseLower.ConvertName(state.ToString());

    private static int RunStart(string text) =>
        text.StartsWith(RunPrefix, StringComparison.Ordinal) ? 0
        : text.IndexOf("\n" + RunPrefix, StringComparison.Ordinal) is var at and >= 0 ? at + 1
        : throw new AssertFailedException("the expected text has no run line");
}

/// <summary>The read part of what a bed gives, in <see cref="CaseText"/>'s form.</summary>
internal static class CaseReads
{
    /// <summary>What the reader gives for the record planted in <paramref name="bed"/>.</summary>
    public static async Task<string> ReadAsync(Format1Bed bed, CancellationToken cancellationToken)
    {
        RecordedInstall found = await bed.Transaction.FindAsync(cancellationToken) ?? throw new AssertFailedException("no record found");
        string answer = "reads: " + CaseText.Lower(found.State) + (found.Problem is { } problem ? " " + problem : "") + "\n";
        return bed.Tokened(answer + (found.Record is { } record ? Entries(record) + Replay(record) : ""));
    }

    private static string Entries(InstallRecord record) => CaseText.Lines("entry", record.Entries.Select(entry => CaseText.Wire(entry.State) + " " + entry.Path));

    private static string Replay(InstallRecord record)
    {
        ReplayRead replay = InstallReplay.Read(record);
        return replay.Known is { } known ? "replay: " + known.Route.Id() + "\n" : "replay unknown: " + Parts(replay.Unknown!) + "\n";
    }

    // Each part of the reason without the parser's own words in brackets, which name types and positions and are no part of the format.
    private static string Parts(string reason) => string.Join("; ", reason.Split("; ").Select(part => part.Split(" (")[0]));
}

/// <summary>The run part of what a bed gives, in <see cref="CaseText"/>'s form.</summary>
internal static class CaseRuns
{
    /// <summary>The keys a run may leave values under.</summary>
    private static readonly string[] _keys = [SharedBeds.VulkanKey, SharedBeds.OpenXrKey, SharedBeds.PreferenceKey];

    /// <summary>Runs the uninstall, or the recovery when <paramref name="recovery"/>, on <paramref name="bed"/>, and writes what it gives and leaves.</summary>
    public static async Task<string> RunAsync(Format1Bed bed, bool recovery, CancellationToken cancellationToken)
    {
        string outcome = recovery
            ? Outcome(await bed.Transaction.RecoverAsync(cancellationToken))
            : Outcome(await bed.Transaction.UninstallAsync(cancellationToken));
        return bed.Tokened(
            CaseText.RunLine(recovery)
            + outcome
            + await RecordLeftAsync(bed, cancellationToken)
            + CaseTrees.GameFolder(bed.Transaction.Tree.Root, bed.RecordPath)
            + CaseText.Lines("layer file", CaseTrees.Files(bed.LayerFolder))
            + CaseText.Lines("elsewhere file", CaseTrees.Files(bed.Elsewhere.Root))
            + Registry(bed));
    }

    // Every value under the keys a run may leave values in, its folders put back as tokens, sorted.
    private static string Registry(Format1Bed bed)
    {
        FakeUserRegistry user = bed.Transaction.User();
        return string.Concat(_keys
            .SelectMany(key => user.ValueNames(key).Select(name => bed.Tokened(CaseText.RegistryLine(key, name, user.Value(key, name)))))
            .Order(StringComparer.Ordinal));
    }

    private static string Outcome(UninstallOutcome outcome) => outcome switch
    {
        UninstallFinished finished => "outcome: finished, removed " + finished.Removed + ", left " + finished.Left
            + (finished.Complete ? ", complete" : "") + (finished.OutsideKept ? ", outside kept" : "") + (finished.Recovered ? ", recovered" : "") + "\n"
            + "message: " + finished.Message + "\n"
            + CaseText.Lines("line", finished.Lines),
        UninstallFailed failed => "outcome: failed, " + failed.Note.Kind + ", " + failed.Note.Outcome + "\n",
        UninstallRefused refused => "outcome: refused, " + refused.Reason + "\n",
        _ => "outcome: " + outcome + "\n",
    };

    private static string Outcome(InstallOutcome? outcome) => outcome switch
    {
        null => "outcome: finished\n",
        InstallFailed failed => "outcome: failed, " + failed.Note.Kind + ", " + failed.Note.Outcome + "\n",
        InstallRefused refused => "outcome: refused, " + refused.Reason + "\n",
        _ => "outcome: " + outcome + "\n",
    };

    private static async Task<string> RecordLeftAsync(Format1Bed bed, CancellationToken cancellationToken) =>
        await bed.Transaction.FindAsync(cancellationToken) switch
        {
            null => "record: none\n",
            { Record: { } record } => "record: " + CaseText.Wire(record.State) + (record.RollingBack ? ", rolling back" : "") + "\n"
                + CaseText.Lines("record entry", record.Entries.Select(entry => CaseText.Wire(entry.State) + " " + entry.Path)),
            { } found => "record: " + CaseText.Lower(found.State) + " " + found.Problem + "\n",
        };
}

/// <summary>The folders, files (with their SHA-256) and links a run leaves, by relative <c>/</c> separated path, a link never followed.</summary>
internal static class CaseTrees
{
    /// <summary>The game folder's folders, files and links, but the record at <paramref name="record"/>, in <see cref="CaseText"/>'s form.</summary>
    public static string GameFolder(string root, string record)
    {
        List<string> folders = [];
        List<string> files = [];
        List<string> links = [];
        Walk(root, root, new(folders, files, links), record);
        return CaseText.Lines("folder", folders.Order(StringComparer.Ordinal))
            + CaseText.Lines("file", files.Order(StringComparer.Ordinal))
            + CaseText.Lines("link", links.Order(StringComparer.Ordinal));
    }

    /// <summary>The files below <paramref name="root"/>, each as its path and SHA-256, sorted; none when it is not there.</summary>
    public static IEnumerable<string> Files(string root)
    {
        List<string> files = [];
        if (Directory.Exists(root))
        {
            Walk(root, root, new([], files, []), skip: null);
        }

        return files.Order(StringComparer.Ordinal);
    }

    private static void Walk(string root, string folder, Found found, string? skip)
    {
        foreach (FileSystemInfo entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 }))
        {
            string relative = Path.GetRelativePath(root, entry.FullName).Replace('\\', '/');
            if (entry.LinkTarget is not null)
            {
                found.Links.Add(relative);
            }
            else if (entry is DirectoryInfo)
            {
                found.Folders.Add(relative);
                Walk(root, entry.FullName, found, skip);
            }
            else if (!string.Equals(entry.FullName, skip, StringComparison.Ordinal))
            {
                found.Files.Add(relative + " " + Sha256(entry.FullName));
            }
        }
    }

    private static string Sha256(string path)
    {
        using FileStream content = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(content));
    }

    private sealed record Found(List<string> Folders, List<string> Files, List<string> Links);
}

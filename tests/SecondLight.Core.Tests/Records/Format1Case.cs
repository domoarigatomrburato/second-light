using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.Net;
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
/// manifest, a graphics preference's program) are written as a token for the folder they start in and a <c>/</c> separated
/// tail: <c>&lt;game&gt;</c> for the game folder, <c>&lt;layers&gt;</c> for the layer folder, <c>&lt;elsewhere&gt;</c> for the
/// folder outside both. <see cref="TokenMap"/> plants them as the bed's real, fully qualified paths, and reads them back.
/// </summary>
internal sealed class Format1Case
{
    private Format1Case(string folder)
    {
        Folder = folder;
        RecordText = File.ReadAllText(Path.Join(folder, RecordNames.InstallRecord));
        InstallFolder = JsonNode.Parse(RecordText)!["installFolder"]!.GetValue<string>();
    }

    /// <summary>The folder holding every case, in the test output.</summary>
    public static string Root => Path.Join(AppContext.BaseDirectory, "Records", "Format1");

    /// <summary>The case's folder.</summary>
    public string Folder { get; }

    /// <summary>The record file's text, as checked in.</summary>
    public string RecordText { get; }

    /// <summary>The install folder the record names, relative to the game folder.</summary>
    public string InstallFolder { get; }

    /// <summary>The expected text, line endings normalised.</summary>
    public string ExpectedText => File.ReadAllText(Path.Join(Folder, "expected.txt")).ReplaceLineEndings("\n");

    /// <summary>Every case, one data row each, by folder name.</summary>
    public static IEnumerable<object[]> All() =>
        Directory.GetDirectories(Root).Select(Path.GetFileName).Order(StringComparer.Ordinal).Select(name => new object[] { name! });

    /// <summary>The case named <paramref name="name"/>.</summary>
    public static Format1Case Named(string name) => new(Path.Join(Root, name));

    /// <summary>A bed holding the case's record and its links, and nothing else: what reading and saving it need.</summary>
    public Format1Bed PlantRecord()
    {
        Format1Bed bed = new(InstallFolder);
        bed.PlantRecord(RecordText);
        foreach (string line in Lines("links.txt"))
        {
            string[] parts = line.Split(" -> ");
            _ = Directory.CreateSymbolicLink(bed.Transaction.Tree.PathOf(parts[0]), bed.Tokens.Planted(parts[1]));
        }

        return bed;
    }

    /// <summary>
    /// A bed holding the case as it stands before the run: its record, links, game files, layer folder, folder elsewhere and
    /// registry. A game file holding exactly the bytes of an original the record names carries that original's read-only bit
    /// and modified time; every other one was last modified at <see cref="CaseTrees.Planted"/>.
    /// </summary>
    public Format1Bed Plant()
    {
        Format1Bed bed = PlantRecord();
        CaseOriginals.Plant(Path.Join(Folder, "files"), RecordText, bed.Transaction.Tree);
        CopyTree("layers", bed.LayerFolder);
        CopyTree("elsewhere", bed.Elsewhere.Root);
        foreach (string line in Lines("registry.txt"))
        {
            (string key, string name, object value) = CaseText.RegistryValue(line);
            _ = bed.Transaction.User().Set(key, bed.Tokens.Planted(name), value is string text ? bed.Tokens.Planted(text) : value);
        }

        return bed;
    }

    private string[] Lines(string file)
    {
        string path = Path.Join(Folder, file);
        return File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries) : [];
    }

    private void CopyTree(string part, string to)
    {
        string from = Path.Join(Folder, part);
        if (Directory.Exists(from))
        {
            TestFiles.CopyTree(from, to);
        }
    }
}

/// <summary>The game files of a case, planted with the facts the record keeps of the originals among them.</summary>
internal static class CaseOriginals
{
    /// <summary>
    /// Plants the game files of <paramref name="from"/> in <paramref name="tree"/>: one holding exactly the bytes of an original
    /// <paramref name="recordText"/> names with its read-only bit and modified time, every other one modified at <see cref="CaseTrees.Planted"/>.
    /// </summary>
    public static void Plant(string from, string recordText, GameTree tree)
    {
        Dictionary<string, (bool ReadOnly, DateTimeOffset Modified)> originals = [];
        Originals(JsonNode.Parse(recordText), originals);
        foreach (string file in Directory.EnumerateFiles(from, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
        {
            byte[] content = File.ReadAllBytes(file);
            (bool readOnly, DateTimeOffset modified) = originals.GetValueOrDefault(CacheFixtures.DigestOf(content), (false, CaseTrees.Planted));
            _ = tree.Plant(TreeFile.Bytes(Path.GetRelativePath(from, file), content) with { ReadOnly = readOnly, Modified = modified });
        }
    }

    // Every original the record names, its own and its earlier install's, by its bytes' SHA-256: whether read-only, and when modified.
    private static void Originals(JsonNode? node, Dictionary<string, (bool ReadOnly, DateTimeOffset Modified)> found)
    {
        if (node is JsonObject original && original["facts"]?["sha256"] is JsonValue sha && original["lastWriteTimeUtc"] is JsonValue time && original["attributes"] is JsonValue attributes)
        {
            found[sha.GetValue<string>()] = (
                attributes.GetValue<string>().Split(", ").Contains("read-only"),
                DateTimeOffset.Parse(time.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));
        }

        foreach (JsonNode? child in node switch { JsonObject json => json.Select(pair => pair.Value), JsonArray array => array, _ => [] })
        {
            Originals(child, found);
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
        Tokens = new(new Dictionary<string, string>
        {
            ["<game>"] = Transaction.Tree.Root,
            ["<layers>"] = LayerFolder,
            ["<elsewhere>"] = Elsewhere.Root,
        });
    }

    public TransactionBed Transaction { get; }

    /// <summary>The folder outside the game folder and the layer folder.</summary>
    public GameTree Elsewhere { get; } = new("Elsewhere");

    public string LayerFolder => Transaction.LayerFolder();

    /// <summary>The tokens and the bed's folders they stand for.</summary>
    public TokenMap Tokens { get; }

    /// <summary>The record file, full.</summary>
    public string RecordPath => InstallRecords.PathOf(Transaction.Tree.PathOf(Transaction.InstallFolder));

    /// <summary>Writes the record's text with each token and its tail planted, JSON-escaped as the writer escapes it.</summary>
    public void PlantRecord(string text) => TestFiles.Plant(RecordPath, Tokens.Planted(text, json: true));

    /// <summary>The record file's text with each of the bed's paths put back as a token and its tail.</summary>
    public string RecordOnDisk() => Tokens.Tokened(File.ReadAllText(RecordPath), json: true);

    public void Dispose()
    {
        Transaction.Dispose();
        Elsewhere.Dispose();
    }
}

/// <summary>
/// The tokens of a case's files and the folders they stand for. A token owns its tail: <c>&lt;game&gt;/a/b</c> is planted as the
/// game folder joined with <c>a</c> and <c>b</c>, and a folder followed by a tail of either slash is read back as its token and
/// the tail with <c>/</c>. In a record's JSON, the folder and its tail are JSON-escaped as the writer escapes them. A tail's
/// parts hold no slash, quote, bar or white space.
/// </summary>
/// <param name="folders">Each token's folder, fully qualified.</param>
internal sealed class TokenMap(Dictionary<string, string> folders)
{
    private const string Part = @"[^""\\/|\s]+";

    private readonly Dictionary<string, string> _folders = folders;
    private readonly Regex _tokens = new("(?<token>" + string.Join('|', folders.Keys.Select(Regex.Escape)) + ")(?<tail>(?:/" + Part + ")*)", RegexOptions.CultureInvariant);

    /// <summary><paramref name="text"/> with each token and its tail as the full path it stands for, JSON-escaped when <paramref name="json"/>.</summary>
    public string Planted(string text, bool json = false) => _tokens.Replace(text, found =>
    {
        string path = Path.Join([_folders[found.Groups["token"].Value], .. found.Groups["tail"].Value.Split('/', StringSplitOptions.RemoveEmptyEntries)]);
        return json ? Escaped(path) : path;
    });

    /// <summary><paramref name="text"/> with each folder and its tail, JSON-escaped when <paramref name="json"/>, put back as its token and the tail with <c>/</c>.</summary>
    public string Tokened(string text, bool json = false)
    {
        var tokens = _folders.ToDictionary(pair => json ? Escaped(pair.Value) : pair.Value, pair => pair.Key, StringComparer.Ordinal);
        Regex folders = new(
            "(?<folder>" + string.Join('|', tokens.Keys.Select(Regex.Escape)) + @")(?<tail>(?:(?:\\\\|\\|/)" + Part + ")*)",
            RegexOptions.CultureInvariant);
        return folders.Replace(text, found =>
            tokens[found.Groups["folder"].Value] + found.Groups["tail"].Value.Replace(@"\\", "/", StringComparison.Ordinal).Replace('\\', '/'));
    }

    private static string Escaped(string path) => JsonEncodedText.Encode(path).ToString();
}

/// <summary>
/// The text a case expects, and the writer of what a run actually gives, in one form: a line per fact, a person can read and
/// a diff can show. It freezes behaviour, not wording. Two parts, the read and the run:
/// <code>
/// reads: installed                       the reader's answer
/// entry: written dxgi.dll                each entry read, its state and path
/// entry: written nvngx_dlss.dll (dlss-update)
///                                        and its layer, by its wire name, when it is not the DLSS 5 install's
/// replay: optiscaler                     the replay read: its route, by its stable id; "replay: none" for no DLSS 5 install
/// replay bitness: bits64                 the game's bitness, API and kind, as install's context writes them
/// choice: reShadeLoadsAs = "d3d12"       each choice that is not null, as install's context writes it
/// replay unknown: route, choices         instead, when the replay does not read: which of route, choices, bitness, API, kind do not
/// run: uninstall                         or "run: recovery", for an open install
/// outcome: finished, removed 3, left 0, complete
///                                        the outcome's kind and counts, and what marks it: complete, outside kept,
///                                        without record, recovered, a refusal's reason and problem, a failure's kind and outcome
/// record: none                           or "record: removing", with "record entry: stuck nvngx.dll" lines
/// folder: reshade-shaders                each folder left in the game folder
/// file: Game.exe 9f86... read-only modified 2025-06-07T08:09:10Z
///                                        each file left in the game folder (but the record): its SHA-256, its read-only
///                                        bit, and its modified time, or "modified by the run"
/// link: Link                             each link left in the game folder
/// layer file: ReShade64.json 9f86...     each file left in the layer folder
/// elsewhere file: a.dll 9f86...          each file left in the folder elsewhere
/// registry: key | name | dword 0         each value left in the current user's registry
/// </code>
/// <see cref="CaseReads"/> and <see cref="CaseRuns"/> write the two parts of what a bed actually gives (a class each: one
/// class holding them all would pass the coupling limit).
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

    /// <summary>A line per entry of <paramref name="record"/>, its state and path, and its layer when not the DLSS 5 install's, after <paramref name="label"/>.</summary>
    public static string EntryLines(string label, InstallRecord record) =>
        Lines(label, record.Entries.Select(entry => Wire(entry.State) + " " + entry.Path + (entry.Layer == RecordLayer.Dlss5 ? "" : " (" + Wire(entry.Layer) + ")")));

    /// <summary>The wire name of a value the record holds.</summary>
    public static string Wire<T>(T value)
        where T : struct, Enum => JsonSerializer.Serialize(value, (JsonTypeInfo<T>)RecordJsonContext.Default.GetTypeInfo(typeof(T))!).Trim('"');

    /// <summary>The reader's answer, as the expected text names it.</summary>
    public static string Lower(InstallState state) => JsonNamingPolicy.KebabCaseLower.ConvertName(state.ToString());

    // The read part always comes first.
    private static int RunStart(string text) =>
        text.IndexOf("\n" + RunPrefix, StringComparison.Ordinal) is var at and >= 0 ? at + 1 : throw new AssertFailedException("the expected text has no run line");
}

/// <summary>The read part of what a bed gives, in <see cref="CaseText"/>'s form.</summary>
internal static class CaseReads
{
    // What each part of the replay is called in the reader's reason, and in the expected text.
    private static readonly (string Reason, string Part)[] _parts =
        [("the route", "route"), ("the choices", "choices"), ("the game's bitness", "bitness"), ("the game's API", "API"), ("the game's kind", "kind")];

    /// <summary>What the reader gives for the record planted in <paramref name="bed"/>.</summary>
    public static async Task<string> ReadAsync(Format1Bed bed, CancellationToken cancellationToken)
    {
        RecordedInstall found = await bed.Transaction.FindAsync(cancellationToken) ?? throw new AssertFailedException("no record found");
        string answer = "reads: " + CaseText.Lower(found.State) + (found.Problem is { } problem ? " " + problem : "") + "\n";
        return bed.Tokens.Tokened(answer + (found.Record is { } record ? CaseText.EntryLines("entry", record) + Replay(record) : ""));
    }

    private static string Replay(InstallRecord record)
    {
        ReplayRead replay = InstallReplay.Read(record);
        return replay switch
        {
            { Known: { } known } => Known(known),
            { None: true } => "replay: none\n",
            _ => "replay unknown: " + Unreadable(replay.Unknown!) + "\n",
        };
    }

    // The replay as install's context writes it back: the route, the game's facts, and each choice set.
    private static string Known(InstallReplay replay)
    {
        JsonObject choices = JsonSerializer.SerializeToNode(replay.Choices, InstallJsonContext.Default.RouteSettings)!.AsObject();
        return "replay: " + Value(JsonSerializer.Serialize(replay.Route, InstallJsonContext.Default.RouteId)) + "\n"
            + "replay bitness: " + Value(JsonSerializer.Serialize(replay.Bitness, InstallJsonContext.Default.Bitness)) + "\n"
            + "replay api: " + Value(JsonSerializer.Serialize(replay.Api, InstallJsonContext.Default.GraphicsApi)) + "\n"
            + "replay kind: " + Value(JsonSerializer.Serialize(replay.Kind, InstallJsonContext.Default.GameSource)) + "\n"
            + CaseText.Lines("choice", choices.Where(choice => choice.Value is not null).Select(choice => choice.Key + " = " + choice.Value!.ToJsonString()));
    }

    private static string Value(string json) => json.Trim('"');

    // Which parts the reason names, its brackets (the parser's words: types and positions) left out.
    private static string Unreadable(string reason)
    {
        string[] said = [.. reason.Split("; ").Select(part => part.Split(" (")[0])];
        return string.Join(", ", _parts.Where(part => said.Any(line => line.Contains(part.Reason, StringComparison.Ordinal))).Select(part => part.Part));
    }
}

/// <summary>The run part of what a bed gives, in <see cref="CaseText"/>'s form.</summary>
internal static class CaseRuns
{
    /// <summary>Runs the uninstall, or the recovery when <paramref name="recovery"/>, on <paramref name="bed"/>, and writes what it gives and leaves.</summary>
    public static async Task<string> RunAsync(Format1Bed bed, bool recovery, CancellationToken cancellationToken)
    {
        DateTime started = DateTime.UtcNow;
        string outcome = recovery
            ? Outcome(await bed.Transaction.RecoverAsync(cancellationToken))
            : Outcome(await WholeRecordUninstall.RunAsync(bed.Transaction, cancellationToken));
        return bed.Tokens.Tokened(
            CaseText.RunLine(recovery)
            + outcome
            + await RecordLeftAsync(bed, cancellationToken)
            + CaseTrees.GameFolder(bed.Transaction.Tree.Root, bed.RecordPath, started)
            + CaseText.Lines("layer file", CaseTrees.Files(bed.LayerFolder))
            + CaseText.Lines("elsewhere file", CaseTrees.Files(bed.Elsewhere.Root))
            + Registry(bed));
    }

    // Every value the registry holds, its folders put back as tokens, sorted.
    private static string Registry(Format1Bed bed) =>
        string.Concat(bed.Transaction.User().Values()
            .Select(value => bed.Tokens.Tokened(CaseText.RegistryLine(value.Key, value.Name, value.Value)))
            .Order(StringComparer.Ordinal));

    private static string Outcome(UninstallOutcome outcome) => outcome switch
    {
        UninstallFinished finished => "outcome: finished, removed " + finished.Removed + ", left " + finished.Left
            + (finished.Complete ? ", complete" : "") + (finished.OutsideKept ? ", outside kept" : "") + (finished.WithoutRecord ? ", without record" : "")
            + Recovered(finished.Recovered) + "\n",
        UninstallFailed failed => Failed(failed.Note, failed.Recovered),
        UninstallRefused refused => "outcome: refused, " + refused.Reason + (refused.Problem is { } problem ? ", " + problem : "") + Recovered(refused.Recovered) + "\n",
        _ => "outcome: " + outcome + "\n",
    };

    private static string Outcome(InstallOutcome? outcome) => outcome switch
    {
        null => "outcome: finished\n",
        InstallFailed failed => Failed(failed.Note, failed.Recovered),
        InstallRefused refused => "outcome: refused, " + refused.Reason + (refused.Problem is { } problem ? ", " + problem : "") + Recovered(refused.Recovered) + "\n",
        _ => "outcome: " + outcome + "\n",
    };

    private static string Failed(FailureNote note, bool recovered) => "outcome: failed, " + note.Kind + ", " + note.Outcome + Recovered(recovered) + "\n";

    private static string Recovered(bool recovered) => recovered ? ", recovered" : "";

    private static async Task<string> RecordLeftAsync(Format1Bed bed, CancellationToken cancellationToken) =>
        await bed.Transaction.FindAsync(cancellationToken) switch
        {
            null => "record: none\n",
            { Record: { } record } => "record: " + CaseText.Wire(record.State) + (record.RollingBack ? ", rolling back" : "") + "\n"
                + CaseText.EntryLines("record entry", record),
            { } found => "record: " + CaseText.Lower(found.State) + " " + found.Problem + "\n",
        };
}

/// <summary>The folders, files (with their SHA-256) and links a run leaves, by relative <c>/</c> separated path, a link never followed.</summary>
internal static class CaseTrees
{
    /// <summary>When a game file the record names no time for was last modified, as planted.</summary>
    public static DateTimeOffset Planted { get; } = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The game folder's folders, files and links, but the record at <paramref name="record"/>, in <see cref="CaseText"/>'s form;
    /// each file with its read-only bit and its modified time, or "modified by the run" for one modified since <paramref name="started"/>.
    /// </summary>
    public static string GameFolder(string root, string record, DateTime started)
    {
        Found found = new([], [], []);
        Walk(root, root, found, record, file => Facts(file, started));
        return CaseText.Lines("folder", found.Folders.Order(StringComparer.Ordinal))
            + CaseText.Lines("file", found.Files.Order(StringComparer.Ordinal))
            + CaseText.Lines("link", found.Links.Order(StringComparer.Ordinal));
    }

    /// <summary>The files below <paramref name="root"/>, each as its path and SHA-256, sorted; none when it is not there.</summary>
    public static IEnumerable<string> Files(string root)
    {
        Found found = new([], [], []);
        if (Directory.Exists(root))
        {
            Walk(root, root, found, skip: null, _ => "");
        }

        return found.Files.Order(StringComparer.Ordinal);
    }

    private static string Facts(FileInfo file, DateTime started) =>
        (file.Attributes.HasFlag(FileAttributes.ReadOnly) ? " read-only" : "")
        + (file.LastWriteTimeUtc >= started.AddMinutes(-1) ? " modified by the run" : " modified " + file.LastWriteTimeUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

    private static void Walk(string root, string folder, Found found, string? skip, Func<FileInfo, string> facts)
    {
        foreach (FileSystemInfo entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 }))
        {
            string relative = Path.GetRelativePath(root, entry.FullName).Replace('\\', '/');
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                found.Links.Add(relative);
            }
            else if (entry is DirectoryInfo)
            {
                found.Folders.Add(relative);
                Walk(root, entry.FullName, found, skip, facts);
            }
            else if (!string.Equals(entry.FullName, skip, StringComparison.Ordinal))
            {
                found.Files.Add(relative + " " + CacheFixtures.DigestOf(File.ReadAllBytes(entry.FullName)) + facts((FileInfo)entry));
            }
        }
    }

    private sealed record Found(List<string> Folders, List<string> Files, List<string> Links);
}

/// <summary>
/// The uninstall of the whole record, the internal <see cref="Uninstaller"/>: what a format-1 case pins, and what removing the
/// DLSS 5 install runs when it leaves nothing of the record.
/// </summary>
internal static class WholeRecordUninstall
{
    /// <summary>Uninstalls the bed's install folder whole, past the refusals <see cref="LayerTakeBack"/> applies.</summary>
    public static async Task<UninstallOutcome> RunAsync(TransactionBed bed, CancellationToken cancellationToken)
    {
        string gameFolder = bed.Tree.Root;
        string installFolder = bed.Tree.PathOf(bed.InstallFolder);
        RecordedInstall? recorded = await bed.Records().FindAsync(installFolder, cancellationToken);
        if (Uninstaller.RecordRefusal(gameFolder, recorded) is { } refused)
        {
            return refused;
        }

        return RunningGames.Of(bed.Processes, gameFolder, installFolder) is { } running
            ? new UninstallRefused(UninstallRefusal.GameRunning) { Program = running.ImagePath }
            : await new Uninstaller(bed.Parts()).RunAsync(gameFolder, installFolder, "1.0.0-test", recorded, cancellationToken);
    }
}

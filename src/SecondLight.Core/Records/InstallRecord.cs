using System.Text.Json;
using System.Text.Json.Serialization;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Records;

/// <summary>
/// The install record (<c>second-light.json</c> in the install folder): the only thing uninstall
/// trusts about what was done. Every path in it is relative to the game folder, with <c>/</c> separators.
/// </summary>
/// <remarks>
/// Two parts, read to two standards (install.md, "Reading it"). What uninstall needs is typed and read strictly. The replay,
/// what only repeating the install needs (the route, the choices, and the game's bitness, API and kind), is kept as the JSON
/// values found, read as found and written back unchanged: only install's own code reads it into types, so a later build that
/// no longer knows a route or a setting's value still reads the record, and still uninstalls it exactly.
/// </remarks>
/// <param name="FormatVersion">The record's format; this build knows 1, and never edits a newer one.</param>
/// <param name="ToolVersion">The build that wrote it.</param>
/// <param name="State">Where its lifecycle stands.</param>
/// <param name="InstallFolder">
/// The install folder relative to the game folder, <c>""</c> when they are the same folder: the record sits
/// in the install folder, and this is how its reader finds the game folder its paths are relative to.
/// </param>
/// <param name="Game">What the install was made for.</param>
/// <param name="Components">Each component's id and the version installed.</param>
/// <param name="Entries">One per path the install touches.</param>
/// <param name="ConfigEdits">Key-level edits to files the person owns.</param>
/// <param name="Registrations">The shared layer registrations this install relies on or created.</param>
/// <param name="GraphicsPreferences">The values written under the Windows graphics preference key.</param>
/// <param name="CreatedFolders">The folders the install created.</param>
/// <param name="Notes">What the install said, for the report and the diagnosis.</param>
/// <param name="Warnings">The warnings it gave.</param>
/// <param name="Skipped">What it skipped.</param>
public sealed record InstallRecord(
    [property: JsonPropertyName(InstallRecord.VersionKey), JsonPropertyOrder(InstallRecord.Header)] int FormatVersion,
    [property: JsonPropertyOrder(InstallRecord.Header)] string ToolVersion,
    [property: JsonPropertyOrder(InstallRecord.Header)] RecordState State,
    [property: JsonPropertyOrder(InstallRecord.Header)] string InstallFolder,
    [property: JsonPropertyOrder(InstallRecord.Header)] RecordedGame Game,
    IReadOnlyDictionary<string, string> Components,
    IReadOnlyList<RecordEntry> Entries,
    IReadOnlyList<ConfigEdit> ConfigEdits,
    IReadOnlyList<LayerRegistration> Registrations,
    IReadOnlyList<GraphicsPreferenceEdit> GraphicsPreferences,
    IReadOnlyList<string> CreatedFolders,
    IReadOnlyList<string> Notes,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Skipped)
{
    /// <summary>The key the format version is stored under.</summary>
    internal const string VersionKey = "version";

    // The keys keep the order format 1 has always had: the header and the replay's route and choices come before the rest.
    private const int Header = -1;

    /// <summary>
    /// The replay's route, as the JSON value found (a route's stable id, <c>"optiscaler"</c>); null when the file holds none.
    /// Only install reads it into a route, and a value it no longer knows makes the replay unknown, not the record unreadable.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(KeptJsonValue))]
    [JsonPropertyOrder(Header)]
    public JsonElement? Route { get; init; }

    /// <summary>
    /// The replay's choices, as the JSON value found: the person's settings the install read, every choice needed to repeat
    /// it; null when the file holds none. Only install reads them into settings.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(KeptJsonValue))]
    [JsonPropertyOrder(Header)]
    public JsonElement? Choices { get; init; }

    /// <summary>
    /// While an install over an earlier one is open (an update, a reinstall, a route switch): that earlier
    /// install's record, whole, which a rollback saves back; null on a fresh install and once committed.
    /// </summary>
    public InstallRecord? Previous { get; init; }

    /// <summary>
    /// On a committed record, until the commit's last save, and on the record of its uninstall: the previous install's
    /// registrations and graphics preferences the new install no longer relies on, still to be released; null when there
    /// are none.
    /// </summary>
    public SharedRelease? Releasing { get; init; }

    /// <summary>
    /// On a <see cref="RecordState.Removing"/> record: whether it is the rollback of a fresh install rather than an uninstall, so
    /// the removal, live or finished after a crash, keeps the person's runtime logs (whoever finishes it: the game never ran with
    /// its files) and, unless a person's uninstall finishes it, the entries outside the game folder. Written only when set: a
    /// record without it is an uninstall's.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RollingBack { get; init; }

    /// <summary>The entries standing for the files at their paths: every one but the held files' and the originals put back.</summary>
    internal IEnumerable<RecordEntry> Placed => Entries.Where(entry => entry.IsPlaced);
}

/// <summary>The game an install was made for.</summary>
/// <param name="Executables">The executable file names in the install folder; two executables in one folder share one record.</param>
public sealed record RecordedGame(IReadOnlyList<string> Executables)
{
    /// <summary>The replay's game architecture, as the JSON value found (<c>"bits64"</c>); null when the file holds none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(KeptJsonValue))]
    public JsonElement? Bitness { get; init; }

    /// <summary>The replay's graphics API installed for, as the JSON value found (<c>"dx12"</c>); null when the file holds none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(KeptJsonValue))]
    public JsonElement? Api { get; init; }

    /// <summary>The replay's game source (a store, an emulator, a folder added by hand), as the JSON value found; null when the file holds none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(KeptJsonValue))]
    public JsonElement? Kind { get; init; }
}

/// <summary>One path the install touches.</summary>
/// <param name="Path">Relative to the game folder, <c>/</c> separated, spelled as on disk; compared ignoring case, either slash.</param>
/// <param name="Class">Whether the file stays as written, or its components rewrite it while running.</param>
/// <param name="State">Where the path stands.</param>
/// <param name="Written">What the tool wrote there, known before the write; null when it writes nothing there (a moved-aside file).</param>
/// <param name="Original">The file the tool found there and did not write; null when there was none.</param>
public sealed record RecordEntry(string Path, EntryClass Class, EntryState State, FileFacts? Written, OriginalFile? Original)
{
    /// <summary>
    /// For a <see cref="EntryState.Restored"/> entry whose original was superseded rather than put back: which
    /// superseded name of the path holds it, counted from 1 (<c>.second-light-superseded</c>, then <c>.2</c> ...).
    /// The name is derived from the path, never stored.
    /// </summary>
    public int? Superseded { get; init; }

    /// <summary>
    /// Which layer owns the entry (install.md, "Layers"): the DLSS 5 install, written as no value at all, so every record
    /// written before layers reads as it always did; or the DLSS update.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public RecordLayer Layer { get; init; }

    /// <summary>Whether the entry stands for the file at its path: neither a held file beside it nor an original put back.</summary>
    internal bool IsPlaced => State is not (EntryState.Held or EntryState.Restored);
}

/// <summary>The layers the tool puts on a game, each owning its entries of the one record.</summary>
public enum RecordLayer
{
    /// <summary>The DLSS 5 install: a route, and every part of the record that is not an entry.</summary>
    Dlss5,

    /// <summary>The DLSS update: a runtime the update replaced with NVIDIA's newest.</summary>
    DlssUpdate,
}

/// <summary>Whether a file the tool placed is expected to stay as written.</summary>
public enum EntryClass
{
    /// <summary>A binary the tool placed; expected to stay as written.</summary>
    Component,

    /// <summary>A file its components rewrite while running (<c>ReShade.ini</c>, <c>OptiScaler.ini</c> ...).</summary>
    Config,
}

/// <summary>Where one path of the install stands.</summary>
public enum EntryState
{
    /// <summary>Named, maybe not yet written.</summary>
    Pending,

    /// <summary>Written.</summary>
    Written,

    /// <summary>The game's own file, moved out of the way under its backup name.</summary>
    MovedAside,

    /// <summary>Its backup could not be put back; the backup stays.</summary>
    RestoreFailed,

    /// <summary>It could not be removed (locked).</summary>
    Stuck,

    /// <summary>
    /// A file of the previous install, renamed beside itself to <c>&lt;path&gt;.second-light-held</c>
    /// until the install commits (then deleted) or rolls back (then renamed back).
    /// </summary>
    Held,

    /// <summary>
    /// A game's original this install renamed from its backup name: back under its path, or, when
    /// <see cref="RecordEntry.Superseded"/> is set, to a superseded name. Dropped from the record at commit;
    /// a rollback renames it back to its backup name.
    /// </summary>
    Restored,
}

/// <summary>A file's content as the record knows it.</summary>
/// <param name="Sha256">The SHA-256 of its bytes, lowercase hex.</param>
/// <param name="Size">Its length in bytes.</param>
public sealed record FileFacts(string Sha256, long Size)
{
    /// <summary>The facts of the file at <paramref name="path"/>; null when no file is there.</summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static async Task<FileFacts?> OfAsync(string path, CancellationToken cancellationToken)
    {
        FileInfo file = new(path);
        return file.Exists ? new(await FileDigest.Sha256Async(path, cancellationToken), file.Length) : null;
    }

    /// <summary>The facts of <paramref name="bytes"/> held in memory.</summary>
    internal static FileFacts Of(ReadOnlySpan<byte> bytes) => new(FileDigest.Sha256(bytes), bytes.Length);

    /// <summary>Whether <paramref name="other"/> is the same content: same size, same hash whatever its case.</summary>
    internal bool Matches(FileFacts? other) => other is not null && Size == other.Size && FileDigest.SameHash(Sha256, other.Sha256);

    /// <summary>Whether the file at <paramref name="path"/> is there with exactly this content.</summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal Task<bool> IsAtAsync(string path, CancellationToken cancellationToken) => FileDigest.HoldsAsync(path, Sha256, Size, cancellationToken);
}

/// <summary>
/// The file the tool found at a path and did not write. Its backup's name is derived from the path
/// and <paramref name="Backup"/>, never stored, so a record cannot point a restore at another file.
/// </summary>
/// <param name="Facts">Its hash and size, taken before the backup.</param>
/// <param name="Attributes">Its attributes; only those a restore sets are kept.</param>
/// <param name="LastWriteTimeUtc">Its modified time.</param>
/// <param name="Backup">Which backup name holds it.</param>
public sealed record OriginalFile(FileFacts Facts, FileAttributes Attributes, DateTime LastWriteTimeUtc, BackupKind Backup)
{
    /// <summary>The attributes a restore sets; any other bit (a cloud file's, say) is not kept.</summary>
    internal const FileAttributes Restored = FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive;

    /// <summary>The attributes a restore puts back (read-only, hidden, system, archive); others are dropped.</summary>
    public FileAttributes Attributes { get; init => field = value & Restored; } = Attributes & Restored;

    /// <summary>The suffix the backup's name adds to the path.</summary>
    internal string Suffix => SuffixOf(Backup);

    /// <summary>The suffix <paramref name="kind"/>'s backup name adds to the path.</summary>
    internal static string SuffixOf(BackupKind kind) => kind == BackupKind.Dlss5Off ? RecordNames.DlssOffSuffix : RecordNames.BackupSuffix;
}

/// <summary>Which name a game's original is kept under, beside it.</summary>
public enum BackupKind
{
    /// <summary><c>&lt;path&gt;.second-light-backup</c>.</summary>
    Backup,

    /// <summary><c>&lt;path&gt;.dlss5-off</c>: the game's <c>d3dcompiler_47.dll</c>, moved aside.</summary>
    Dlss5Off,
}

/// <summary>One key edited in a file the person owns, recorded so only that key is put back.</summary>
/// <remarks>M8's emulator edits widen it to config files outside the game folder; today the file is inside it.</remarks>
/// <param name="File">The file, relative to the game folder, <c>/</c> separated.</param>
/// <param name="Section">The section holding the key; null for a file without sections.</param>
/// <param name="Key">The key.</param>
/// <param name="OriginalLine">The key's line as it was, exactly; null when the key was absent.</param>
/// <param name="SectionAdded">Whether the install added the section.</param>
/// <param name="KeyAdded">Whether the install added the key.</param>
/// <param name="Value">The value written.</param>
/// <param name="EndedWithNewline">Whether the file ended with a newline before the edit.</param>
public sealed record ConfigEdit(string File, string? Section, string Key, string? OriginalLine, bool SectionAdded, bool KeyAdded, string Value, bool EndedWithNewline)
{
    /// <summary>The later lines for the same key the edit dropped, so the key is set once; put back with the original line.</summary>
    public IReadOnlyList<DroppedLine> DroppedLines { get; init; } = [];

    /// <summary>
    /// The edit an earlier install made of the same key, which this one changed again: put back right after this one, on the
    /// line this one found, so the person's original line and every line either of them dropped come back; null when none.
    /// </summary>
    public ConfigEdit? Earlier { get; init; }

    /// <summary>This edit, and the earlier ones under it, naming <paramref name="file"/>: the same file as another game folder names it.</summary>
    internal ConfigEdit Moved(string file) => this with { File = file, Earlier = Earlier?.Moved(file) };

    /// <summary>The file, the section and the key, as one string: two edits naming the same one are one place.</summary>
    internal string Place => PlaceOf(File, Section, Key);

    /// <summary>The place of <paramref name="key"/> in <paramref name="section"/> of <paramref name="file"/>; a key outside any section is not one in a section named "".</summary>
    internal static string PlaceOf(string file, string? section, string key) => $"{RecordPaths.Key(file)}\n{(section is null ? "-" : "+" + section)}\n{key}";

    /// <summary>Whether <paramref name="other"/> edits the same key of the same file, any case.</summary>
    internal bool IsAt(ConfigEdit other) => IsAt(other.File, other.Section, other.Key);

    /// <summary>Whether this edits <paramref name="key"/> of <paramref name="section"/> in <paramref name="file"/>, any case.</summary>
    internal bool IsAt(string file, string? section, string key) => string.Equals(Place, PlaceOf(file, section, key), StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether <paramref name="other"/> records the same edit, its dropped lines compared one by one.</summary>
    public bool Equals(ConfigEdit? other) =>
        other is not null
        && (File, Section, Key, OriginalLine, SectionAdded, KeyAdded, Value, EndedWithNewline)
            == (other.File, other.Section, other.Key, other.OriginalLine, other.SectionAdded, other.KeyAdded, other.Value, other.EndedWithNewline)
        && DroppedLines.SequenceEqual(other.DroppedLines)
        && Equals(Earlier, other.Earlier);

    public override int GetHashCode() => HashCode.Combine(File, Section, Key, OriginalLine, Value, DroppedLines.Count);
}

/// <summary>A line a config edit dropped: a second line for the key it set.</summary>
/// <param name="After">How many lines below the key's own line it stood, in the file as it was before the edit.</param>
/// <param name="Text">The line, exactly, without its line ending.</param>
/// <param name="Ending">Its line ending, exactly: CRLF, LF, CR, or none for a file's last line.</param>
public sealed record DroppedLine(int After, string Text, string Ending);

/// <summary>A shared layer registration this install relies on or created.</summary>
/// <param name="Layer">Which layer.</param>
/// <param name="Reused">A foreign layer reused: never removed.</param>
/// <param name="Manifest">The full path of the manifest the registration names.</param>
public sealed record LayerRegistration(RegisteredLayer Layer, bool Reused, string Manifest);

/// <summary>The shared layers an install can register.</summary>
public enum RegisteredLayer
{
    /// <summary>The 64-bit Vulkan layer.</summary>
    VulkanLayer64,

    /// <summary>The 32-bit Vulkan layer.</summary>
    VulkanLayer32,

    /// <summary>The OpenXR API layer (64-bit games only).</summary>
    OpenXr,
}

/// <summary>What a committed install still has to release of the install it replaced.</summary>
/// <param name="Registrations">The shared layer registrations, removed unless another install depends on them.</param>
/// <param name="GraphicsPreferences">The graphics preference values, restored by the restore rules.</param>
public sealed record SharedRelease(IReadOnlyList<LayerRegistration> Registrations, IReadOnlyList<GraphicsPreferenceEdit> GraphicsPreferences)
{
    /// <summary>The config edits the replaced install made and the new one does not, put back by their records.</summary>
    public IReadOnlyList<ConfigEdit> ConfigEdits { get; init; } = [];

    /// <summary>
    /// What the DLSS 5 install taken back left beside its entries, removed once it is released (install.md, "Layers"); null, and
    /// absent from the file, for any other commit.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public InstallLeftovers? Leftovers { get; init; }
}

/// <summary>
/// What an install leaves that its entries do not name, which its removal tidies: the helper folder once empty, the logs its
/// components write while the game runs, the atomic write's leftover temporary files, and the folders it created.
/// </summary>
/// <param name="Paths">Its entries' paths, relative to the game folder: the helper folder and the temporary files are looked for beside them.</param>
/// <param name="Components">Its components' ids: DXVK's logs are its own only when DXVK was.</param>
/// <param name="CreatedFolders">The folders it created, relative to the game folder, each removed when empty.</param>
public sealed record InstallLeftovers(IReadOnlyList<string> Paths, IReadOnlyList<string> Components, IReadOnlyList<string> CreatedFolders)
{
    /// <summary>What <paramref name="record"/> leaves beside <paramref name="entries"/>, its own entries or some of them.</summary>
    public static InstallLeftovers Of(InstallRecord record, IEnumerable<RecordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new([.. entries.Select(entry => entry.Path)], [.. record.Components.Keys], record.CreatedFolders);
    }
}

/// <summary>One value written under the Windows graphics preference key.</summary>
/// <param name="Program">The program's full path, the value's name.</param>
/// <param name="Before">The value's text before the install; null when there was none.</param>
/// <param name="Written">The text written.</param>
public sealed record GraphicsPreferenceEdit(string Program, string? Before, string Written);

using System.Text.Json;
using System.Text.Json.Serialization;
using SecondLight.Core.Diagnosis.Rules;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>
/// What a report tells the diagnosis, as <see cref="ReportReader"/> reads it: a case's <c>inputs</c>. Times are seconds relative
/// to the install, which the report does not date: a sighting, and a log the report gives as written since the install, are
/// <see cref="ReportReader.Fresh"/> (the reference dated the record two minutes before the sighting); a Windows fault is
/// <see cref="ReportReader.FaultAfter"/>, past the closing-fault window, since a report prints only a fault that counted; a log
/// or file the report says is from before the install is <see cref="ReportReader.BeforeInstall"/>. Paths are kept as the
/// report wrote them.
/// </summary>
/// <param name="Answers">The person's answers at the top of the report.</param>
/// <param name="Header">The key list under the answers.</param>
/// <param name="Record">The install record, as far as the report shows it.</param>
/// <param name="Folder">The "Files in the folder" list, or null when the report has none (an older template: everything in place).</param>
/// <param name="Machine">The machine's facts the report gives: the Vulkan layer's lists, this tool's elevation, the executable's flags.</param>
/// <param name="Sighting">The "What ran, and what it loaded" block, or null.</param>
/// <param name="AntiCheat">The anti-cheat the install found: the <c>anti-cheat</c> line, else the product the executable's name belongs to; null with none.</param>
/// <param name="Logs">The log excerpts.</param>
/// <param name="LastInstallError">The "Last error" block of an install into this folder, or null.</param>
/// <param name="LastErrorElsewhere">The "Last error in this session (not from an install into this folder)" block, or null.</param>
internal sealed record CaseInputs(
    ReportAnswers Answers,
    ReportHeader Header,
    ReportRecord Record,
    ReportFolder? Folder,
    ReportMachine Machine,
    ReportSighting? Sighting,
    string? AntiCheat,
    ReportLogs Logs,
    string? LastInstallError,
    string? LastErrorElsewhere)
{
    /// <summary>How cases are written and read: camel case, indented, nulls left out.</summary>
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}

/// <param name="Started">"Did the game start?" as posted (a template line left untouched included), or null.</param>
/// <param name="Happened">"What happened", or null.</param>
/// <param name="Expected">"What I expected", or null.</param>
/// <param name="Answer">"Did the game start?" read as the diagnosis takes it: none when the template line is untouched or the line says none of the three.</param>
internal sealed record ReportAnswers(string? Started, string? Happened, string? Expected, PersonsAnswer Answer);

/// <param name="Version">The tool's version.</param>
/// <param name="Gpu">The card and driver line as printed.</param>
/// <param name="Game">The game's name.</param>
/// <param name="Exe">The executable's file name.</param>
/// <param name="ArchApi">The <c>arch/api</c> line as printed, the reason in brackets included.</param>
/// <param name="Api">DX8 to DX12, Vulkan or OpenGL, read off <paramref name="ArchApi"/>; null when it names none.</param>
/// <param name="Bitness">32 when <paramref name="ArchApi"/> says 32-bit, else 64.</param>
/// <param name="Driver">The driver version inside the <c>gpu</c> line.</param>
/// <param name="Route">The route.</param>
/// <param name="WorkArea">The work area (<c>75%</c>).</param>
/// <param name="BridgeContract">The bridge's contract (<c>synthetic</c>).</param>
/// <param name="AntiCheat">The anti-cheat the install found.</param>
/// <param name="StartsAsAdministrator">The compatibility flags when they hold RUNASADMIN.</param>
/// <param name="CompatibilityFlags">The executable's other compatibility flags.</param>
/// <param name="ThisTool">The <c>this tool</c> line (<c>running as administrator</c>).</param>
/// <param name="WindowsEvent">The <c>windows event</c> line.</param>
internal sealed record ReportHeader(
    string? Version,
    string? Gpu,
    string? Driver,
    string? Game,
    string? Exe,
    string? ArchApi,
    string? Api,
    int Bitness,
    string? Route,
    string? WorkArea,
    string? BridgeContract,
    string? AntiCheat,
    string? StartsAsAdministrator,
    string? CompatibilityFlags,
    string? ThisTool,
    ReportFault? WindowsEvent);

/// <summary>The <c>windows event</c> line: a fault Windows recorded and the tool counted.</summary>
/// <param name="Exe">The executable that faulted.</param>
/// <param name="Module">The module as printed: a name, or a full path.</param>
/// <param name="Code">The exception code, or null when the line has none.</param>
/// <param name="At">The event's time relative to the install.</param>
internal sealed record ReportFault(string Exe, string Module, string? Code, int At);

/// <param name="Present">Whether the folder has an install record: false when the list says "install record: MISSING", or names nothing an install records (no proxy, add-on, layer or Remix line).</param>
/// <param name="Finished">Whether the install finished: from the printed verdict (an install-stopped one says not), else from a "Last error" out of the installer.</param>
/// <param name="Proxy">The proxy the record names as the list shows it, <c>(vulkan layer)</c> for a layer route, or null.</param>
/// <param name="State">
/// What install's reader would answer: an install that did not finish left a record that says so whether or not the list names
/// one of its files (#438, #956, stopped by the network before writing any); removing when the printed verdict is the uninstall's.
/// </param>
internal sealed record ReportRecord(bool Present, bool Finished, string? Proxy, ReportRecordState State);

/// <summary>The install record's state as install's reader answers it, or none.</summary>
internal enum ReportRecordState
{
    None,
    Installing,
    Installed,
    Removing,
}

/// <param name="LayerOnMachineList">A ReShade Vulkan layer line says the layer is on the machine's list, which an elevated game reads.</param>
/// <param name="ToolElevated">The <c>this tool</c> line says it runs as administrator.</param>
/// <param name="ExeFlags">The executable's compatibility flags, per list, from the <c>starts as administrator</c> or <c>compatibility flags</c> line.</param>
internal sealed record ReportMachine(bool LayerOnMachineList, bool ToolElevated, IReadOnlyList<ReportFlags> ExeFlags);

/// <param name="AllUsers">The flags are on the machine's list (<c>all users</c>), not the person's (<c>per user</c>).</param>
/// <param name="Flags">The flags (<c>RUNASADMIN</c>).</param>
internal sealed record ReportFlags(bool AllUsers, IReadOnlyList<string> Flags);

/// <param name="Files">Every line that names a file, in order.</param>
/// <param name="InstallRecordMissing">The list says "install record: MISSING".</param>
/// <param name="Layers">The ReShade Vulkan (and OpenXR) layer lines.</param>
/// <param name="DxvkLogs">DXVK's own logs, which prove the game ran through it.</param>
/// <param name="AddonSwitch">The "DLSS 5 add-on switch" value (<c>NeuralUplift=1</c>, or "not written yet ...").</param>
/// <param name="OptiscalerBuild">The "optiscaler build" line: the build, and the release in brackets.</param>
/// <param name="Settings">The other lines that describe a registration or a setting rather than a file (Windows graphics setting, frame generation files, the Remix runtime's flavour and conf key...).</param>
internal sealed record ReportFolder(
    IReadOnlyList<FolderFile> Files,
    bool InstallRecordMissing,
    IReadOnlyList<FolderLine> Layers,
    IReadOnlyList<DxvkLog> DxvkLogs,
    string? AddonSwitch,
    string? OptiscalerBuild,
    IReadOnlyList<FolderLine> Settings);

/// <param name="Name">The path as printed, relative to the game folder, in either slash style.</param>
/// <param name="Present">Whether the file was there (<c>present</c>, or a copy the install deliberately did not write).</param>
/// <param name="State">The state as printed (<c>present (the game's own)</c>, <c>MISSING</c>, <c>renamed aside</c>...).</param>
internal sealed record FolderFile(string Name, bool Present, string State);

/// <summary>A line of the list that is not a file, as printed.</summary>
internal sealed record FolderLine(string Name, string State);

/// <param name="Name">The log's file name.</param>
/// <param name="State">The state as printed.</param>
/// <param name="LastWrite">Relative to the install: fresh when written since it, before it when the list says so.</param>
internal sealed record DxvkLog(string Name, string State, int LastWrite);

/// <param name="At">When it was seen, relative to the install.</param>
/// <param name="SeenAt">The time as printed (<c>dd MMM HH:mm</c>, local to the person's machine).</param>
/// <param name="Process">The process's name.</param>
/// <param name="RanFrom">Where it ran from, relative to the install folder, or "outside the game folder".</param>
/// <param name="Refused">The reason the DLL list was refused, or null when it was read.</param>
/// <param name="Modules">The number of DLLs in the process.</param>
/// <param name="Graphics">The graphics DLLs in the process, or null when the block has no such line.</param>
/// <param name="Ours">Our files it had loaded.</param>
/// <param name="Elsewhere">Our files' names it had loaded from another folder, as full paths.</param>
/// <param name="OursNotLoaded">Our essential files it had not loaded.</param>
/// <param name="AlsoWritten">Our files written and loaded only if the game asks.</param>
/// <param name="Other">Lines of the block this reader knows no key for, as printed.</param>
internal sealed record ReportSighting(
    int At,
    string? SeenAt,
    string? Process,
    string? RanFrom,
    string? Refused,
    int? Modules,
    IReadOnlyList<string>? Graphics,
    IReadOnlyList<string> Ours,
    IReadOnlyList<string> Elsewhere,
    IReadOnlyList<string> OursNotLoaded,
    IReadOnlyList<string> AlsoWritten,
    IReadOnlyList<string> Other);

/// <summary>The log excerpts, each null when the report has none or prints <c>(none)</c>.</summary>
internal sealed record ReportLogs(ReportLog? Reshade, ReportLog? Feed, ReportLog? Host, ReportLog? Opti, ReportLog? Standalone, ReportLog? Remix, ReportLog? Bridge);

/// <param name="Text">The fenced block's text.</param>
/// <param name="LastWrite">The log's last write relative to the install.</param>
internal sealed record ReportLog(string Text, int LastWrite);

using System.Globalization;
using System.Text.RegularExpressions;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>
/// Reads a posted report into what it tells the diagnosis (diagnosis.md, "How a report is turned into a replayable folder"),
/// porting the reference's <c>_tools/replay_report.py</c> reading: the answers, the header keys, the files list, the sighting,
/// the log blocks, the last error and whether the install finished. Machine facts come from the report, never from this host,
/// and nothing parses a path with the host's rules. Redacted text (<c>&lt;user&gt;</c>, <c>&lt;pc&gt;</c>) reads the same.
/// </summary>
internal static partial class ReportReader
{
    /// <summary>When a sighting, and a log written since the install, are dated: the reference dated the record two minutes before the sighting.</summary>
    public const int Fresh = 120;

    /// <summary>When a log or file the report says predates the install is dated.</summary>
    public const int BeforeInstall = -3600;

    /// <summary>When a Windows fault is dated: after the fresh logs and past the 30 s closing-fault window, as a report prints only a fault that counted.</summary>
    public const int FaultAfter = Fresh + 60;

    // The names a proxy is written under; the files list names a recorded install by one of them, or by nvngx.dll.
    private const string ProxyNames = "dxgi|d3d9|d3d10|d3d11|d3d12|opengl32|winmm|version|dinput8";

    private static readonly Regex _reshadeLog = LogBlock("ReShade.log");
    private static readonly Regex _feedLog = LogBlock("dlss5-feed.log");
    private static readonly Regex _hostLog = LogBlock("dlss5-feed-host.log");
    private static readonly Regex _optiLog = LogBlock("OptiScaler.log");
    private static readonly Regex _standaloneLog = LogBlock("standalone-dlssnr.log");
    private static readonly Regex _remixLog = LogBlock("remix-dxvk.log");
    private static readonly Regex _bridgeLog = LogBlock("dlss5-bridge.log");

    // The printed verdicts only the "install did not finish" branch gives (replay_report.UNFINISHED, the network ones included).
    private static readonly string[] _unfinished =
    [
        "The install never finished - install again.",
        "The install stopped for a reason of its own - see below.",
        "The drive was full - free up space and install again.",
        "The uninstall left files behind - close the game and uninstall again.",
        "The install stopped: Windows blocked the download - allow this tool through the firewall, then install again.",
        "The install stopped: the download kept being cut off - try another network or turn off the VPN/proxy, then install again.",
        "The install stopped: this PC could not look up the download server - check the connection, then install again.",
        "The install stopped: the download server could not be reached - try another network, then install again.",
        "The install stopped: the download server did not answer in time - try again later or from another network.",
    ];

    // Lines of the files list that describe a registration or a setting, not a file.
    private static readonly string[] _settingLines = ["remix runtime", "frame generation files", "windows graphics setting", "runtime flavour"];

    /// <summary>The case inputs <paramref name="reportText"/> gives.</summary>
    public static CaseInputs Parse(string reportText)
    {
        string text = reportText.Replace("\r\n", "\n", StringComparison.Ordinal);
        string printed = PrintedIn(text);
        ReportHeader header = Header(text);
        FolderLines? folder = Folder(text, header, printed);
        string? started = First(Started(), text);
        bool present = folder?.RecordPresent ?? true;
        bool finished = Finished(text, printed);
        return new(
            ReportFacts.Answers(started, First(WhatHappened(), text), First(WhatIExpected(), text)),
            header,
            ReportFacts.Record(present, finished, folder?.Proxy, printed),
            folder?.ToFolder(),
            ReportFacts.Machine(header, folder?.Layers ?? []),
            Sighting(text),
            header.AntiCheat ?? ReportFacts.AntiCheatOf(header.Exe),
            new(
                Log(text, _reshadeLog, stale: false),
                Log(text, _feedLog, stale: false),
                Log(text, _hostLog, stale: false),
                Log(text, _optiLog, stale: false),
                Log(text, _standaloneLog, StandaloneBeforeInstall().IsMatch(text)),
                Log(text, _remixLog, text.Contains("The Remix log predates the current install", StringComparison.Ordinal)),
                Log(text, _bridgeLog, stale: false)),
            First(LastError(), text),
            First(LastErrorElsewhere(), text));
    }

    /// <summary>The verdict the person's machine printed, or empty.</summary>
    public static string Printed(string reportText) => PrintedIn(reportText.Replace("\r\n", "\n", StringComparison.Ordinal));

    private static string PrintedIn(string text) => First(Diagnosis(), text) ?? "";

    // The first match's first group, trimmed, or null when nothing matches.
    private static string? First(Regex regex, string text)
    {
        Match match = regex.Match(text);
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static ReportHeader Header(string text)
    {
        // Every "- key: value" line, the first of a key winning; as in the reference, an empty value reads the next line.
        Dictionary<string, string> keys = [];
        foreach (Match line in HeaderLine().Matches(text))
        {
            _ = keys.TryAdd(line.Groups["key"].Value, line.Groups["value"].Value.Trim());
        }

        string? Key(string key) => keys.GetValueOrDefault(key);
        string? archApi = Key("arch/api");
        return new(
            Key("version"),
            Key("gpu"),
            First(Driver(), Key("gpu") ?? ""),
            Key("game"),
            Key("exe"),
            archApi,
            First(Api(), archApi ?? ""),
            archApi?.Contains("32-bit", StringComparison.Ordinal) == true ? 32 : 64,
            Key("route"),
            Key("work area"),
            Key("bridge contract"),
            Key("anti-cheat"),
            Key("starts as administrator"),
            Key("compatibility flags"),
            Key("this tool"),
            Fault(Key("windows event")));
    }

    private static ReportFault? Fault(string? line)
    {
        Match match = WindowsEvent().Match(line ?? "");
        if (!match.Success)
        {
            return null;
        }

        string rest = match.Groups["rest"].Value;
        Match code = FaultCode().Match(rest);
        string module = (code.Success ? rest[..code.Index] : rest).Trim();
        return new(match.Groups["exe"].Value, module, code.Success ? code.Groups[1].Value : null, FaultAfter);
    }

    private static bool Finished(string text, string printed)
    {
        if (printed.Length > 0)
        {
            return !_unfinished.Contains(printed, StringComparer.Ordinal);
        }

        return !(LastErrorAnywhere().IsMatch(text) && text.Contains("installer.py", StringComparison.Ordinal));
    }

    private static FolderLines? Folder(string text, ReportHeader header, string printed)
    {
        Match list = FilesList().Match(text);
        if (!list.Success)
        {
            return null;
        }

        FolderLines lines = new();
        foreach (string line in list.Groups[1].Value.Split('\n'))
        {
            lines.Read(line.Trim());
        }

        if (lines.DxvkLogs.Count == 0 && printed.StartsWith("DXVK ran and ReShade did not", StringComparison.Ordinal))
        {
            // A report from before the list carried DXVK's logs proves one by its verdict, reached only with a fresh one (#400).
            lines.DxvkLogs.Add(new(InferredDxvkLog(header), "inferred from the printed verdict", Fresh));
        }

        return lines;
    }

    // DXVK's log named after the report's exe and API, as the tool looked for it.
    private static string InferredDxvkLog(ReportHeader header)
    {
        string stem = Path.GetFileNameWithoutExtension(PathParts.Split(header.Exe ?? "Game.exe")[^1]);
        string archApi = header.ArchApi ?? "";
        string kind = archApi.Contains("DX9", StringComparison.Ordinal) ? "d3d9" : archApi.Contains("DX8", StringComparison.Ordinal) ? "d3d8" : "d3d11";
        return $"{stem}_{kind}.log";
    }

    private static ReportSighting? Sighting(string text)
    {
        Match block = SightingBlock().Match(text);
        if (!block.Success)
        {
            return null;
        }

        SightingLines lines = new();
        foreach (string line in block.Groups[1].Value.Split('\n'))
        {
            lines.Read(line);
        }

        return new(
            Fresh,
            First(SeenAt(), text),
            lines.Process,
            lines.RanFrom,
            lines.Refused,
            lines.Modules,
            lines.Graphics,
            lines.Ours,
            lines.Elsewhere,
            lines.OursNotLoaded,
            lines.AlsoWritten,
            lines.Other);
    }

    // The fenced block under a log's bold heading; a heading may carry more after the name ("(last written ..., before ...)").
    private static Regex LogBlock(string heading) =>
        new(@"\*\*" + Regex.Escape(heading) + @"[^\n]*\*\*\s*\n```[^\n]*\n(.*?)```", RegexOptions.Singleline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    // The log's block, or null when the report has none or prints (none); dated before the install when the report says so.
    private static ReportLog? Log(string text, Regex block, bool stale)
    {
        Match match = block.Match(text);
        return !match.Success || match.Groups[1].Value.Trim() is "(none)" or ""
            ? null
            : new(match.Groups[1].Value, stale ? BeforeInstall : Fresh);
    }

    [GeneratedRegex(@"^\*\*Diagnosis\*\*:\s*(.+)$", RegexOptions.Multiline)]
    private static partial Regex Diagnosis();

    [GeneratedRegex(@"\*\*Did the game start\?\*\*[ \t]*(.*)")]
    private static partial Regex Started();

    // The text under a bold heading, up to the next bold line or the --- before the key list.
    [GeneratedRegex(@"\*\*What happened\*\*(.*?)(?=^\*\*|^---|\z)", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex WhatHappened();

    [GeneratedRegex(@"\*\*What I expected\*\*(.*?)(?=^\*\*|^---|\z)", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex WhatIExpected();

    // A "- key:" line, its value read ahead without taking it, so an empty value reads the next line and that line is a key too.
    [GeneratedRegex(@"^- (?<key>[^:\n]+):(?=\s*(?<value>.+)$)", RegexOptions.Multiline)]
    private static partial Regex HeaderLine();

    [GeneratedRegex(@"driver\s+([\d.]+)")]
    private static partial Regex Driver();

    [GeneratedRegex("(DX8|DX9|DX10|DX11|DX12|Vulkan|OpenGL)")]
    private static partial Regex Api();

    [GeneratedRegex(@"^(?<exe>.+?) faulted in (?<rest>.+) at (?<utc>\d{4}-\d\d-\d\d \d\d:\d\d:\d\d) UTC$")]
    private static partial Regex WindowsEvent();

    [GeneratedRegex(@"\s(0x[0-9A-Fa-f]+)$")]
    private static partial Regex FaultCode();

    [GeneratedRegex(@"\*\*Last error\*\*\s*```(.*?)```", RegexOptions.Singleline)]
    private static partial Regex LastError();

    [GeneratedRegex(@"\*\*Last error\*\*(.*?)```", RegexOptions.Singleline)]
    private static partial Regex LastErrorAnywhere();

    [GeneratedRegex(@"\*\*Last error in this session[^\n]*\*\*\s*```(.*?)```", RegexOptions.Singleline)]
    private static partial Regex LastErrorElsewhere();

    [GeneratedRegex(@"\*\*Files in the folder\*\*\s*\n(.*?)(?:\n\*\*|\z)", RegexOptions.Singleline)]
    private static partial Regex FilesList();

    [GeneratedRegex("^(" + ProxyNames + @")\.dll$", RegexOptions.IgnoreCase)]
    private static partial Regex ProxyName();

    [GeneratedRegex(@"\*\*What ran, and what it loaded\*\*[^\n]*\n(.*?)(?:\n\s*\n|\z)", RegexOptions.Singleline)]
    private static partial Regex SightingBlock();

    [GeneratedRegex(@"\(seen at (\d{1,2} \w{3} \d{2}:\d{2})\)")]
    private static partial Regex SeenAt();

    [GeneratedRegex(@"\*\*standalone-dlssnr\.log \(last written [^\n]*before this install")]
    private static partial Regex StandaloneBeforeInstall();

    /// <summary>The files list, line by line, as <c>replay_report.folder_state</c> sorts it.</summary>
    private sealed partial class FolderLines
    {
        public List<FolderFile> Files { get; } = [];

        public List<FolderLine> Layers { get; } = [];

        public List<DxvkLog> DxvkLogs { get; } = [];

        public List<FolderLine> Settings { get; } = [];

        public bool RecordMissing { get; private set; }

        public string? AddonSwitch { get; private set; }

        public string? OptiscalerBuild { get; private set; }

        // A line names something an install records (a proxy, an add-on, a layer, the Remix runtime): without one there was no
        // record, and a list that names nothing at all reads as no list.
        private bool _named;

        /// <summary>Whether the folder has an install record.</summary>
        public bool RecordPresent => (Files.Count == 0 && !_named) || (_named && !RecordMissing);

        /// <summary>The record's proxy: the first proxy name the list prints, else the layer, when there is a record.</summary>
        public string? Proxy => !RecordPresent
            ? null
            : Files.Select(file => file.Name).FirstOrDefault(name => ProxyName().IsMatch(name)) ?? (Layers.Count > 0 ? "(vulkan layer)" : null);

        /// <summary>The folder as the case records it.</summary>
        public ReportFolder ToFolder() => new(Files, RecordMissing, Layers, DxvkLogs, AddonSwitch, OptiscalerBuild, Settings);

        public void Read(string line)
        {
            int colon = line.IndexOf(':', StringComparison.Ordinal);
            if (!line.StartsWith("- ", StringComparison.Ordinal) || colon < 0)
            {
                return;
            }

            string name = line[2..colon].Trim();
            string state = line[(colon + 1)..].Trim();
            if (!ReadRecorded(name, state) && !ReadSetting(name, state) && !ReadReShade(name, state))
            {
                ReadFile(name, state);
            }
        }

        private static bool Is(string name, string expected) => name.Equals(expected, StringComparison.OrdinalIgnoreCase);

        // The install record, the Remix runtime's folder and files, the add-on switch and the OptiScaler build.
        private bool ReadRecorded(string name, string state)
        {
            if (Is(name, "install record"))
            {
                RecordMissing = state.StartsWith("MISSING", StringComparison.OrdinalIgnoreCase);
            }
            else if (Is(name, ".trex"))
            {
                Settings.Add(new(name, state));
                _named |= !state.StartsWith("MISSING", StringComparison.OrdinalIgnoreCase);
            }
            else if (name.Contains('/', StringComparison.Ordinal) && name.Split('/')[0].EndsWith(".trex", StringComparison.OrdinalIgnoreCase))
            {
                Files.Add(new(name, state.StartsWith("present", StringComparison.Ordinal), state));
                _named = true;
            }
            else if (Is(name, "dlss 5 add-on switch"))
            {
                AddonSwitch = state;
                _named = true;
            }
            else if (Is(name, "optiscaler build"))
            {
                OptiscalerBuild = state;
                _named = true;
            }
            else
            {
                return false;
            }

            return true;
        }

        // Lines about the record or the registry, DXVK's logs, and the layer marker.
        private bool ReadSetting(string name, string state)
        {
            if (_settingLines.Any(setting => Is(name, setting)) || name.StartsWith("rtx.", StringComparison.OrdinalIgnoreCase))
            {
                Settings.Add(new(name, state));
                _named = true;
            }
            else if (DxvkLogName().IsMatch(name))
            {
                DxvkLogs.Add(new(name, state, state.Contains("before the install", StringComparison.Ordinal) ? BeforeInstall : Fresh));
            }
            else if (Is(name, "(vulkan layer)"))
            {
                Layers.Add(new(name, state));
            }
            else
            {
                return false;
            }

            return true;
        }

        // ReShade's layer lines ("ReShade 32-bit Vulkan layer"), and its other registrations (OpenXR, the game's own upscaler).
        private bool ReadReShade(string name, string state)
        {
            if (!name.StartsWith("reshade ", StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("the game's own upscaler", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (name.Contains("vulkan layer", StringComparison.OrdinalIgnoreCase))
            {
                Layers.Add(new(name, state));
                _named = true;
            }
            else
            {
                Settings.Add(new(name, state));
                _named |= state.Contains("registered", StringComparison.OrdinalIgnoreCase);
            }

            return true;
        }

        private void ReadFile(string name, string state)
        {
            Files.Add(new(name, state.StartsWith("present", StringComparison.Ordinal) || state.StartsWith("not written", StringComparison.Ordinal), state));
            _named |= RecordedName().IsMatch(name) || name.Contains(".addon", StringComparison.OrdinalIgnoreCase);
        }

        [GeneratedRegex(@"_(d3d8|d3d9|d3d10|d3d11|dxgi)\.log$", RegexOptions.IgnoreCase)]
        private static partial Regex DxvkLogName();

        [GeneratedRegex("^(" + ProxyNames + @"|nvngx)\.dll$", RegexOptions.IgnoreCase)]
        private static partial Regex RecordedName();
    }

    /// <summary>The "What ran, and what it loaded" block, line by line, as <c>replay_report.sighting</c> reads it.</summary>
    private sealed class SightingLines
    {
        // What each key's value sets; a key that starts "ours, not loaded" or "also written" adds to its list.
        private static readonly Dictionary<string, Action<SightingLines, string>> _keys = new(StringComparer.OrdinalIgnoreCase)
        {
            ["process"] = (lines, value) => lines.Process = value,
            ["ran from"] = (lines, value) => lines.RanFrom = value,
            ["dll list"] = (lines, value) => lines.Refused = value.Split(" - ", 2)[^1] is { Length: > 0 } reason ? reason : "refused",
            ["dlls in the process"] = (lines, value) => lines.Modules = Count(value),
            ["graphics dlls in the process"] = (lines, value) => lines.Graphics = Names(value),
            ["ours, loaded"] = (lines, value) => lines.Ours = Names(value),
            ["same name, loaded from elsewhere"] = (lines, value) => lines.Elsewhere = Names(value),
        };

        public string? Process { get; private set; }

        public string? RanFrom { get; private set; }

        public string? Refused { get; private set; }

        public int? Modules { get; private set; }

        public List<string>? Graphics { get; private set; }

        public List<string> Ours { get; private set; } = [];

        public List<string> Elsewhere { get; private set; } = [];

        public List<string> OursNotLoaded { get; } = [];

        public List<string> AlsoWritten { get; } = [];

        public List<string> Other { get; } = [];

        public void Read(string line)
        {
            string trimmed = line.Trim();
            string keyed = trimmed.TrimStart('-', ' ');
            int colon = keyed.IndexOf(':', StringComparison.Ordinal);
            string key = (colon < 0 ? keyed : keyed[..colon]).Trim();
            string value = colon < 0 ? "" : keyed[(colon + 1)..].Trim();
            if (_keys.TryGetValue(key, out Action<SightingLines, string>? set))
            {
                set(this, value);
            }
            else if (key.StartsWith("ours, not loaded", StringComparison.OrdinalIgnoreCase))
            {
                OursNotLoaded.AddRange(Names(value));
            }
            else if (key.StartsWith("also written", StringComparison.OrdinalIgnoreCase))
            {
                AlsoWritten.AddRange(Names(value));
            }
            else if (trimmed.Length > 0)
            {
                Other.Add(trimmed);
            }
        }

        private static int Count(string value)
        {
            string digits = string.Concat(value.Where(char.IsAsciiDigit));
            return digits.Length > 0 ? int.Parse(digits, CultureInfo.InvariantCulture) : 0;
        }

        private static List<string> Names(string value) =>
            [.. value.Split(',').Select(name => name.Trim()).Where(name => name.Length > 0 && name != "none")];
    }
}

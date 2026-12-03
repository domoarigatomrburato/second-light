using System.Globalization;
using System.Text.RegularExpressions;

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

    private static readonly (string Heading, string Key)[] _blocks =
    [
        ("ReShade.log", "reshade"), ("dlss5-feed.log", "feed"), ("dlss5-feed-host.log", "host"), ("OptiScaler.log", "opti"),
        ("standalone-dlssnr.log", "standalone"), ("remix-dxvk.log", "remix"), ("dlss5-bridge.log", "bridge"),
    ];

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
        string printed = Printed(text);
        ReportHeader header = Header(text);
        ReportFolder? folder = Folder(text, header, printed, out bool recordPresent, out string? proxy);
        return new(
            Answers(text),
            header,
            new(recordPresent, Finished(text, printed), proxy),
            folder,
            Sighting(text),
            Logs(text),
            Block(LastError(), text),
            Block(LastErrorElsewhere(), text));
    }

    /// <summary>The verdict the person's machine printed, or empty.</summary>
    public static string Printed(string reportText)
    {
        Match match = Diagnosis().Match(reportText.Replace("\r\n", "\n", StringComparison.Ordinal));
        return match.Success ? match.Groups[1].Value.Trim() : "";
    }

    private static ReportAnswers Answers(string text)
    {
        Match started = Started().Match(text);
        return new(started.Success ? started.Groups[1].Value.Trim() : null, Paragraph(text, "What happened"), Paragraph(text, "What I expected"));
    }

    // The text under a bold heading, up to the next bold line or the --- before the key list.
    private static string? Paragraph(string text, string heading)
    {
        Match match = Regex.Match(text, @"\*\*" + Regex.Escape(heading) + @"\*\*(.*?)(?=^\*\*|^---|\z)", RegexOptions.Singleline | RegexOptions.Multiline, TimeSpan.FromSeconds(1));
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static ReportHeader Header(string text)
    {
        string? gpu = Key(text, "gpu");
        string? archApi = Key(text, "arch/api");
        Match driver = Driver().Match(gpu ?? "");
        Match api = Api().Match(archApi ?? "");
        return new(
            Key(text, "version"),
            gpu,
            driver.Success ? driver.Groups[1].Value : null,
            Key(text, "game"),
            Key(text, "exe"),
            archApi,
            api.Success ? api.Groups[1].Value : null,
            archApi?.Contains("32-bit", StringComparison.Ordinal) == true ? 32 : 64,
            Key(text, "route"),
            Key(text, "work area"),
            Key(text, "bridge contract"),
            Key(text, "anti-cheat"),
            Key(text, "starts as administrator"),
            Key(text, "compatibility flags"),
            Key(text, "this tool"),
            Fault(Key(text, "windows event")));
    }

    // The first "- key: value" line; as in the reference, an empty value reads the next line.
    private static string? Key(string text, string key)
    {
        Match match = Regex.Match(text, "^- " + Regex.Escape(key) + @":\s*(.+)$", RegexOptions.Multiline, TimeSpan.FromSeconds(1));
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static WindowsFault? Fault(string? line)
    {
        Match match = WindowsEvent().Match(line ?? "");
        if (!match.Success)
        {
            return null;
        }

        string rest = match.Groups["rest"].Value;
        Match code = FaultCode().Match(rest);
        string module = (code.Success ? rest[..code.Index] : rest).Trim();
        return new(match.Groups["exe"].Value, module, code.Success ? code.Groups[1].Value : null, match.Groups["utc"].Value, FaultAfter);
    }

    private static bool Finished(string text, string printed)
    {
        if (printed.Length > 0)
        {
            return !_unfinished.Contains(printed, StringComparer.Ordinal);
        }

        return !(LastErrorAnywhere().IsMatch(text) && text.Contains("installer.py", StringComparison.Ordinal));
    }

    private static ReportFolder? Folder(string text, ReportHeader header, string printed, out bool recordPresent, out string? proxy)
    {
        recordPresent = true;
        proxy = null;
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

        recordPresent = lines.RecordPresent;
        proxy = lines.Proxy;
        return new(lines.Files, lines.RecordMissing, lines.Layers, lines.DxvkLogs, lines.AddonSwitch, lines.OptiscalerBuild, lines.Settings);
    }

    // DXVK's log named after the report's exe and API, as the tool looked for it.
    private static string InferredDxvkLog(ReportHeader header)
    {
        string exe = (header.Exe ?? "Game.exe").Split('\\', '/')[^1];
        int dot = exe.LastIndexOf('.', StringComparison.Ordinal);
        string stem = dot >= 0 ? exe[..dot] : exe;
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

        Match seen = SeenAt().Match(text);
        SightingLines lines = new();
        foreach (string line in block.Groups[1].Value.Split('\n'))
        {
            lines.Read(line);
        }

        return new(
            Fresh,
            seen.Success ? seen.Groups[1].Value : null,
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

    private static ReportLogs Logs(string text)
    {
        Dictionary<string, ReportLog?> logs = _blocks.ToDictionary(block => block.Key, block => Log(text, block.Heading, block.Key));
        return new(logs["reshade"], logs["feed"], logs["host"], logs["opti"], logs["standalone"], logs["remix"], logs["bridge"]);
    }

    private static ReportLog? Log(string text, string heading, string key)
    {
        Match match = Regex.Match(text, @"\*\*" + Regex.Escape(heading) + @"[^\n]*\*\*\s*\n```[^\n]*\n(.*?)```", RegexOptions.Singleline, TimeSpan.FromSeconds(1));
        if (!match.Success || match.Groups[1].Value.Trim() is "(none)" or "")
        {
            return null;
        }

        bool stale = key switch
        {
            "standalone" => StandaloneBeforeInstall().IsMatch(text),
            "remix" => text.Contains("The Remix log predates the current install", StringComparison.Ordinal),
            _ => false,
        };
        return new(match.Groups[1].Value, stale ? BeforeInstall : Fresh);
    }

    private static string? Block(Regex heading, string text)
    {
        Match match = heading.Match(text);
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    [GeneratedRegex(@"^\*\*Diagnosis\*\*:\s*(.+)$", RegexOptions.Multiline)]
    private static partial Regex Diagnosis();

    [GeneratedRegex(@"\*\*Did the game start\?\*\*[ \t]*(.*)")]
    private static partial Regex Started();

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

    [GeneratedRegex(@"^(dxgi|d3d9|d3d10|d3d11|d3d12|opengl32|winmm|version|dinput8)\.dll$", RegexOptions.IgnoreCase)]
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

        // ReShade's layer lines, and its other registrations.
        private bool ReadReShade(string name, string state)
        {
            if (!name.StartsWith("reshade openxr", StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("reshade ", StringComparison.OrdinalIgnoreCase)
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

        [GeneratedRegex(@"^(dxgi|d3d9|d3d10|d3d11|d3d12|opengl32|winmm|version|dinput8|nvngx)\.dll$", RegexOptions.IgnoreCase)]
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

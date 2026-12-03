using SecondLight.Core.Install.Plans;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>What reading a config file found.</summary>
internal enum ConfigState
{
    /// <summary>There is no such file.</summary>
    Missing,

    /// <summary>The file is there and could not be read (held, refused, too large, a folder): none of its values is known.</summary>
    Unreadable,

    /// <summary>The file was read.</summary>
    Read,
}

/// <summary>The DLSS 5 add-on's own switch in <c>ReShade.ini</c>.</summary>
internal enum AddonSwitch
{
    /// <summary>The key is not there, or holds nothing: nobody switched the pass either way.</summary>
    Absent,

    /// <summary>Switched on: any value but <c>0</c>, <c>false</c>, <c>off</c> or <c>no</c>.</summary>
    On,

    /// <summary>Switched off in the add-on itself.</summary>
    Off,
}

/// <summary><c>ReShade.ini</c> beside the game, as the diagnosis reads it.</summary>
/// <param name="State">What reading it found.</param>
/// <param name="Switch">The add-on's switch, <c>[RenoDX.DLSS5] NeuralUplift</c>.</param>
/// <param name="Value">The switch's value as written; null when the key is not there.</param>
/// <param name="OverlaySeen">Whether ReShade's overlay has been opened (<c>[ADDON] OverlayCollapsed</c> holds a value).</param>
internal sealed record ReShadeIniFacts(ConfigState State, AddonSwitch Switch, string? Value, bool OverlaySeen);

/// <summary><c>OptiScaler.ini</c> beside the game, as the diagnosis reads it; each value null when it is not there or not one.</summary>
/// <param name="State">What reading it found.</param>
/// <param name="LogToFile"><c>[Log] LogToFile</c>.</param>
/// <param name="NeuralRendering"><c>[DlssNr] Enabled</c>.</param>
/// <param name="WorkingScale"><c>[DlssNr] WorkingScale</c>, a fraction of the output.</param>
internal sealed record OptiScalerIniFacts(ConfigState State, bool? LogToFile, bool? NeuralRendering, double? WorkingScale);

/// <summary><c>dlss5-feed.cfg</c> beside the game, as the diagnosis reads it.</summary>
/// <param name="State">What reading it found.</param>
/// <param name="WorkResolution"><c>work_resolution</c>, a percentage; null when it is not there or not a number.</param>
internal sealed record FeedCfgFacts(ConfigState State, double? WorkResolution);

/// <summary>
/// The config files beside the game the diagnosis reads (diagnosis.md, "Every log and file the tool reads"), whole, through the
/// parsers install writes them with. A file that cannot be read has no values.
/// </summary>
internal static class GameConfigs
{
    // A config file larger than this is no config of ours.
    private const int MaxBytes = 1024 * 1024;

    private static readonly string[] _offValues = ["0", "false", "off", "no"];

    /// <summary><c>ReShade.ini</c> in <paramref name="folder"/>.</summary>
    public static ReShadeIniFacts ReShadeIni(string folder)
    {
        (ConfigState state, byte[]? bytes) = Read(folder, "ReShade.ini");
        if (bytes is null)
        {
            return new(state, AddonSwitch.Absent, null, OverlaySeen: false);
        }

        var ini = IniText.Parse(bytes);
        string? value = ini.Value("RenoDX.DLSS5", "NeuralUplift");
        AddonSwitch on = value?.Trim() switch
        {
            null or "" => AddonSwitch.Absent,
            { } set when _offValues.Contains(set, StringComparer.OrdinalIgnoreCase) => AddonSwitch.Off,
            _ => AddonSwitch.On,
        };
        return new(state, on, value, !string.IsNullOrWhiteSpace(ini.Value("ADDON", "OverlayCollapsed")));
    }

    /// <summary><c>OptiScaler.ini</c> in <paramref name="folder"/>.</summary>
    public static OptiScalerIniFacts OptiScalerIni(string folder)
    {
        (ConfigState state, byte[]? bytes) = Read(folder, "OptiScaler.ini");
        if (bytes is null)
        {
            return new(state, null, null, null);
        }

        var ini = IniText.Parse(bytes);
        return new(state, Flag(ini.Value("Log", "LogToFile")), Flag(ini.Value("DlssNr", "Enabled")), LogNumbers.Decimal(ini.Value("DlssNr", "WorkingScale")?.Trim()));
    }

    /// <summary><c>dlss5-feed.cfg</c> in <paramref name="folder"/>.</summary>
    public static FeedCfgFacts FeedCfg(string folder)
    {
        (ConfigState state, byte[]? bytes) = Read(folder, "dlss5-feed.cfg");
        string? value = bytes is null ? null : KeyValueText.Parse(bytes).Keys.LastOrDefault(pair => string.Equals(pair.Key, "work_resolution", StringComparison.OrdinalIgnoreCase)).Value;
        return new(state, LogNumbers.Decimal(value));
    }

    private static bool? Flag(string? value) => bool.TryParse(value?.Trim(), out bool flag) ? flag : null;

    private static (ConfigState State, byte[]? Bytes) Read(string folder, string name)
    {
        FileBytes read = BoundedFile.Read(Path.Join(folder, name), MaxBytes);
        return read.State switch
        {
            FileBytesState.Read => (ConfigState.Read, read.Bytes),
            FileBytesState.Missing => (ConfigState.Missing, null),
            _ => (ConfigState.Unreadable, null),
        };
    }
}

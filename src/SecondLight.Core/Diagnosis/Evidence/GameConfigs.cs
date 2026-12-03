using SecondLight.Core.Graphics;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Diagnosis.Evidence;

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
/// <param name="Value">The add-on's switch, <c>[RenoDX.DLSS5] NeuralUplift</c>, as written; null when the key is not there.</param>
/// <param name="OverlaySeen">Whether ReShade's overlay has been opened (<c>[ADDON] OverlayCollapsed</c> holds a value).</param>
internal sealed record ReShadeIniFacts(LogState State, string? Value, bool OverlaySeen)
{
    private static readonly string[] _offValues = ["0", "false", "off", "no"];

    /// <summary>The add-on's switch, read off <see cref="Value"/>.</summary>
    public AddonSwitch Switch => Value?.Trim() switch
    {
        null or "" => AddonSwitch.Absent,
        { } set when _offValues.Contains(set, StringComparer.OrdinalIgnoreCase) => AddonSwitch.Off,
        _ => AddonSwitch.On,
    };
}

/// <summary><c>OptiScaler.ini</c> beside the game, as the diagnosis reads it; each value null when it is not there or not one.</summary>
/// <param name="State">What reading it found.</param>
/// <param name="LogToFile"><c>[Log] LogToFile</c>.</param>
/// <param name="NeuralRendering"><c>[DlssNr] Enabled</c>.</param>
/// <param name="WorkingScale"><c>[DlssNr] WorkingScale</c>, a fraction of the output.</param>
internal sealed record OptiScalerIniFacts(LogState State, bool? LogToFile, bool? NeuralRendering, double? WorkingScale);

/// <summary><c>dlss5-feed.cfg</c> beside the game, as the diagnosis reads it.</summary>
/// <param name="State">What reading it found.</param>
/// <param name="WorkResolution"><c>work_resolution</c>, a percentage; null when it is not there or not a number.</param>
internal sealed record FeedCfgFacts(LogState State, double? WorkResolution);

/// <summary>
/// The config files beside the game the diagnosis reads (diagnosis.md, "Every log and file the tool reads"), whole, through the
/// parsers install writes them with. A file that cannot be read has no values.
/// </summary>
internal static class GameConfigs
{
    // A config file larger than this is no config of ours.
    private const int MaxBytes = 1024 * 1024;

    /// <summary><c>ReShade.ini</c> in <paramref name="folder"/>.</summary>
    public static EvidenceReading<ReShadeIniFacts> ReShadeIni(string folder) => EvidenceReading.Of(() =>
    {
        (LogState state, byte[]? bytes) = Read(folder, PlanNames.ReShadeIni);
        if (bytes is null)
        {
            return new ReShadeIniFacts(state, null, OverlaySeen: false);
        }

        var ini = IniText.Parse(bytes);
        return new ReShadeIniFacts(state, ini.Value("RenoDX.DLSS5", "NeuralUplift"), !string.IsNullOrWhiteSpace(ini.Value("ADDON", "OverlayCollapsed")));
    });

    /// <summary><c>OptiScaler.ini</c> in <paramref name="folder"/>.</summary>
    public static EvidenceReading<OptiScalerIniFacts> OptiScalerIni(string folder) => EvidenceReading.Of(() =>
    {
        (LogState state, byte[]? bytes) = Read(folder, KnownFiles.OptiScalerIni);
        if (bytes is null)
        {
            return new OptiScalerIniFacts(state, null, null, null);
        }

        var ini = IniText.Parse(bytes);
        return new OptiScalerIniFacts(state, Flag(ini.Value("Log", "LogToFile")), Flag(ini.Value("DlssNr", "Enabled")), Number(ini.Value("DlssNr", "WorkingScale")));
    });

    /// <summary><c>dlss5-feed.cfg</c> in <paramref name="folder"/>.</summary>
    public static EvidenceReading<FeedCfgFacts> FeedCfg(string folder) => EvidenceReading.Of(() =>
    {
        (LogState state, byte[]? bytes) = Read(folder, PlanNames.FeederConfig);
        string? value = bytes is null ? null : KeyValueText.Parse(bytes).Keys.LastOrDefault(pair => string.Equals(pair.Key, "work_resolution", StringComparison.OrdinalIgnoreCase)).Value;
        return new FeedCfgFacts(state, Number(value));
    });

    private static bool? Flag(string? value) => bool.TryParse(value?.Trim(), out bool flag) ? flag : null;

    // Install's reading of a number, whatever locale wrote it.
    private static double? Number(string? value) => value is null ? null : KeyValueText.Number(value.Trim());

    private static (LogState State, byte[]? Bytes) Read(string folder, string name)
    {
        FileBytes read = BoundedFile.Read(Path.Join(folder, name), MaxBytes);
        return read.State switch
        {
            FileBytesState.Read => (LogState.Read, read.Bytes),
            FileBytesState.Missing => (LogState.Missing, null),
            _ => (LogState.Unreadable, null),
        };
    }
}

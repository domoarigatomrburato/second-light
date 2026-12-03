namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A log DXVK wrote beside the game.</summary>
/// <param name="Name">Its file name (<c>game_d3d9.log</c>).</param>
/// <param name="LastWrite">Its last write time.</param>
/// <param name="Stale">Whether it is older than the install, less the slack; never without an install time.</param>
internal sealed record DxvkLog(string Name, DateTimeOffset LastWrite, bool Stale);

/// <summary>
/// DXVK's logs (diagnosis.md, "Every log and file the tool reads"): DXVK writes <c>&lt;exe-stem&gt;_&lt;module&gt;.log</c> beside the
/// game the moment it loads, so one written since the install proves the game ran on a DXVK route. Only their existence and age
/// are read.
/// </summary>
internal static class DxvkLogs
{
    // The modules DXVK names its logs after, in the order they are reported.
    private static readonly string[] _modules = ["dxgi", "d3d11", "d3d9", "d3d8"];

    /// <summary>The DXVK logs of <paramref name="executable"/> (a file name) in <paramref name="folder"/>, dated against <paramref name="installed"/>.</summary>
    public static IReadOnlyList<DxvkLog> Read(string folder, string executable, DateTimeOffset? installed)
    {
        string stem = Path.GetFileNameWithoutExtension(executable);
        return
        [
            .. _modules
                .Select(module => new FileInfo(Path.Join(folder, $"{stem}_{module}.log")))
                .Where(file => stem.Length > 0 && file.Exists)
                .Select(file => new DxvkLog(file.Name, file.LastWriteTimeUtc, installed is { } at && LogFreshness.IsStale(file.LastWriteTimeUtc, at))),
        ];
    }
}

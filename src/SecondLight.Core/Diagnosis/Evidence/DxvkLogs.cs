using SecondLight.Core.Install;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A log DXVK wrote beside the game, or one whose presence the drive could not tell.</summary>
/// <param name="Name">Its file name (<c>game_d3d9.log</c>).</param>
/// <param name="Presence">There, or unknown: a log that is surely not there is not listed.</param>
/// <param name="LastWrite">Its last write time; null when its presence is unknown.</param>
/// <param name="Age">Its age against the install; undated without an install time, or a last write time.</param>
internal sealed record DxvkLog(string Name, FilePresence Presence, DateTimeOffset? LastWrite, LogAge Age);

/// <summary>
/// DXVK's logs (diagnosis.md, "Every log and file the tool reads"): DXVK writes <c>&lt;exe-stem&gt;_&lt;module&gt;.log</c> beside the
/// game the moment it loads, so one written since the install proves the game ran on a DXVK route. Only their existence and age
/// are read.
/// </summary>
internal static class DxvkLogs
{
    /// <summary>
    /// The DXVK logs of <paramref name="executable"/> (a file name) in <paramref name="folder"/>, in the order of the modules DXVK
    /// names them after, dated against <paramref name="installed"/>.
    /// </summary>
    public static EvidenceReading<IReadOnlyList<DxvkLog>> Read(string folder, string executable, DateTimeOffset? installed) => EvidenceReading.Of<IReadOnlyList<DxvkLog>>(() =>
    {
        string stem = Path.GetFileNameWithoutExtension(executable);
        return stem.Length == 0
            ? []
            :
            [
                .. RuntimeLeftovers.DxvkLogModules
                    .Select(module => $"{stem}_{module}.log")
                    .Select(name => (Name: name, Path: Path.Join(folder, name), Presence: DrivePaths.PresenceOf(Path.Join(folder, name))))
                    .Where(log => log.Presence != FilePresence.Absent)
                    .Select(log => log.Presence == FilePresence.Present ? Dated(log.Name, File.GetLastWriteTimeUtc(log.Path), installed) : new DxvkLog(log.Name, log.Presence, null, LogAge.Undated)),
            ];
    });

    private static DxvkLog Dated(string name, DateTimeOffset lastWrite, DateTimeOffset? installed) =>
        new(name, FilePresence.Present, lastWrite, LogFreshness.Of(lastWrite, installed));
}

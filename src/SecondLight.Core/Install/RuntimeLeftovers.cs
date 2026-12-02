using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// The one removal of what an install leaves that its record cannot name (<see cref="InstallLeftovers"/>), taken out after its
/// entries by the uninstall, and by the commit of the DLSS 5 install taken back: the helper folder once empty and the logs the
/// components write while the game runs, by exact name only; then the atomic write's leftover temporary files and the folders it
/// created. Idempotent: a crash part way is finished by running it again.
/// </summary>
/// <param name="leftovers">What the install leaves.</param>
/// <param name="executables">The game's executables: DXVK names its logs after them.</param>
/// <param name="paths">Its game folder.</param>
/// <param name="installFolder">The install folder, full: where the helper folder and the logs are.</param>
/// <param name="disk">Makes the changes.</param>
/// <param name="logger">Where a log another program holds, and left, is logged.</param>
/// <param name="removed">Told each log removed, relative to the game folder.</param>
internal sealed partial class RuntimeLeftovers(InstallLeftovers leftovers, IReadOnlyList<string> executables, InstallPaths paths, string installFolder, InstallDisk disk, ILogger logger, Action<string>? removed)
{
    /// <summary>OptiScaler's own log folder, in the install folder: only its files are taken out of it.</summary>
    private const string OptiScalerLogs = "Logs";

    /// <summary>
    /// Written while the game runs, so the record cannot know them; removed by these exact names. ReShade renames the
    /// previous session's log to <c>ReShade.log1</c> when it starts again.
    /// </summary>
    private static readonly IReadOnlyList<string> _runtimeLogs =
    [
        "ReShade.log", "ReShade.log1", "dlss5-feed.log", "dlss5-feed-host.log", "dlss5-bridge.log", "OptiScaler.log", "nvngx.log", "nvngx_dlssnr.log", "nvngx_dlss.log",
    ];

    /// <summary>DXVK names its logs after the executable and the DLL: <c>&lt;stem&gt;_d3d11.log</c> and so on.</summary>
    private static readonly IReadOnlyList<string> _dxvkLogModules = [.. KnownFiles.DxvkProxies.Select(Path.GetFileNameWithoutExtension).OfType<string>()];

    /// <summary>
    /// Removes what the install leaves: with its <paramref name="runtime"/> files (not a rollback's, whose game never ran with the
    /// install), the helper folder and the logs; then the temporary files and the folders it created.
    /// </summary>
    /// <exception cref="IOException">A file or a folder could not be removed other than by a held log.</exception>
    public async Task RemoveAsync(bool runtime)
    {
        if (runtime)
        {
            await HelperFolderAsync();
            await LogsAsync();
        }

        await FolderCleanup.TemporaryFilesAsync(leftovers, paths, installFolder, disk);
        await FolderCleanup.CreatedFoldersAsync(leftovers, paths, disk, new HashSet<string>());
    }

    // The helper folder, when the install had entries inside it and it is now empty.
    private async Task HelperFolderAsync()
    {
        string helper = Path.Join(installFolder, RecordNames.HelperFolder);
        bool recorded = leftovers.Paths.Any(path => PathParts.IsAtOrBelow(helper, paths.Full(path)));
        if (recorded)
        {
            await FolderCleanup.IfEmptyAsync(helper, disk);
        }
    }

    // The components' logs by exact name (DXVK's only when DXVK was ours), and OptiScaler's files from its log folder, the folder
    // too when that empties it. A log another program holds is left.
    private async Task LogsAsync()
    {
        List<string> gone = [];
        IEnumerable<string> dxvk = leftovers.Components.Contains(ComponentIds.Dxvk, StringComparer.Ordinal)
            ? executables.SelectMany(executable => _dxvkLogModules.Select(module => $"{Path.GetFileNameWithoutExtension(executable)}_{module}.log"))
            : [];
        foreach (string name in _runtimeLogs.Concat(dxvk))
        {
            await LogFileAsync(Path.Join(installFolder, name), gone);
        }

        string logs = Path.Join(installFolder, OptiScalerLogs);
        int before = gone.Count;
        foreach (string file in DrivePaths.Files(logs).Where(file => Path.GetFileName(file).StartsWith("OptiScaler", StringComparison.OrdinalIgnoreCase)))
        {
            await LogFileAsync(file, gone);
        }

        if (gone.Count > before)
        {
            await FolderCleanup.IfEmptyAsync(logs, disk);
        }
    }

    private async Task LogFileAsync(string path, List<string> gone)
    {
        if (!File.Exists(path))
        {
            return;
        }

        string relative = paths.Relative(path);
        try
        {
            await disk.DeleteAsync(path, CancellationToken.None);
        }
        catch (FileHeldException)
        {
            LogHeld(logger, relative);
            return;
        }

        gone.Add(relative);
        removed?.Invoke(relative);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Uninstall left {Path} in place: another program holds it")]
    private static partial void LogHeld(ILogger logger, string path);
}

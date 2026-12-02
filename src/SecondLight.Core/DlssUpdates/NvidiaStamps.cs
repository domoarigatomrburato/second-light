using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Net;

namespace SecondLight.Core.DlssUpdates;

/// <summary>The versions stamped in NVIDIA's published runtimes at one SDK tag.</summary>
/// <param name="Tag">The tag the files were taken at (<c>v310.9.1</c>).</param>
/// <param name="Versions">Each family's stamped version; a family whose file failed its checks or carries no version is absent.</param>
public sealed record RuntimeStamps(string Tag, IReadOnlyDictionary<RuntimeFamily, string> Versions)
{
    /// <summary>What the build is called: the SDK, not each file's own version (<c>310.9.1 (NVIDIA SDK)</c>).</summary>
    public string Label => Tag.TrimStart('v', 'V') + " (NVIDIA SDK)";

    /// <summary>The family's stamped version; <see langword="null"/> when there is none.</summary>
    public string? VersionOf(RuntimeFamily family) => Versions.TryGetValue(family, out string? version) ? version : null;
}

/// <summary>NVIDIA's newest runtimes as one check found them.</summary>
/// <param name="Newest">The stamps at the tag NVIDIA named now; <see langword="null"/> when NVIDIA did not answer.</param>
/// <param name="Earlier">
/// When NVIDIA did not answer, the stamps an earlier check kept, with the tag they belong to ("offline: newest from an
/// earlier check"); <see langword="null"/> otherwise, or when none was kept.
/// </param>
public sealed record NewestRuntimes(RuntimeStamps? Newest, RuntimeStamps? Earlier);

/// <summary>
/// Which build of each runtime is NVIDIA's newest, by the version stamped in the published file: the run's answer from
/// <see cref="NvidiaRuntimes"/> (one tag for all three), each file fetched through the download cache past its checks
/// (NVIDIA's signature, a 64-bit DLL of 200,000 bytes or more, the 256 MiB ceiling) and its version read. The stamps are
/// kept by tag in a small file, so a later check of the same tag downloads nothing. No mirror fallback: the page promises
/// NVIDIA's newest.
/// </summary>
public sealed partial class NvidiaStamps
{
    private readonly NvidiaRuntimes _runtimes;
    private readonly ComponentFiles _files;
    private readonly KeptStampsFile _kept;
    private readonly ILogger<NvidiaStamps> _logger;

    /// <param name="runtimes">The run's list of NVIDIA's runtimes.</param>
    /// <param name="files">Fetches a build into the download cache, checked.</param>
    /// <param name="stampsFile">The full path of the file the stamps are kept in, in the per-user cache.</param>
    /// <param name="time">The clock the kept file's write retries run on.</param>
    /// <param name="logger">Where a refused file and a file that could not be kept are said.</param>
    internal NvidiaStamps(NvidiaRuntimes runtimes, ComponentFiles files, string stampsFile, TimeProvider time, ILogger<NvidiaStamps> logger)
    {
        _runtimes = runtimes;
        _files = files;
        _kept = new(stampsFile, time, logger);
        _logger = logger;
    }

    /// <summary>
    /// The stamps at NVIDIA's newest tag; with no answer from NVIDIA, no newest and the stamps kept from an earlier check.
    /// A family whose file fails its checks has no newest this time, and the reason is logged.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<NewestRuntimes> GetAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<BuildEntry> entries = await _runtimes.GetAsync(cancellationToken);
        RuntimeStamps? kept = await _kept.ReadAsync(cancellationToken);
        if (entries.Count == 0)
        {
            return new(null, kept);
        }

        string tag = entries[0].Tag;
        Dictionary<RuntimeFamily, string> versions = kept?.Tag == tag ? new(kept.Versions) : [];
        bool learned = false;
        foreach (BuildEntry entry in entries)
        {
            if (RuntimeFamilies.Of(entry.Family) is { } family && !versions.ContainsKey(family)
                && await StampAsync(entry, cancellationToken) is { } version)
            {
                versions[family] = version;
                learned = true;
            }
        }

        RuntimeStamps newest = new(tag, versions);
        if (learned)
        {
            await _kept.WriteAsync(newest, cancellationToken);
        }

        return new(newest, null);
    }

    // The version stamped in the entry's file, fetched past its checks; null, logged, when the file is refused or carries none.
    private async Task<string?> StampAsync(BuildEntry entry, CancellationToken cancellationToken)
    {
        string path;
        try
        {
            path = await _files.FetchBuildAsync(entry, entry.FileName, null, null, cancellationToken);
        }
        catch (Exception failure) when (failure is NetException or ComponentException)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                LogRefused(_logger, entry.FileName, entry.Tag, failure.Message);
            }

            return null;
        }

        string? version = await RuntimeVersions.ReadX64Async(path, cancellationToken);
        if (string.IsNullOrEmpty(version))
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                LogNoVersion(_logger, entry.FileName, entry.Tag);
            }

            return null;
        }

        return version;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "NVIDIA's {File} at {Tag} was refused, so its family has no newest this time: {Reason}")]
    private static partial void LogRefused(ILogger logger, string file, string tag, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "NVIDIA's {File} at {Tag} carries no readable version, so its family has no newest this time")]
    private static partial void LogNoVersion(ILogger logger, string file, string tag);

}

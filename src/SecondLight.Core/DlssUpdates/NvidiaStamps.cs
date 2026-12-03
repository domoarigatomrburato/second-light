using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Executables;
using SecondLight.Core.Net;

namespace SecondLight.Core.DlssUpdates;

/// <summary>The versions stamped in NVIDIA's published runtimes at one SDK tag.</summary>
/// <param name="Tag">The tag the files were taken at (<c>v310.9.1</c>).</param>
/// <param name="Versions">Each family's stamped version; a family whose file failed its checks or carries no version is absent.</param>
public sealed record RuntimeStamps(string Tag, IReadOnlyDictionary<RuntimeFamily, string> Versions)
{
    /// <summary>What the build is called: the SDK, not each file's own version (<c>310.9.1 (NVIDIA SDK)</c>).</summary>
    public string Label => NvidiaRuntimes.LabelOf(Tag);

    /// <summary>The family's stamped version; <see langword="null"/> when there is none.</summary>
    public string? VersionOf(RuntimeFamily family) => Versions.TryGetValue(family, out string? version) ? version : null;
}

/// <summary>NVIDIA's newest runtimes as one check found them.</summary>
/// <param name="Newest">The stamps at the tag NVIDIA named now; <see langword="null"/> when NVIDIA did not answer.</param>
/// <param name="Earlier">
/// When NVIDIA did not answer, or answered a tag none of whose files could be read, the stamps an earlier check kept, with the
/// tag they belong to ("offline: newest from an earlier check"); <see langword="null"/> otherwise, or when none was kept.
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
    private readonly ResolutionMemory<bool, NewestRuntimes> _answer;

    /// <param name="runtimes">The run's list of NVIDIA's runtimes.</param>
    /// <param name="files">Fetches a build into the download cache, checked.</param>
    /// <param name="stampsFile">The full path of the file the stamps are kept in, in the per-user cache.</param>
    /// <param name="time">The clock the kept file's write retries run on.</param>
    /// <param name="logger">Where a refused file and a file that could not be kept are said.</param>
    /// <param name="run">The run's token, which the one check runs under.</param>
    internal NvidiaStamps(NvidiaRuntimes runtimes, ComponentFiles files, string stampsFile, TimeProvider time, ILogger<NvidiaStamps> logger, CancellationToken run)
    {
        _answer = new(run);
        _runtimes = runtimes;
        _files = files;
        _kept = new(stampsFile, time, logger);
        _logger = logger;
    }

    /// <summary>
    /// The stamps at NVIDIA's newest tag; with no answer from NVIDIA, no newest and the stamps kept from an earlier check.
    /// A family whose file fails its checks has no newest this time, and the reason is logged.
    /// </summary>
    /// <remarks>
    /// Asked once per instance, a new run's being "check again": every later call gets the same answer, so a pass decides each
    /// game against the newest it started with. A failed or cancelled check is forgotten and asked again.
    /// </remarks>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<NewestRuntimes> GetAsync(CancellationToken cancellationToken) => _answer.GetAsync(true, ResolveAsync, cancellationToken);

    private async Task<NewestRuntimes> ResolveAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<BuildEntry> entries = await _runtimes.GetAsync(cancellationToken);
        RuntimeStamps? kept = await _kept.ReadAsync(cancellationToken);
        if (entries.Count == 0)
        {
            return new(null, kept);
        }

        string tag = entries[0].Tag;
        Dictionary<RuntimeFamily, string> versions = kept?.Tag == tag ? new(kept.Versions) : [];
        bool learned = await LearnAsync(entries, versions, cancellationToken);
        RuntimeStamps newest = new(tag, versions);
        if (learned && Covers(newest, kept))
        {
            await _kept.WriteAsync(newest, cancellationToken);
        }

        // A tag whose files all failed says nothing to compare with: the stamps an earlier check kept still do.
        return new(newest, versions.Count == 0 ? kept : null);
    }

    // Whether the stamps may replace the kept ones: the same tag, or every family the kept ones had, so a new tag's
    // partial set never takes away a family an earlier check knew.
    private static bool Covers(RuntimeStamps stamps, RuntimeStamps? kept) =>
        kept is null || kept.Tag == stamps.Tag || kept.Versions.Keys.All(stamps.Versions.ContainsKey);

    // Adds the stamps of the families missing from versions, their files fetched together; whether any was learned.
    private async Task<bool> LearnAsync(IReadOnlyList<BuildEntry> entries, Dictionary<RuntimeFamily, string> versions, CancellationToken cancellationToken)
    {
        List<Task<(RuntimeFamily Family, string? Version)>> missing = [];
        foreach (BuildEntry entry in entries)
        {
            if (RuntimeFamilies.Of(entry.Family) is { } family && !versions.ContainsKey(family))
            {
                missing.Add(StampAsync(family, entry, cancellationToken));
            }
        }

        bool learned = false;
        foreach ((RuntimeFamily family, string? version) in await Task.WhenAll(missing))
        {
            if (version is not null)
            {
                versions[family] = version;
                learned = true;
            }
        }

        return learned;
    }

    // The family's version stamped in the entry's file, fetched past its checks; null, logged, when the file is refused or carries none.
    private async Task<(RuntimeFamily Family, string? Version)> StampAsync(RuntimeFamily family, BuildEntry entry, CancellationToken cancellationToken) =>
        (family, await VersionAsync(entry, cancellationToken));

    private async Task<string?> VersionAsync(BuildEntry entry, CancellationToken cancellationToken)
    {
        string path;
        try
        {
            path = await _files.FetchBuildAsync(entry, entry.FileName, null, null, cancellationToken);
        }
        catch (Exception failure) when (failure is NetException or ComponentException or IOException or UnauthorizedAccessException)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                LogRefused(_logger, entry.FileName, entry.Tag, failure.Message);
            }

            return null;
        }

        string? version = await Executable.X64VersionAsync(path, cancellationToken);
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

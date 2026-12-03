using SecondLight.Core.Archives;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Executables;
using SecondLight.Core.Net;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// NVIDIA's files an update writes (dlss-updates.md, "Update, one game", step 6): each fetched at the tag the stamps pinned,
/// through the download cache past every check (NVIDIA's signature, a 64-bit DLL of 200,000 bytes or more, the size ceiling),
/// a cached file checked again; the stamps' own download is the one reused, never a second of the same tag.
/// </summary>
/// <param name="runtimes">The run's list of NVIDIA's runtimes, remembered, so its tag is the one the stamps read.</param>
/// <param name="files">Fetches a build into the download cache, checked.</param>
internal sealed class UpdateFiles(NvidiaRuntimes runtimes, ComponentFiles files)
{
    /// <summary>Each family's file in the cache, fetched side by side, or why one could not be had (the first in family order): nothing is written then.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<(IReadOnlyDictionary<RuntimeFamily, string> Files, DlssRefusal? Failed)> GatherAsync(IEnumerable<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        IReadOnlyList<BuildEntry> entries = await runtimes.GetAsync(cancellationToken);
        RuntimeFamily[] asked = [.. families.Distinct().Order()];
        (string? Path, DlssRefusal? Failed)[] fetched = await Task.WhenAll(asked.Select(family => FetchAsync(entries, family, cancellationToken)));
        return fetched.FirstOrDefault(file => file.Failed is not null).Failed is { } failed
            ? (new Dictionary<RuntimeFamily, string>(), failed)
            : (asked.Zip(fetched).ToDictionary(pair => pair.First, pair => pair.Second.Path!), null);
    }

    // The family's file at the pinned tag, through the cache; a family the list lacks is as if offline.
    private async Task<(string? Path, DlssRefusal? Failed)> FetchAsync(IReadOnlyList<BuildEntry> entries, RuntimeFamily family, CancellationToken cancellationToken)
    {
        if (entries.FirstOrDefault(build => RuntimeFamilies.Of(build.Family) == family) is not { } entry)
        {
            return (null, new(DlssRefusalKind.Offline, Texts.Text("DlssUpdateOffline")));
        }

        try
        {
            return (await files.FetchBuildAsync(entry, entry.FileName, null, null, cancellationToken), null);
        }
        catch (Exception failure) when (failure is NetException or ComponentException or ArchiveException or IOException or UnauthorizedAccessException)
        {
            return (null, Failed(RuntimeFamilies.FileNameOf(family), failure));
        }
    }

    // A fetch that failed: NVIDIA's signature missing or not NVIDIA's, else the download failure with its cause's first line,
    // a network failure in the words a person reads for it.
    private static DlssRefusal Failed(string name, Exception failure) => failure switch
    {
        NetException { Detail: VerificationFailedDetail { Problem: VerificationProblem.NotSigned or VerificationProblem.WrongSigner or VerificationProblem.SignatureInvalid } } =>
            new(DlssRefusalKind.Offline, Texts.Format("DlssUpdateNotSigned", name)),
        NetException net => DownloadFailed(name, NetExplanations.Explain(net)),
        _ => DownloadFailed(name, failure.Message),
    };

    // The download failure, the cause's first line.
    private static DlssRefusal DownloadFailed(string name, string cause) =>
        new(DlssRefusalKind.Offline, Texts.Format("DlssUpdateDownloadFailed", name, cause.ReplaceLineEndings("\n").Split('\n')[0].TrimEnd('.', ' ')));

    /// <summary>
    /// Step 7: each of <paramref name="replaced"/> still there with the version step 2 read; another writer may have been at it
    /// during the download. Null when every one is.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<DlssRefusal?> ChangedAsync(IReadOnlyList<GameRuntime> replaced, CancellationToken cancellationToken)
    {
        foreach (GameRuntime file in replaced)
        {
            string? now = await Executable.X64VersionAsync(file.FullPath, cancellationToken);
            if (now != file.Version)
            {
                string shown = now is null ? Texts.Text("DlssGone") : Shown(now);
                return new(DlssRefusalKind.Changed, Texts.Format("DlssUpdateChanged", file.Path, Shown(file.Version), shown));
            }
        }

        return null;
    }

    /// <summary>A version as the report shows it; "no version" for the empty one.</summary>
    public static string Shown(string version) => version.Length > 0 ? version : Texts.Text("DlssNoVersion");
}

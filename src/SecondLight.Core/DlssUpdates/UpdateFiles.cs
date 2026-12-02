using SecondLight.Core.Archives;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Mirror;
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
    /// <summary>Each family's file in the cache, or why one could not be had: nothing is written then.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<(IReadOnlyDictionary<RuntimeFamily, string> Files, DlssRefusal? Failed)> GatherAsync(IEnumerable<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        IReadOnlyList<BuildEntry> entries = await runtimes.GetAsync(cancellationToken);
        Dictionary<RuntimeFamily, string> gathered = [];
        foreach (RuntimeFamily family in families.Distinct())
        {
            if (entries.FirstOrDefault(build => RuntimeFamilies.Of(build.Family) == family) is not { } entry)
            {
                return (gathered, new(DlssRefusalKind.Offline, Texts.Text("DlssUpdateOffline")));
            }

            (string? path, DlssRefusal? failed) = await FetchAsync(entry, RuntimeFamilies.FileNameOf(family), cancellationToken);
            if (failed is not null)
            {
                return (gathered, failed);
            }

            gathered[family] = path!;
        }

        return (gathered, null);
    }

    private async Task<(string? Path, DlssRefusal? Failed)> FetchAsync(BuildEntry entry, string name, CancellationToken cancellationToken)
    {
        try
        {
            return (await files.FetchBuildAsync(entry, entry.FileName, null, null, cancellationToken), null);
        }
        catch (NetException failure) when (failure.Kind == NetErrorKind.VerificationFailed)
        {
            return (null, new(DlssRefusalKind.Offline, Texts.Format("DlssUpdateNotSigned", name)));
        }
        catch (Exception failure) when (failure is NetException or ComponentException or ArchiveException or IOException or UnauthorizedAccessException)
        {
            return (null, new(DlssRefusalKind.Offline, Texts.Format("DlssUpdateDownloadFailed", name, FirstLine(failure.Message))));
        }
    }

    private static string FirstLine(string message) => message.ReplaceLineEndings("\n").Split('\n')[0].TrimEnd('.', ' ');

    /// <summary>
    /// Step 7: each of <paramref name="replaced"/> still there with the version step 2 read; another writer may have been at it
    /// during the download. Null when every one is.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<DlssRefusal?> ChangedAsync(IReadOnlyList<GameRuntime> replaced, CancellationToken cancellationToken)
    {
        foreach (GameRuntime file in replaced)
        {
            string? now = await RuntimeVersions.ReadX64Async(file.FullPath, cancellationToken);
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

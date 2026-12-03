using System.Net;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Net;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Components.Sources;

/// <summary>
/// The components published as a branch rather than as releases: LumeniteFX's <c>mainline</c>,
/// VORT's <c>main</c>, ReShade's <c>slim</c> shader headers. Each branch is resolved to its head
/// commit by the API (kept like any API answer), that commit's files are downloaded and cached by
/// commit, and the commit is the version recorded. Without a commit nothing is downloaded: a moving
/// branch is never installed with no record of what it was.
/// </summary>
internal sealed class BranchSnapshots(NetClient client, TimeProvider time, ILogger logger, CancellationToken run)
{
    /// <summary>The four includes LumeniteFX's kernel needs.</summary>
    public static readonly string[] LumeniteIncludes =
        ["lumenite_Projections.fxh", "lumenite_Helpers.fxh", "lumenite_Compute.fxh", "lumenite_ColorManagement.fxh"];

    /// <summary>LumeniteFX's kernel, the feeder's provider 3, as its archive holds it.</summary>
    public const string LumeniteKernel = "Shaders/lumenite_Kernel.fx";

    /// <summary>LumeniteFX's texture, as its archive holds it.</summary>
    public const string LumeniteTexture = "Textures/lumenite_bluenoise256.png";

    /// <summary>VORT's motion shader, as its archive holds it.</summary>
    public const string VortMotion = "Shaders/vort_Motion.fx";

    /// <summary>The archive's folder holding VORT's includes, which only the download names.</summary>
    public const string VortIncludes = "Shaders/Includes";

    /// <summary>VORT's texture, as its archive holds it.</summary>
    public const string VortTexture = "Textures/vort_BlueNoise.png";

    /// <summary>The headers the feeder's and the standalone add-on's shaders include.</summary>
    public static readonly string[] Headers = ["ReShade.fxh", "ReShadeUI.fxh", "DrawText.fxh"];

    // One head per repository and branch for the run.
    private readonly ResolutionMemory<(GitHubRepository Repo, string Branch), (string Commit, ReleaseSource Source)> _heads = new(run);

    /// <summary>LumeniteFX at the head of <c>mainline</c>: <c>lumenite_Kernel.fx</c>, its includes and its texture.</summary>
    public Task<ComponentRelease> LumeniteAsync(CancellationToken cancellationToken) =>
        ArchiveAsync(
            ComponentIds.Lumenite,
            "mainline",
            [new(LumeniteKernel), .. LumeniteIncludes.Select(include => new ExpectedFile(include)), new(LumeniteTexture)],
            cancellationToken);

    /// <summary>VORT at the head of <c>main</c>: <c>vort_Motion.fx</c>, its includes under <c>Shaders/Includes</c>, its texture.</summary>
    public Task<ComponentRelease> VortAsync(CancellationToken cancellationToken) =>
        ArchiveAsync(
            ComponentIds.Vort,
            "main",
            [new(VortMotion), new(VortTexture)],
            cancellationToken);

    /// <summary>The three shader headers at the head of <c>slim</c>, as raw files of that commit.</summary>
    public Task<ComponentRelease> HeadersAsync(CancellationToken cancellationToken) =>
        SnapshotAsync(
            ComponentIds.ShaderHeaders,
            "slim",
            (entry, commit) =>
            {
                NoVerification check = entry.Unchecked();
                return [.. Headers.Select(name => new ComponentDownload(name, entry.Repository.RawFile(commit, "Shaders/" + name), check))];
            },
            [.. Headers.Select(name => new ExpectedFile(name))],
            cancellationToken);

    /// <summary>The name component <paramref name="id"/>'s commit archive is kept under in the download cache, any commit.</summary>
    public static string KeptArchive(string id) => ArchiveName(ComponentCatalog.Of(id).Repository, "*");

    private static string ArchiveName(GitHubRepository repo, string commit) => $"{repo.Name}-{commit}.zip";

    private Task<ComponentRelease> ArchiveAsync(string id, string branch, IReadOnlyList<ExpectedFile> files, CancellationToken cancellationToken) =>
        SnapshotAsync(
            id,
            branch,
            (entry, commit) => [new(ArchiveName(entry.Repository, commit), entry.Repository.CommitArchive(commit), entry.Unchecked())],
            files,
            cancellationToken);

    // The component at the branch's head commit, with the downloads that commit gives.
    private async Task<ComponentRelease> SnapshotAsync(
        string id,
        string branch,
        Func<CatalogEntry, string, IReadOnlyList<ComponentDownload>> downloads,
        IReadOnlyList<ExpectedFile> files,
        CancellationToken cancellationToken)
    {
        CatalogEntry entry = ComponentCatalog.Of(id);
        (string commit, ReleaseSource source) = await HeadAsync(entry.Repository, branch, cancellationToken);
        return new(entry, new(commit), downloads(entry, commit), files, source);
    }

    private Task<(string Commit, ReleaseSource Source)> HeadAsync(GitHubRepository repo, string branch, CancellationToken cancellationToken) =>
        _heads.GetAsync((repo, branch), token => ReadHeadAsync(repo, branch, token), cancellationToken);

    // The branch's head commit from the API, fresh or kept from an earlier run; a refusal is never covered.
    private async Task<(string Commit, ReleaseSource Source)> ReadHeadAsync(GitHubRepository repo, string branch, CancellationToken cancellationToken)
    {
        Uri api = repo.BranchHead(branch);
        TextAnswer answer;
        try
        {
            answer = await client.GetTextAsync(api, ComponentHosts.Allowlist, ReleaseResolver.ApiRequest, cancellationToken);
        }
        catch (NetException failure) when (!failure.IsRefusal)
        {
            throw Unavailable(repo, branch, failure.Message, failure);
        }

        if (answer.StatusCode != HttpStatusCode.OK)
        {
            throw Unavailable(repo, branch, $"HTTP {(int)answer.StatusCode}", null);
        }

        string commit = ReleaseJson.Commit(api, answer.Body);
        return (commit, ReleaseResolver.SourceOf(api, answer, time.GetUtcNow(), logger));
    }

    private static ComponentException Unavailable(GitHubRepository repo, string branch, string why, Exception? cause) =>
        new(ComponentFailure.BranchUnavailable, Texts.Format("ComponentBranchUnavailable", repo, branch, why), cause);
}

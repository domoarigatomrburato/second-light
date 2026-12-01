using System.Text.RegularExpressions;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Graphics;
using SecondLight.Core.Net;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Components.Sources;

/// <summary>
/// The components found in a release list or under a pinned tag: GITC-Uplift (the newest of the 10
/// newest releases that carries its zip), RTX40MFG-Unlock (its pinned tag, then the newest release of
/// the same shape), Ultimate ASI Loader and the Remix runtime (each its pinned tag only).
/// </summary>
internal sealed partial class ListedComponents(GitHubReleases releases)
{
    /// <summary>How many of GITC-Uplift's newest releases are searched for its zip.</summary>
    public const int UpliftReleases = 10;

    /// <summary>How many of the MFG unlock's newest releases are searched when its pinned tag carries no zip.</summary>
    public const int MfgReleases = 20;

    public const string AsiLoaderAsset = "Ultimate-ASI-Loader_x64.zip";

    /// <summary>The RTX40MFG-Unlock release asked for by its tag first: the one this route was last run against.</summary>
    internal const string MfgPin = "v1.2.1";

    /// <summary>The Ultimate ASI Loader release used; v10 exists and nobody has run it with this route yet.</summary>
    internal const string AsiLoaderPin = "v9.7.4";

    /// <summary>
    /// The Remix runtime release used: the fork's one neural-rendering build. Its other releases
    /// (another project's pre-releases and zips) would be <c>/latest</c> if one were published.
    /// </summary>
    internal const string RemixRuntimePin = "dlssnr-v1";

    /// <summary>GITC-Uplift's 64-bit add-on.</summary>
    internal const string UpliftAddon64 = "gitc-uplift.addon64";

    /// <summary>GITC-Uplift's 32-bit add-on.</summary>
    internal const string UpliftAddon32 = "gitc-uplift.addon32";

    /// <summary>GITC-Uplift's helper.</summary>
    internal const string UpliftHelper = "gitc-uplift-helper64.exe";

    /// <summary>GITC-Uplift's shader.</summary>
    internal const string UpliftShader = "Uplift.fx";

    /// <summary>GITC-Uplift's mask shader.</summary>
    internal const string UpliftMaskShader = "UpliftMask.fx";

    private const string MfgPrefix = "universal-rtx-40-mfg-unlock";

    /// <summary>The files the pinned Remix runtime release carries, by name: the runtime and its NGX loader, which go into the <c>.trex</c>.</summary>
    internal static readonly IReadOnlyList<string> RemixRuntimeFiles = [KnownFiles.D3d9, KnownFiles.RemixNgx];

    /// <summary>GITC-Uplift's shaders, which its add-on compiles.</summary>
    internal static readonly IReadOnlyList<string> UpliftShaders = [UpliftShader, UpliftMaskShader];

    private static readonly ExpectedFile[] _upliftLayout =
        [.. new[] { UpliftAddon64, UpliftAddon32, UpliftHelper }.Concat(UpliftShaders).Select(name => new ExpectedFile(name))];

    /// <summary>The files an RTX40MFG-Unlock release carries, by name.</summary>
    internal static readonly IReadOnlyList<string> MfgFiles = ["RTX40MFGCore.dll", "RTX40MFG.asi", "RTX40MFG-UI.addon64"];

    private static readonly ExpectedFile[] _mfgLayout = [.. MfgFiles.Select(name => new ExpectedFile(name))];

    /// <summary>
    /// The newest release, drafts and pre-releases dropped, that carries <c>GITC-Uplift-&lt;version&gt;.zip</c>,
    /// checked against its <c>SHA256SUMS.txt</c>. There is no fallback to a zip already in the cache:
    /// the reference installed that one unchecked, and known sums that cannot be read stop the install.
    /// </summary>
    public async Task<ComponentRelease> UpliftAsync(CancellationToken cancellationToken)
    {
        ReleaseListAnswer list = await releases.GetListAsync(ComponentCatalog.Of(ComponentIds.Uplift).Repository, UpliftReleases, cancellationToken);
        return ReleaseAssets.FirstPublishedCarrying(
            ComponentIds.Uplift,
            list,
            release => release.Assets.FirstOrDefault(asset => UpliftZip().IsMatch(asset.Name)),
            "GITC-Uplift-<version>.zip",
            _upliftLayout);
    }

    /// <summary>The pinned tag first; then the newest release carrying the universal zip. A release of another shape is passed over.</summary>
    public async Task<ComponentRelease> MfgAsync(CancellationToken cancellationToken)
    {
        GitHubRepository repository = ComponentCatalog.Of(ComponentIds.Mfg).Repository;
        if (await releases.GetByTagAsync(repository, MfgPin, cancellationToken) is { } pinned
            && MfgZip(pinned.Release) is { } pinnedZip)
        {
            return ReleaseAssets.Of(ComponentIds.Mfg, pinned, [pinnedZip], _mfgLayout);
        }

        ReleaseListAnswer list = await releases.GetListAsync(repository, MfgReleases, cancellationToken);
        return ReleaseAssets.FirstPublishedCarrying(ComponentIds.Mfg, list, MfgZip, "Universal-RTX-40-MFG-Unlock-<version>.zip", _mfgLayout);
    }

    /// <summary>The pinned tag's 64-bit zip, holding the loader as <c>dinput8.dll</c>.</summary>
    public async Task<ComponentRelease> AsiLoaderAsync(CancellationToken cancellationToken)
    {
        ReleaseAnswer pinned = await PinnedAsync(ComponentCatalog.Of(ComponentIds.AsiLoader).Repository, AsiLoaderPin, cancellationToken);
        return ReleaseAssets.ByName(ComponentIds.AsiLoader, pinned, [AsiLoaderAsset], [new(KnownFiles.Dinput8)]);
    }

    /// <summary>
    /// The pinned tag's two runtime files, checked against its sums file when it carries one; with no
    /// release data, each by the tag's own download address, checked by its magic bytes only.
    /// </summary>
    /// <exception cref="ComponentException">The tag is not on GitHub, or its release lacks one of the files: it changed its layout.</exception>
    public async Task<ComponentRelease> RemixRuntimeAsync(CancellationToken cancellationToken)
    {
        GitHubRepository repository = ComponentCatalog.Of(ComponentIds.RemixRuntime).Repository;
        ReleaseAnswer pinned;
        try
        {
            pinned = await PinnedAsync(repository, RemixRuntimePin, cancellationToken);
        }
        catch (NetException failure) when (!failure.IsRefusal)
        {
            // Neither the API, a kept answer nor the pages answered: the tag's own download addresses, with no digest known.
            return ReleaseAssets.ByDownload(
                ComponentIds.RemixRuntime,
                new(RemixRuntimePin),
                name => repository.ReleaseDownload(RemixRuntimePin, name),
                RemixRuntimeFiles);
        }

        return ReleaseAssets.ByName(ComponentIds.RemixRuntime, pinned, RemixRuntimeFiles, [.. RemixRuntimeFiles.Select(name => new ExpectedFile(name))]);
    }

    /// <summary>The release tagged <paramref name="tag"/>, the one this tool places.</summary>
    /// <exception cref="ComponentException">GitHub has no release under the tag.</exception>
    private async Task<ReleaseAnswer> PinnedAsync(GitHubRepository repository, string tag, CancellationToken cancellationToken) =>
        await releases.GetByTagAsync(repository, tag, cancellationToken)
            ?? throw new ComponentException(ComponentFailure.NoRelease, Texts.Format("ComponentNoTag", repository, tag));

    private static GitHubAsset? MfgZip(GitHubRelease release) =>
        release.Assets.FirstOrDefault(asset =>
            asset.Name.StartsWith(MfgPrefix, StringComparison.OrdinalIgnoreCase) && asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"^GITC-Uplift-v?\d[\w.\-]*\.zip$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UpliftZip();
}

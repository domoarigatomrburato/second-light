using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;

namespace SecondLight.Core.Components.Sources;

/// <summary>
/// The components taken from a repository's newest release: dlss5-bridge, neural-upstream, DXVK,
/// REFramework. Those taken by asset name have GitHub's
/// <c>latest/download</c> redirect as their last resort, when neither the API, a kept answer nor
/// the pages could answer.
/// </summary>
internal sealed class ReleaseComponents(GitHubReleases releases)
{
    /// <summary>The upstream add-on's name, which is load-bearing: the NGX hook only serves a module whose path holds <c>nvngx.dll</c>.</summary>
    public const string UpstreamAsset = "nvngx.dll.addon64";

    /// <summary>DXVK's archive as the tool takes it: each of its DLLs under the folder of each architecture.</summary>
    public static IReadOnlyList<ExpectedFile> DxvkLayout { get; } =
        [.. new[] { Bitness.Bits64, Bitness.Bits32 }.SelectMany(bitness => KnownFiles.DxvkProxies.Select(name => new ExpectedFile(DxvkFile(bitness, name))))];

    /// <summary>The path of DXVK's <paramref name="name"/> for <paramref name="bitness"/> in its archive (<c>x64/d3d11.dll</c>).</summary>
    public static string DxvkFile(Bitness bitness, string name) => (bitness == Bitness.Bits32 ? "x32/" : "x64/") + name;

    /// <summary>The first <c>.addon64</c> of the newest release, placed as <see cref="KnownFiles.BridgeAddon"/>.</summary>
    public async Task<ComponentRelease> BridgeAsync(CancellationToken cancellationToken)
    {
        ReleaseAnswer latest = await ReleaseAssets.LatestAsync(releases, ComponentIds.Bridge, cancellationToken);
        GitHubAsset addon = ReleaseAssets.First(
            ComponentIds.Bridge,
            latest.Release,
            asset => asset.Name.EndsWith(".addon64", StringComparison.OrdinalIgnoreCase),
            ".addon64");
        return ReleaseAssets.Of(ComponentIds.Bridge, latest, [addon], [new(addon.Name) { PlacedAs = KnownFiles.BridgeAddon }]);
    }

    /// <summary>The add-on from the newest release; with no release data, by GitHub's <c>latest/download</c> redirect.</summary>
    /// <exception cref="ComponentException">The release lacks it: it is of another shape.</exception>
    public async Task<ComponentRelease> UpstreamAsync(CancellationToken cancellationToken) =>
        await ReleaseAssets.LatestOrNoneAsync(releases, ComponentIds.Upstream, cancellationToken) is { } latest
            ? ReleaseAssets.ByName(ComponentIds.Upstream, latest, [UpstreamAsset], [new(UpstreamAsset)])
            : ReleaseAssets.ByLatestRedirect(ComponentIds.Upstream, [UpstreamAsset]);

    /// <summary>The first <c>dxvk-*.tar.gz</c> that is not the <c>native</c> (Linux) build.</summary>
    public async Task<ComponentRelease> DxvkAsync(CancellationToken cancellationToken)
    {
        ReleaseAnswer latest = await ReleaseAssets.LatestAsync(releases, ComponentIds.Dxvk, cancellationToken);
        GitHubAsset archive = ReleaseAssets.First(
            ComponentIds.Dxvk,
            latest.Release,
            asset => asset.Name.StartsWith("dxvk-", StringComparison.OrdinalIgnoreCase)
                && asset.Name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
                && !asset.Name.Contains("native", StringComparison.OrdinalIgnoreCase),
            "dxvk-<version>.tar.gz");
        return ReleaseAssets.Of(ComponentIds.Dxvk, latest, [archive], DxvkLayout);
    }

    /// <summary>The nightly repository's <c>REFramework.zip</c>, holding its one <c>dinput8.dll</c>.</summary>
    public async Task<ComponentRelease> ReframeworkAsync(CancellationToken cancellationToken)
    {
        ReleaseAnswer latest = await ReleaseAssets.LatestAsync(releases, ComponentIds.Reframework, cancellationToken);
        return ReleaseAssets.ByName(ComponentIds.Reframework, latest, ["REFramework.zip"], [new(KnownFiles.Dinput8)]);
    }
}

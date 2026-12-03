using System.Collections.Frozen;
using SecondLight.Core.Graphics;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Routes;

/// <summary>A runtime file found, and whether it lies under a folder the upscaler search skips.</summary>
internal sealed record RuntimeHit(string Path, bool UnderUpscalerSkip)
{
    public string Name => System.IO.Path.GetFileName(Path);
}

/// <summary>The files a walk found, and whether its folder budget ended it with folders left unlisted, so more may exist.</summary>
internal sealed record RuntimeSearch(List<RuntimeHit> Hits, bool StoppedEarly);

/// <summary>The files found directly in the folders beside the executable, and those the walk of the game folder found besides.</summary>
internal sealed record BesideSearch(List<RuntimeHit> Beside, List<RuntimeHit> Walked, bool StoppedEarly);

/// <summary>
/// The bounded walk of a game folder for runtime DLLs by name: breadth first, children in name
/// order, links not followed, the asset-only folders skipped. Games keep DLSS deeper than beside the
/// executable (Unreal under <c>Engine\Plugins\...\ThirdParty\Win64</c>, CryEngine under <c>Bin\Win64Shared</c>).
/// </summary>
internal static class RuntimeWalk
{
    // Bounds, from the reference's walk: nine levels below the game folder and 6000 folders listed.
    private static readonly WalkBounds _bounds = new(MaxDepth: 9, MaxFolders: 6000);

    /// <summary>
    /// Asset-only folders, which both game walks skip: they never hold DLLs and can hold hundreds of
    /// thousands of files.
    /// </summary>
    public static readonly IReadOnlyList<string> AssetFolders =
    [
        "content", "paks", "saved", "logs", "movies", "sounds", "music", "videos", "localization", "shadercache",
        "derivedcache", "cache", "textures", "maps", "levels", "audio", "data", "assets", "mods", "screenshots",
        "steamapps", "redist", "_commonredist",
    ];

    // The asset folders and this walk's own; any folder starting with '.' is skipped as well.
    private static readonly FrozenSet<string> _skipped = KnownFiles.Set([.. AssetFolders, RecordNames.HelperFolder, "reshade-shaders"]);

    // A skipped folder is skipped for its size, not because no runtime can be under it: NBA 2K27 keeps
    // Streamline in data\streamline (#119). So a skipped folder is entered when one of its children
    // bears one of these names, and inside it only those children are followed.
    private static readonly FrozenSet<string> _runtimeHomes = KnownFiles.Set(
        "streamline", "dlss", "nvidia", "ngx", "nvngx", "binaries", "plugins", "win64", "x64", "bin");

    // OptiScaler's own package carries its bundled FSR and XeSS: never the game's upscaler.
    private static readonly FrozenSet<string> _upscalerSkipped = KnownFiles.Set("optiscaler", "licenses");

    /// <summary>
    /// The files whose name <paramref name="matches"/> directly in each of the <paramref name="beside"/> folders, one folder reached
    /// two ways looked in once, then those the walk of <paramref name="root"/> finds outside them.
    /// </summary>
    public static BesideSearch SearchBeside(
        string root, IReadOnlyList<string> beside, Func<string, bool> matches, SharedListings listings, PathResolver resolver, CancellationToken cancellationToken)
    {
        List<RuntimeHit> near =
        [
            .. beside.DistinctBy(resolver.Of, StringComparer.OrdinalIgnoreCase)
                .SelectMany(folder => listings.Files(folder, cancellationToken))
                .Where(path => matches(Path.GetFileName(path)))
                .Select(path => new RuntimeHit(path, UnderUpscalerSkip: false)),
        ];
        RuntimeSearch walk = Search(root, matches, beside, listings, cancellationToken);
        return new(near, walk.Hits, walk.StoppedEarly);
    }

    /// <summary>
    /// The files under <paramref name="root"/> whose name <paramref name="matches"/>, leaving out the files directly in
    /// <paramref name="listed"/> (already looked at), though their subfolders are walked; and whether the folder budget, not
    /// the tree, ended the walk.
    /// </summary>
    public static RuntimeSearch Search(string root, Func<string, bool> matches, IReadOnlyList<string> listed, SharedListings listings, CancellationToken cancellationToken)
    {
        FrozenSet<string> seen = KnownFiles.Set(listed.Select(PathParts.FullFolder));
        WalkResult<string> walk = FolderWalk.Run(
            root,
            _bounds,
            folder => Listing(folder, seen, listings, cancellationToken),
            (parent, depth, child) => Enters(parent, depth, child, listings, cancellationToken),
            path => matches(Path.GetFileName(path)),
            cancellationToken);
        return new([.. walk.Matches.Select(path => new RuntimeHit(path, UnderUpscalerSkip(root, path)))], walk.StoppedEarly);
    }

    private static WalkListing<string> Listing(string folder, FrozenSet<string> seen, SharedListings listings, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> files = seen.Contains(PathParts.FullFolder(folder)) ? [] : listings.Files(folder, cancellationToken);
        return new(files, listings.RealFolders(folder, cancellationToken));
    }

    // Below the root, a skipped folder was entered only for its runtime homes, and inside it only they are followed.
    private static bool Enters(string parent, int parentDepth, string child, SharedListings listings, CancellationToken cancellationToken)
    {
        string name = Path.GetFileName(child);
        bool narrow = parentDepth > 0 && _skipped.Contains(Path.GetFileName(parent));
        return narrow
            ? _runtimeHomes.Contains(name)
            : !name.StartsWith('.', StringComparison.Ordinal) && (!_skipped.Contains(name) || HoldsRuntimeHome(child, listings, cancellationToken));
    }

    private static bool HoldsRuntimeHome(string folder, SharedListings listings, CancellationToken cancellationToken) =>
        listings.RealFolders(folder, cancellationToken).Any(child => _runtimeHomes.Contains(Path.GetFileName(child)));

    private static bool UnderUpscalerSkip(string root, string file) =>
        PathParts.RelativeParts(root, Path.GetDirectoryName(file)!)?.Any(_upscalerSkipped.Contains) == true;
}

using SecondLight.Core.Archives;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Net;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install.Plans;

/// <summary>One file of a component's package.</summary>
/// <param name="Path">Its path inside the package, with <c>/</c> between folders.</param>
/// <param name="Size">Its size, as a listing declares it; null for a gathered file, whose facts come from hashing it.</param>
/// <param name="Cached">Its full path in the download cache once gathered; null when only a listing names it.</param>
internal sealed record PackageMember(string Path, long? Size, string? Cached);

/// <summary>Where the files of a pattern's package are known from: the gather, or the listing of a download an earlier install kept.</summary>
internal interface IPackageMembers
{
    /// <summary>The files of component <paramref name="id"/>'s package; null when they are not known, which keeps its patterns.</summary>
    /// <exception cref="InvalidOperationException">The component was not gathered: the plan asks for what its route does not install.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    Task<IReadOnlyList<PackageMember>?> MembersAsync(string id, CancellationToken cancellationToken);
}

/// <summary>
/// The components a plan places by pattern, each with the readable name of its download in the cache (<c>*</c> and <c>?</c>, any
/// case), which the preview lists when an earlier install kept it. One row per component; a route that places a package by
/// pattern adds its row here.
/// </summary>
internal static class PatternComponents
{
    /// <summary>Each pattern component's kept download, by component id.</summary>
    public static IReadOnlyDictionary<string, string> KeptDownloads { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // VORT's commit archive, whose includes only the download names.
        [ComponentIds.Vort] = BranchSnapshots.KeptArchive(ComponentIds.Vort),
    };
}

/// <summary>
/// The preview's package files: each pattern component's newest download the cache keeps, listed without unpacking it; nothing
/// is fetched or written. A component with none kept, a 7z (never listed), or a listing refused keeps its pattern. One serves
/// one expansion: each component's listing is read once, however many patterns ask for it.
/// </summary>
/// <param name="cache">The download cache.</param>
/// <param name="keptDownloads">Each pattern component's kept download, by id: <see cref="PatternComponents.KeptDownloads"/>.</param>
internal sealed class KeptPackages(DownloadCache cache, IReadOnlyDictionary<string, string> keptDownloads) : IPackageMembers
{
    private readonly Dictionary<string, IReadOnlyList<PackageMember>?> _listed = [with(StringComparer.Ordinal)];

    public async Task<IReadOnlyList<PackageMember>?> MembersAsync(string id, CancellationToken cancellationToken)
    {
        if (!_listed.TryGetValue(id, out IReadOnlyList<PackageMember>? members))
        {
            members = await ListAsync(id, cancellationToken);
            _listed.Add(id, members);
        }

        return members;
    }

    private async Task<IReadOnlyList<PackageMember>?> ListAsync(string id, CancellationToken cancellationToken)
    {
        if (!keptDownloads.TryGetValue(id, out string? name))
        {
            return null;
        }

        try
        {
            return cache.NewestKept(name) is not { } archive ? null : [.. (await ArchiveExtractor.ListAsync(archive, null, cancellationToken)).Select(member => new PackageMember(member.Path, member.Size, null))];
        }
        catch (Exception e) when (ComponentFailures.IsSourceFailure(e) || e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>
/// The step between the gather and the transaction (and, for the preview, between the plan and phase 1): every
/// <see cref="PlacePattern"/> whose package is known becomes a <see cref="PlaceFile"/> for each file it matches, in the package's
/// order; gathered files are hashed here, listed ones stay <see cref="PendingSource"/> with their declared size. A pattern whose
/// package is not known, or that matches none of its files, stays: the preview shows its line, and after the gather the check
/// refuses it (<see cref="GatheredCheck.CheckGatheredAsync"/>).
/// </summary>
internal static class PatternExpansion
{
    /// <summary><paramref name="plan"/> with its patterns made files where <paramref name="packages"/> knows them.</summary>
    /// <exception cref="InvalidOperationException">A pattern's component was not gathered.</exception>
    /// <exception cref="FileNotFoundException">A gathered file is gone from the cache.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<InstallPlan> ExpandAsync(InstallPlan plan, IPackageMembers packages, CancellationToken cancellationToken)
    {
        List<PlanGroup> groups = [];
        foreach (PlanGroup group in plan.Groups)
        {
            List<PlanStep> steps = [];
            foreach (PlanStep step in group.Steps)
            {
                steps.AddRange(step is PlacePattern pattern ? await StepsAsync(pattern, packages, cancellationToken) : [step]);
            }

            groups.Add(group with { Steps = steps });
        }

        return plan with { Groups = groups };
    }

    // The files of the pattern's package it matches; the pattern itself while the package is not known.
    private static async Task<IReadOnlyList<PlanStep>> StepsAsync(PlacePattern pattern, IPackageMembers packages, CancellationToken cancellationToken)
    {
        if (await packages.MembersAsync(pattern.Component, cancellationToken) is not { } members)
        {
            return [pattern];
        }

        List<PlanStep> placed = [];
        foreach ((PackageMember member, string relative) in Matched(pattern, members))
        {
            string path = FolderSurvey.Join(pattern.Folder, relative);
            placed.Add(member.Cached is { } cached
                ? new PlaceFile(path, EntryClass.Component, await BuildFetch.FactsAsync(null, cached, cancellationToken), new CachedSource(cached))
                : new PlaceFile(path, EntryClass.Component, PendingSource.Facts with { Size = member.Size ?? 0 }, PendingSource.Instance));
        }

        return placed.Count > 0 ? placed : [pattern];
    }

    // Each member below the pattern's member folder that the pattern places, with the path below its folder it goes to.
    private static IEnumerable<(PackageMember Member, string Relative)> Matched(PlacePattern pattern, IReadOnlyList<PackageMember> members)
    {
        string? root = pattern.MemberFolder.Length == 0 ? "" : FolderOf(pattern.MemberFolder, members);
        return root is null
            ? []
            : members
                .Where(member => member.Path.Length > root.Length && member.Path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                .Select(member => (Member: member, Placed: pattern.PlacedAs(member.Path[root.Length..])))
                .Where(found => found.Placed is not null)
                .Select(found => (found.Member, found.Placed!));
    }

    // The package's folder ending in the member folder nearest the root, with its trailing '/'; null when there is none.
    private static string? FolderOf(string memberFolder, IReadOnlyList<PackageMember> members)
    {
        string wanted = memberFolder.Trim('/') + "/";
        return members
            .Select(member => member.Path)
            .SelectMany(Folders)
            .Where(folder => ComponentLayout.Ends(folder, wanted))
            .OrderBy(folder => folder.Length)
            .FirstOrDefault();
    }

    // Every folder a member's path runs through, each with its trailing '/'.
    private static IEnumerable<string> Folders(string path)
    {
        for (int slash = path.IndexOf('/', StringComparison.Ordinal); slash >= 0; slash = path.IndexOf('/', slash + 1, StringComparison.Ordinal))
        {
            yield return path[..(slash + 1)];
        }
    }
}

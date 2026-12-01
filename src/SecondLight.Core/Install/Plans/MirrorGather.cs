using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The builds a gather takes from the mirror's own families: the <c>renodx-dlss5</c> add-on, ShortFuse's <c>renodx-dlss</c>
/// add-on and the card's <c>nvngx_dlssnr.dll</c>.
/// </summary>
/// <param name="fetch">Fetches and records each build.</param>
/// <param name="request">The route, the game and the card.</param>
/// <param name="read">The settings as the route reads them.</param>
/// <param name="cancellation">The gather's token.</param>
internal sealed class MirrorGather(BuildFetch fetch, GatherRequest request, RouteSettings read, CancellationToken cancellation)
{
    private GatheredFiles Gathered => fetch.Gathered;

    /// <summary>The person's own add-on at <paramref name="own"/>, recorded as their own file.</summary>
    public Task OwnRenodxAsync(string own) => fetch.AddOwnAsync(ComponentIds.Renodx, KnownFiles.RenodxAddon, own);

    /// <summary>
    /// The build the pins and the person's label decided (<paramref name="decision"/>, <paramref name="picked"/> from
    /// <paramref name="catalog"/>), with the pin's evidence as a note.
    /// </summary>
    public async Task RenodxAsync(RenodxDecision decision, PickedBuild picked, BuildCatalog catalog)
    {
        Gathered.Note(picked.WantedMissing ? null : decision.Evidence);
        await fetch.AddPickedAsync(picked, catalog, KnownFiles.RenodxAddon, read.RenodxLabel);
    }

    /// <summary>
    /// On the renodx route, ShortFuse's add-on: always the newest build (<paramref name="picked"/>), with no choice. The
    /// <c>renodx-dlss5</c> build setting is Krish's and is not read here, and Krish's pins are not ShortFuse's.
    /// </summary>
    public Task ShortFuseAsync(PickedBuild picked, BuildCatalog catalog) => fetch.AddPickedAsync(picked, catalog, KnownFiles.ShortFuseAddon, null);

    /// <summary>
    /// The card's build (gpu.md) among <paramref name="catalog"/>'s, each candidate read and checked before one is chosen; none usable stops the install. On
    /// Auto, a pinned build whose architectures exclude the card is skipped before it is downloaded, unless the person
    /// places a mismatch.
    /// </summary>
    public async Task DlssnrAsync(BuildCatalog catalog)
    {
        DlssnrCandidates candidates = DlssnrBuilds.Candidates(catalog, request.Facts.Gpu?.Card?.Sm, read.DlssnrLabel);
        Dictionary<BuildEntry, string> paths = [];
        DlssnrChosen chosen = await ChooseAsync(candidates, catalog, paths);
        await RecordAsync(chosen, catalog, candidates.WantedMissing, paths[chosen.Entry]);
    }

    // The choice among the candidates, each fetched one's path kept in paths; a refusal stops the install with its own message.
    private async Task<DlssnrChosen> ChooseAsync(DlssnrCandidates candidates, BuildCatalog catalog, Dictionary<BuildEntry, string> paths)
    {
        bool skipExcluded = !candidates.Pinned && !request.PlaceMismatch;
        DlssnrOutcome outcome = await DlssnrBuilds.ChooseAsync(
            candidates,
            request.Facts.Gpu?.Card,
            request.PlaceMismatch,
            (entry, _) => ArchitecturesAsync(entry, catalog, skipExcluded, paths),
            cancellation);
        return outcome as DlssnrChosen ?? throw new ComponentException(ComponentFailure.NoUsableBuild, ((DlssnrRefused)outcome).Message);
    }

    // A candidate's architectures: a pinned build's from its pin when the pin excludes the card (no download), else read from
    // the file fetched and checked, its path kept.
    private async Task<IReadOnlySet<int>> ArchitecturesAsync(BuildEntry entry, BuildCatalog catalog, bool skipExcluded, Dictionary<BuildEntry, string> paths)
    {
        if (skipExcluded && DlssnrPins.Of(entry.Label) is { } pin && request.Facts.Gpu?.Card?.Sm is { } sm && !pin.Sm.Contains(sm))
        {
            return pin.Sm.ToHashSet();
        }

        string path = await fetch.FetchAsync(entry, catalog, KnownFiles.NeuralRendering);
        paths[entry] = path;
        return Fatbin.Architectures(path);
    }

    // The chosen build, and what the choice says: a label not listed, the builds skipped, a warning.
    private async Task RecordAsync(DlssnrChosen chosen, BuildCatalog catalog, bool wantedMissing, string path)
    {
        Gathered.Note(wantedMissing ? Texts.Format("PlanNoteWantedMissing", read.DlssnrLabel, KnownFiles.NeuralRendering, chosen.Entry.Label) : null);
        Gathered.Note(chosen.SkippedNote);
        Gathered.Note(chosen.UntrustedNote);
        Gathered.Warn(chosen.Warning);
        await fetch.AddBuildAsync(chosen.Entry, catalog, KnownFiles.NeuralRendering, path);
    }
}

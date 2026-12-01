using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install;

/// <summary>The refusals the game, the route, the settings and the card decide before anything is gathered. Read-only.</summary>
internal static class RouteRefusals
{
    /// <summary>What the game, the route, the settings and the card refuse, in the order checked.</summary>
    /// <param name="request">The install asked for.</param>
    /// <param name="prior">The folder's previous install, which vouches for the files it placed.</param>
    /// <param name="cancellationToken">Stops the reads.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<IReadOnlyList<InstallBlocker>> CheckAsync(RefusalRequest request, PriorInstall prior, CancellationToken cancellationToken)
    {
        RouteSettings read = ShownSettings.Reset(request.Route, request.Facts, request.Settings);
        InstallBlocker? game = Game(request);
        List<InstallBlocker> found = [.. game is null ? Offered(request) : [game], .. await RemixAsync(request, read, cancellationToken), .. Card(request, read)];
        if (read.MotionProvider == MotionProvider.QuantMotion)
        {
            found.Add(new(BlockerKind.MotionProvider, Texts.Text("RouteProviderQuantMotion")));
        }

        if (read.OwnFrameGeneration is { } files && await FileRefusals.OwnFilesAsync(request, read, files, prior, cancellationToken) is { } own)
        {
            found.Add(new(BlockerKind.OwnFrameGeneration, own));
        }

        if (read.RenodxFile is { } addOn && await FileRefusals.LocalAddOnAsync(addOn, cancellationToken) is { } local)
        {
            found.Add(new(BlockerKind.LocalAddOn, local));
        }

        if (request.Survey is { } survey && FileRefusals.ProxyTaken(request.Route, request.Facts, read, survey) is { } taken)
        {
            found.Add(new(BlockerKind.ProxyTaken, taken));
        }

        return found;
    }

    // The game as read: the library's own verdict first, then an API no route can be installed for.
    private static InstallBlocker? Game(RefusalRequest request) =>
        request.Game.Unsupported is { } unsupported ? Unsupported(unsupported)
        : request.Facts.Api is GraphicsApi.Unknown or GraphicsApi.Dxgi ? new(BlockerKind.Api, Texts.Text("RefusalApi"))
        : null;

    /// <summary>The refusal of a game the library judged <paramref name="unsupported"/>, saying why.</summary>
    public static InstallBlocker Unsupported(string unsupported) => new(BlockerKind.Game, Texts.Format("RefusalGame", unsupported));

    // routes.md, "What the person can override": only a route on the game's dropdown can be chosen, and only while it can work.
    // Asked only of a game the routes can serve: one they cannot has an empty dropdown and its own refusal.
    private static IEnumerable<InstallBlocker> Offered(RefusalRequest request)
    {
        if (request.Option is not { } option)
        {
            yield return new(BlockerKind.RouteNotOffered, Texts.Format("RefusalRouteNotOffered", request.Route.Name()));
        }
        else if (!option.Usable)
        {
            yield return new(BlockerKind.RouteNotOffered, Texts.Format("RefusalRouteNotUsable", request.Route.Name(), string.Join("; ", option.Notes.Select(note => note.Text()))));
        }
    }

    // A Remix game takes the Remix route only, which needs a runtime that can be read, and one with the neural pass unless it
    // is swapped: the swap too reads it, since a runtime with the pass that is not ours is never replaced.
    private static async Task<IEnumerable<InstallBlocker>> RemixAsync(RefusalRequest request, RouteSettings read, CancellationToken cancellationToken)
    {
        string? trex = request.Facts.Runtimes.RemixRuntime;
        bool remix = request.Route == RouteId.Remix;
        if (trex is not null && !remix)
        {
            return [new(BlockerKind.RemixOnly, Texts.Text("RefusalRemixOnly"))];
        }

        if (remix && trex is null)
        {
            return [new(BlockerKind.NoRemixRuntime, Texts.Text("RefusalNoRemixRuntime"))];
        }

        return remix ? await NeuralPassAsync(request, trex!, read.SwapRemixRuntime, cancellationToken) : [];
    }

    // Nvidia's own runtime has no neural pass; one that is missing or cannot be read is named, never taken for it.
    private static async Task<IEnumerable<InstallBlocker>> NeuralPassAsync(RefusalRequest request, string trex, bool swap, CancellationToken cancellationToken)
    {
        string runtime = RemixNeuralPass.RuntimeOf(trex);
        (bool present, RemixFlavour? flavour) = await RuntimeAsync(request.Survey, runtime, cancellationToken);
        if (!present)
        {
            return [new(BlockerKind.RemixRuntimeUnreadable, Texts.Format("RefusalRemixRuntimeMissing", runtime))];
        }

        return flavour switch
        {
            null => [new(BlockerKind.RemixRuntimeUnreadable, Texts.Format("RefusalRemixRuntimeUnreadable", runtime))],
            RemixFlavour.None when !swap => [new(BlockerKind.RemixWithoutNeuralPass, Texts.Text("RefusalRemixNoNeuralPass"))],
            _ => [],
        };
    }

    // Whether the runtime is there, and its fork: as the plan's survey read it, else read here for a plan built by hand.
    private static async Task<(bool Present, RemixFlavour? Flavour)> RuntimeAsync(Plans.FolderSurvey? survey, string runtime, CancellationToken cancellationToken)
    {
        if (survey is { RemixFolder: { } trex })
        {
            Plans.SurveyedFile? surveyed = survey.At(Plans.FolderSurvey.Join(trex, KnownFiles.D3d9));
            return (surveyed is not null, surveyed?.Flavour);
        }

        return File.Exists(runtime) ? (true, await RemixNeuralPass.FlavourAsync(runtime, cancellationToken)) : (false, null);
    }

    // The card no route can run on, unless "install anyway"; the RTX 40 MFG package on another card. Both read the
    // card in the facts, as the multi-frame generation row does.
    private static IEnumerable<InstallBlocker> Card(RefusalRequest request, RouteSettings read)
    {
        if (request.Facts.Gpu?.Refusal is { } refusal && !request.IgnoreGpuMismatch)
        {
            yield return new(BlockerKind.Card, Texts.Format("RefusalCard", refusal.Explain()));
        }

        if (request.Route == RouteId.OptiScaler && read.OptiScaler.CardRefusal(request.Facts.Gpu?.Card) is { } card)
        {
            yield return new(BlockerKind.OptiScalerBuild, card);
        }
    }
}

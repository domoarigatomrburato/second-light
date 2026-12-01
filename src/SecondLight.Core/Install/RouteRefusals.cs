using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Library;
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
        RouteSettings read = request.Read;
        InstallBlocker? game = Game(request);
        List<InstallBlocker> found = [.. game is null ? Offered(request) : [game], .. Remix(request, read), .. Card(request, read)];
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

        if (FileRefusals.ProxyTaken(request.Route, request.Facts, read, request.Survey) is { } taken)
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

    /// <summary>Phase 1's answer for <paramref name="game"/> when the library judged it unsupported, with nothing read; null when it did not.</summary>
    public static InstallCheck? UnsupportedGame(GameEntry game) => game.Unsupported is { } unsupported ? new([Unsupported(unsupported)], []) : null;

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
    private static IEnumerable<InstallBlocker> Remix(RefusalRequest request, RouteSettings read)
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

        return remix ? NeuralPass(request, trex!, read.SwapRemixRuntime) : [];
    }

    // Nvidia's own runtime has no neural pass; one that is missing or cannot be read is named, never taken for it.
    private static IEnumerable<InstallBlocker> NeuralPass(RefusalRequest request, string trex, bool swap)
    {
        string runtime = RemixNeuralPass.RuntimeOf(trex);
        (bool present, RemixFlavour? flavour) = Runtime(request.Survey);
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

    // Whether the runtime is there, and its fork, as the plan's survey read it.
    private static (bool Present, RemixFlavour? Flavour) Runtime(Plans.FolderSurvey survey) =>
        survey.RemixFolder is { } trex && survey.At(Plans.FolderSurvey.Join(trex, KnownFiles.D3d9)) is { } surveyed ? (true, surveyed.Flavour) : (false, null);

    // The card no route can run on, unless "install anyway" (named only to a caller that offers it); the RTX 40 MFG package on another card. Both read the
    // card in the facts, as the multi-frame generation row does.
    private static IEnumerable<InstallBlocker> Card(RefusalRequest request, RouteSettings read)
    {
        if (request.Facts.Gpu?.Refusal is { } refusal && !request.IgnoreGpuMismatch)
        {
            yield return new(BlockerKind.Card, request.OffersInstallAnyway ? Texts.Format("RefusalCard", refusal.Explain()) : refusal.Explain());
        }

        if (request.Route == RouteId.OptiScaler && read.OptiScaler.CardRefusal(request.Facts.Gpu?.Card) is { } card)
        {
            yield return new(BlockerKind.OptiScalerBuild, card);
        }
    }
}

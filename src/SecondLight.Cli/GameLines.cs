using SecondLight.Core.Executables;
using SecondLight.Core.Games;
using SecondLight.Core.Gpu;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;

namespace SecondLight.Cli;

/// <summary>
/// The lines cli.md's "What it prints" spells, in its order, each sentence as Core words it: the game's lines before an install
/// or a check, the check's own lines after them.
/// </summary>
internal static class GameLines
{
    private const int RouteNameWidth = 11;

    // The width the labels of --check's lines are padded to (installed:).
    private const int CheckLabels = 9;

    /// <summary>
    /// The game, the card, the executable, the architecture and API, the driver warnings of <paramref name="route"/>, and the
    /// offer; the recommendation's reason and outlook (with <paramref name="settings"/>) only when <paramref name="recommended"/>,
    /// the route not asked for.
    /// </summary>
    public static void Game(CliOutput output, GameView view, RouteId? route, bool recommended, RouteSettings settings)
    {
        output.Line("game", view.Entry.Name);
        Gpu(output, view.Gpu);
        if (view.Entry.Executable is not { } executable)
        {
            return;
        }

        output.Line("exe", executable);
        string api = $"API: {ApiNames.Of(view.Entry.Api)}" + (view.Entry.ApiExplanation.Length > 0 ? $" ({view.Entry.ApiExplanation})" : "");
        output.Line("arch", Bits(view.Entry.Bitness) is { } bits ? $"{bits}   {api}" : api);
        if (view.Offer is { } offer)
        {
            Route(output, offer, route, recommended ? settings : null);
        }
    }

    // The driver warnings of route, the offer, and the outlook of a recommendation, read with its settings.
    private static void Route(CliOutput output, RouteChoice offer, RouteId? route, RouteSettings? recommended)
    {
        RouteOption? chosen = route is { } id ? offer.OptionOf(id) : null;
        foreach (string warning in DriverWarnings(chosen))
        {
            output.Line("driver", warning);
        }

        Offer(output, offer, route, recommended is not null);
        if (recommended is not null && chosen is not null)
        {
            output.Line("outlook", Outlook(chosen.ReliabilityWith(recommended)));
        }
    }

    /// <summary>
    /// <c>--check</c>'s lines after the game's: installed, the status (ready, or each reason it is not), the warnings but the
    /// driver warnings of <paramref name="route"/>, which its driver lines have said, the plan's steps and the changes outside
    /// the folder.
    /// </summary>
    public static void Check(CliOutput output, GameView view, InstallPreview? preview, string? notReady, RouteId? route = null)
    {
        Line("installed", Installed(view));
        if (notReady is not null)
        {
            Line("status", notReady);
            return;
        }

        if (preview!.Blockers.Count == 0)
        {
            Line("status", "ready");
        }

        foreach (string blocker in preview.Blockers)
        {
            Line("status", blocker);
        }

        string[] said = [.. DriverWarnings(route is { } id ? view.Offer?.OptionOf(id) : null)];
        foreach (string warning in preview.Warnings.Where(warning => !said.Contains(warning, StringComparer.Ordinal)))
        {
            Line("warning", warning);
        }

        if (preview.Steps.Count > 0)
        {
            Line("plan", string.Join(" -> ", preview.Steps));
        }

        foreach (string outside in preview.Outside)
        {
            Line("outside", outside);
        }

        void Line(string label, string value) => output.Line(label, value, CheckLabels);
    }

    // yes or no; an install whose record was set up with a route or settings this version no longer knows is installed, route unknown.
    private static string Installed(GameView view) => !view.Installed ? "no" : view.RouteUnknown ? "yes, route unknown" : "yes";

    // The card and its driver; with no card DLSS runs on, the refusal in words.
    private static void Gpu(CliOutput output, GpuFacts gpu)
    {
        if (gpu.Card is { } card)
        {
            output.Line("gpu", card.Name + (card.Family is { } family ? $" ({family})" : "") + (gpu.Driver is { } driver ? $"  driver {driver}" : ""));
            if (gpu.Refusal is { } refusal)
            {
                output.Below(refusal.Explain());
            }
            else if (card.NeuralCost is { } cost)
            {
                output.Below(cost);
            }
        }
        else if (gpu.Refusal is { } refusal)
        {
            output.Line("gpu", refusal.Explain());
        }
    }

    // The route line and the options below it, the chosen one starred, the recommendation's reason, and the offer's notes.
    private static void Offer(CliOutput output, RouteChoice offer, RouteId? route, bool recommended)
    {
        if (offer.Options.Count == 0)
        {
            output.Line("route", offer.Reason.Text());
            return;
        }

        output.Line("route", route?.Id() ?? offer.Reason.Text());
        foreach (RouteOption option in offer.Options)
        {
            string mark = option.Route == route ? "* " : "  ";
            string unusable = option.Usable ? "" : "NOT FOR THIS PC - ";
            output.Below(mark + option.Route.Id().PadRight(RouteNameWidth) + unusable + string.Join("; ", option.Notes.Select(note => note.Text())));
        }

        // The reason is the route line's own when there is no route to name.
        if (recommended && route is not null)
        {
            output.Below(offer.Reason.Text());
        }

        foreach (RouteMessage note in offer.Notes)
        {
            output.Below(note.Text());
        }
    }

    // What the driver means for route, in Core's words: the driver lines, which the warning lines do not repeat.
    private static IEnumerable<string> DriverWarnings(RouteOption? route) => (route?.Warnings ?? []).Select(warning => warning.Text());

    // The outlook line's word for reliability.
    private static string Outlook(RouteReliability reliability) => reliability switch
    {
        RouteReliability.Stable => "stable",
        RouteReliability.Beta => "beta",
        _ => "experimental",
    };

    private static string? Bits(Bitness? bitness) => bitness switch
    {
        Bitness.Bits32 => "32-bit",
        Bitness.Bits64 => "64-bit",
        _ => null,
    };
}

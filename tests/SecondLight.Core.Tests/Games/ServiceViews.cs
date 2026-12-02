using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Games;
using SecondLight.Core.Gpu;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install;

namespace SecondLight.Core.Tests.Games;

/// <summary>A game view as text a test compares, and the same text built from the pieces the service composes, each read apart.</summary>
internal static class ServiceViews
{
    /// <summary>The record, the runtimes, the facts and the offer of <paramref name="view"/>, one per line.</summary>
    public static string Text(GameView view) => ViewText.Of(view.Record, view.Runtimes, view.Facts, view.Offer);

    /// <summary>
    /// What a view of <paramref name="entry"/> in <paramref name="bed"/> should say, each piece read on its own: the record, the
    /// runtimes read with it, the folder's facts, the facts and the offer over the bed's card.
    /// </summary>
    public static async Task<string> ApartAsync(ServiceBed bed, GameEntry entry, CancellationToken cancellationToken)
    {
        RecordedInstall? record = await Recorded.FindAsync(bed.Root, cancellationToken);
        GameRuntimes runtimes = await GameRuntimesReader.ReadAsync(entry.Executable!, entry.Folder, null, record, cancellationToken);
        RouteFolderFacts folder = await RouteFolderReader.ReadAsync(entry.Folder, bed.Root, entry.Executable!, record, cancellationToken);
        return Composed(bed, entry, record, runtimes, folder);
    }

    // The facts and the offer over the pieces and the bed's card.
    private static string Composed(ServiceBed bed, GameEntry entry, RecordedInstall? record, GameRuntimes runtimes, RouteFolderFacts folder)
    {
        var gpu = GpuFacts.From(bed.Fakes.Card.Read());
        RouteChoice offer = RouteDecision.Decide(new(entry.Api, entry.Bitness, runtimes, gpu) { Detected = entry.Detected }, NullLogger.Instance);
        return ViewText.Of(record, runtimes, RouteFacts.Of(entry, runtimes, gpu, folder), offer);
    }
}

/// <summary>The pieces of a view as text, one line each.</summary>
internal static class ViewText
{
    public static string Of(RecordedInstall? record, GameRuntimes? runtimes, RouteFacts? facts, RouteChoice? offer) => string.Join(
        "\n",
        $"record: {record?.State} {record?.Problem} {record?.Record.RouteOf()}",
        $"runtimes: {(runtimes is null ? "none" : Runtimes(runtimes))}",
        $"facts: {(facts is null ? "none" : Facts(facts))}",
        $"offer: {(offer is null ? "none" : Offer(offer))}");
    private static string Runtimes(GameRuntimes runtimes) =>
        $"{runtimes.OwnDlss} [{string.Join(", ", runtimes.DlssEvidence)}] {runtimes.Upscaler} {runtimes.RemixRuntime}";

    private static string Facts(RouteFacts facts) =>
        $"{facts.Api} {facts.Bitness} {facts.ExecutableName} {facts.IsReEngine} {facts.LoaderNameFree} {facts.Executables} [{string.Join(", ", facts.OwnBesideExecutable.Order(StringComparer.Ordinal))}] {facts.Gpu?.Card?.Name}";

    private static string Offer(RouteChoice offer) =>
        $"{string.Join(", ", offer.Options.Select(option => $"{option.Route} {option.Usable}"))}; {offer.Recommended} {offer.Reason.Key}";
}

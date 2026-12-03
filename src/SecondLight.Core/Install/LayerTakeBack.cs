using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Install;

/// <summary>
/// Takes one layer back from a game's record while the other stays (install.md, "Layers"): a transaction over the record whose
/// plan is the layer's own minus what is taken back, everything else kept, which commits whole or rolls back whole and deletes the
/// record when nothing remains. Removing the DLSS 5 install from a record with no DLSS update entries is the uninstall from the
/// record, unchanged. Its entries are released as a route switch releases them.
/// </summary>
/// <param name="parts">What it runs on.</param>
internal sealed class LayerTakeBack(TransactionParts parts)
{
    /// <summary>Where each line of the DLSS 5 install's removal is said; null for nowhere.</summary>
    public IProgress<string>? Lines { get; init; }

    /// <summary>
    /// Removes the DLSS 5 install from the record in <paramref name="installFolder"/>: takes every part of it, removes its runtime
    /// artifacts and drops the per-game state at the commit, as the uninstall does, the DLSS update's entries kept; the uninstall
    /// from the record when there are none, or over a removal left part way. An open install is recovered first. Refused, changing
    /// nothing, while a program from the game or install folder runs, when the record cannot be read now or names another game
    /// folder, and when a backup to put back is not the file recorded beside a file that is not the game's original again. Said
    /// as the uninstall says it.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the transaction was rolled back, or the record lists what is left.</exception>
    public async Task<UninstallOutcome> RemoveDlss5Async(string gameFolder, string installFolder, string toolVersion, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameFolder);
        installFolder = Path.GetFullPath(installFolder);
        RecordedInstall? recorded = await parts.Records.FindAsync(installFolder, cancellationToken);
        if (Refusal(parts.Processes, gameFolder, installFolder, recorded) is { } refused)
        {
            return refused;
        }

        // Without the update, or over a removal left part way, the uninstall finishes what is open on its own disk, saying each line.
        return IsUninstall(recorded)
            ? await UninstallAsync(gameFolder, installFolder, toolVersion, recorded, cancellationToken)
            : await FinishedAsync(gameFolder, installFolder, toolVersion, await new InstallTransaction(parts).FinishedRecordAsync(gameFolder, installFolder, toolVersion, recorded, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Why the removal of the DLSS 5 install, or the uninstall, from <paramref name="recorded"/>, the record of the full
    /// <paramref name="installFolder"/> as just read, is refused before anything else: the record (<see cref="Uninstaller.RecordRefusal"/>),
    /// then a program running from the game or install folder. Null when none.
    /// </summary>
    internal static UninstallRefused? Refusal(IProcesses processes, string gameFolder, string installFolder, RecordedInstall? recorded) =>
        Uninstaller.RecordRefusal(gameFolder, recorded)
        ?? (FolderRefusals.GameRunning(processes, gameFolder, installFolder) is { } running ? Running(running) : null);

    /// <summary>
    /// Takes <paramref name="kind"/>'s layer back from <paramref name="finished"/>, the record in the full
    /// <paramref name="installFolder"/> past an open transaction, which neither stopped nor refused it, its layer's entries
    /// <paramref name="placed"/>: all of them, or only those at <paramref name="paths"/> (relative to the game folder) when given.
    /// Nothing of the layer to take back, or no record, changes nothing.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the transaction was rolled back.</exception>
    public async Task<TakeBackOutcome> TakeBackAsync(string installFolder, string toolVersion, FinishedRecord finished, TakeBackKind kind, IEnumerable<PlacedEntry> placed, IReadOnlyCollection<string>? paths, CancellationToken cancellationToken)
    {
        TakenBack takenBack = new(finished.Recorded, kind, placed, paths);
        return new(takenBack.Outside, await takenBack.RunAsync(new InstallTransaction(parts), installFolder, toolVersion, cancellationToken));
    }

    // Past an open install recovered: its failure; the record it leaves, without DLSS update entries or a removal part way, as the
    // uninstall's; its refusals; then the DLSS 5 install taken back.
    private async Task<UninstallOutcome> FinishedAsync(string gameFolder, string installFolder, string toolVersion, FinishedRecord finished, CancellationToken cancellationToken)
    {
        UninstallOutcome outcome = finished switch
        {
            { Running: { } running } => Running(running),
            { Stopped: { } stopped } => new UninstallFailed(stopped.Note),
            { Recovered: true } when IsUninstall(finished.Recorded) => await UninstallAsync(gameFolder, installFolder, toolVersion, finished.Recorded, cancellationToken),
            { Refused: { } refused } => TakeBackReport.Refused(refused),
            _ => await TakeBackDlss5Async(installFolder, toolVersion, finished, cancellationToken),
        };
        return finished.Recovered ? outcome with { Recovered = true } : outcome;
    }

    // The DLSS 5 install taken back whole, said as the uninstall says it.
    private async Task<UninstallOutcome> TakeBackDlss5Async(string installFolder, string toolVersion, FinishedRecord finished, CancellationToken cancellationToken) =>
        new TakeBackReport(parts.Logger, Lines).Said(await TakeBackAsync(installFolder, toolVersion, finished, Dlss5, PlacedEntries.Of(finished.Recorded, RecordLayer.Dlss5), paths: null, cancellationToken));

    // Removing the DLSS 5 install with no DLSS update entry, or over a removal left part way, is the uninstall from the record as
    // read, as without the update.
    private static bool IsUninstall(RecordedInstall? recorded) =>
        recorded is { State: InstallState.Removing } || !HoldsUpdate(recorded);

    // Whether the record, or the install an open one was made over, holds entries of the DLSS update.
    private static bool HoldsUpdate(RecordedInstall? recorded) =>
        recorded?.Record is { } record && (InstallReplay.HoldsUpdateEntries(record) || (record.Previous is { } previous && InstallReplay.HoldsUpdateEntries(previous)));

    private static UninstallRefused Running(InstallBlocker running) => new(UninstallRefusal.GameRunning) { Program = running.Program };

    private Task<UninstallOutcome> UninstallAsync(string gameFolder, string installFolder, string toolVersion, RecordedInstall? recorded, CancellationToken cancellationToken) =>
        new Uninstaller(parts) { Lines = Lines }.RunAsync(gameFolder, installFolder, toolVersion, recorded, cancellationToken);

    // The DLSS 5 install taken back, a cancellation said as the uninstall's.
    private static TakeBackKind Dlss5 => PlanKind.TakeBack(RecordLayer.Dlss5, Texts.Text("UninstallCancelled"));
}

/// <summary>How a layer's taking back ended, before it is worded.</summary>
/// <param name="Outside">The layer's entries leading outside the game folder, as recorded: never followed, dropped with the layer.</param>
/// <param name="Outcome">The transaction's outcome; null when nothing was to be taken back.</param>
internal sealed record TakeBackOutcome(IReadOnlyList<string> Outside, InstallOutcome? Outcome);

/// <summary>What a take-back takes back of the record as read: the layer's entries, all or those at the paths asked.</summary>
internal sealed class TakenBack
{
    private readonly RecordedInstall? _recorded;
    private readonly TakeBackKind _kind;
    private readonly List<RecordEntry> _taken = [];
    private readonly List<RecordEntry> _kept = [];
    private readonly List<string> _outside = [];

    /// <param name="recorded">The folder's record, past its recovery and refusals.</param>
    /// <param name="kind">The layer taken back.</param>
    /// <param name="placed">The layer's entries in <paramref name="recorded"/>.</param>
    /// <param name="paths">The paths asked, relative to the game folder; null for all of the layer.</param>
    public TakenBack(RecordedInstall? recorded, TakeBackKind kind, IEnumerable<PlacedEntry> placed, IReadOnlyCollection<string>? paths)
    {
        _recorded = recorded;
        HashSet<string>? asked = paths is null ? null : new(paths, RecordPaths.Comparer);

        // An entry leading outside the game folder is never followed: dropped with the layer when asked, as the uninstall drops it,
        // else kept as it is.
        HashSet<string> keptOutside = [with(RecordPaths.Comparer)];
        foreach ((RecordEntry entry, string? full) in placed)
        {
            bool taken = asked is null || asked.Contains(entry.Path);
            if (full is null && taken)
            {
                _outside.Add(entry.Path);
            }
            else if (full is null)
            {
                _ = keptOutside.Add(entry.Path);
            }
            else
            {
                (taken ? _taken : _kept).Add(entry);
            }
        }

        _kind = kind with { KeptOutside = keptOutside };
    }

    /// <summary>The layer's entries leading outside the game folder, as recorded: never followed, dropped with the layer.</summary>
    public IReadOnlyList<string> Outside => _outside;

    // Whether nothing is to be taken back: no record, or nothing of the layer at the paths asked (the DLSS 5 install's parts
    // count when it is the layer).
    private bool Nothing => _recorded?.Record is not { } record
        || (_taken.Count == 0 && _outside.Count == 0 && !(_kind.Taken == RecordLayer.Dlss5 && InstallReplay.HoldsDlss5Parts(record)));

    /// <summary>The transaction taking the layer back through <paramref name="transaction"/>; null when nothing is to be taken back.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the transaction was rolled back.</exception>
    public async Task<InstallOutcome?> RunAsync(InstallTransaction transaction, string installFolder, string toolVersion, CancellationToken cancellationToken) =>
        Nothing ? null : await transaction.RunAsync(Plan(installFolder, toolVersion), _recorded, resolved: null, progress: null, cancellationToken);

    // The plan taking the layer back: the layer's own entries not taken back kept, nothing else named; no DLSS 5 install of its own.
    private InstallPlan Plan(string installFolder, string toolVersion) => new(
        _recorded!.GameFolder!,
        installFolder,
        new PlanHeader(toolVersion, _recorded.Record!.Game.Executables, null, new Dictionary<string, string>(), [], [], []),
        [new PlanGroup(Texts.Text("InstallStepSetAside"), [.. _kept.Select(entry => new KeepEntry(entry.Path))])])
    {
        Kind = _kind,
    };
}

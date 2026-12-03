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
        if (Uninstaller.RecordRefusal(gameFolder, recorded) is { } refused)
        {
            return refused;
        }

        if (RunningGames.Of(parts.Processes, gameFolder, installFolder) is { } running)
        {
            return new UninstallRefused(UninstallRefusal.GameRunning) { Program = running.ImagePath };
        }

        return IsUninstall(recorded)
            ? await UninstallAsync(gameFolder, installFolder, toolVersion, recorded, cancellationToken)
            : await FinishedAsync(gameFolder, installFolder, toolVersion, await Transaction().FinishedRecordAsync(gameFolder, installFolder, toolVersion, recorded, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Takes <paramref name="kind"/>'s layer back from <paramref name="finished"/>, the record in the full
    /// <paramref name="installFolder"/> past an open transaction and its refusals
    /// (<see cref="InstallTransaction.FinishedRecordAsync"/>): all of its entries, or only those at <paramref name="paths"/>
    /// (relative to the game folder) when given. Nothing of the layer to take back, or no record, changes nothing.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the transaction was rolled back.</exception>
    public async Task<TakeBackOutcome> TakeBackAsync(string installFolder, string toolVersion, RecordedInstall? finished, TakeBackKind kind, IReadOnlyCollection<string>? paths, CancellationToken cancellationToken)
    {
        TakenBack takenBack = new(finished, kind, paths);
        if (takenBack.Refusal is { } refused)
        {
            return new(takenBack, refused);
        }

        if (takenBack.Nothing)
        {
            return new(takenBack, null);
        }

        try
        {
            return new(takenBack, await Transaction().RunAsync(takenBack.Plan(installFolder, toolVersion), finished, resolved: null, progress: null, cancellationToken));
        }
        catch (BackupChangedException changed)
        {
            return new(takenBack, null) { BackupChanged = changed.EntryPath };
        }
    }

    // Past an open install recovered: its failure; the record it leaves, without DLSS update entries, as the uninstall's; its
    // refusals; then the DLSS 5 install taken back.
    private async Task<UninstallOutcome> FinishedAsync(string gameFolder, string installFolder, string toolVersion, FinishedRecord finished, CancellationToken cancellationToken)
    {
        UninstallOutcome outcome = finished switch
        {
            { Stopped: { } stopped } => TakeBackReport.Stopped(stopped),
            { Recovered: true } when IsUninstall(finished.Recorded) => await UninstallAsync(gameFolder, installFolder, toolVersion, finished.Recorded, cancellationToken),
            { Refused: { } refused } => TakeBackReport.Stopped(refused),
            _ => new TakeBackReport(parts.Logger, Lines).Said(await TakeBackAsync(installFolder, toolVersion, finished.Recorded, Dlss5, paths: null, cancellationToken)),
        };
        return finished.Recovered ? outcome with { Recovered = true } : outcome;
    }

    // Removing the DLSS 5 install with no DLSS update entry, or over a removal left part way, is the uninstall from the record as
    // read, its own recovery first, as without the update.
    private static bool IsUninstall(RecordedInstall? recorded) =>
        recorded is { State: InstallState.Removing } || !TakenBack.HoldsUpdate(recorded);

    private Task<UninstallOutcome> UninstallAsync(string gameFolder, string installFolder, string toolVersion, RecordedInstall? recorded, CancellationToken cancellationToken) =>
        new Uninstaller(parts) { Lines = Lines }.RunAsync(gameFolder, installFolder, toolVersion, recorded, cancellationToken);

    private InstallTransaction Transaction() => new(parts);

    // The DLSS 5 install taken back, a cancellation said as the uninstall's.
    private static TakeBackKind Dlss5 => PlanKind.TakeBack(RecordLayer.Dlss5, Texts.Text("UninstallCancelled"));
}

/// <summary>How a layer's taking back ended, before it is worded: what it took back of the record, and the transaction's outcome.</summary>
/// <param name="TakenBack">What it took back of the record as read.</param>
/// <param name="Outcome">
/// The transaction's outcome, or the refusal of the record before it; null when nothing was to be taken back, or a backup changed
/// refused it.
/// </param>
internal sealed record TakeBackOutcome(TakenBack TakenBack, InstallOutcome? Outcome)
{
    /// <summary>
    /// The file, relative to the game folder, whose backup is not the file recorded beside a file that is not the game's original
    /// again: the take-back was refused before anything was written. Null otherwise.
    /// </summary>
    public string? BackupChanged { get; init; }
}

/// <summary>What a take-back takes back of the record as read: the layer's entries, all or those at the paths asked.</summary>
internal sealed class TakenBack
{
    private readonly List<RecordEntry> _taken = [];
    private readonly List<RecordEntry> _kept = [];
    private readonly List<string> _outside = [];

    /// <param name="recorded">The folder's record, past its recovery and refusals.</param>
    /// <param name="kind">The layer taken back.</param>
    /// <param name="paths">The paths asked, relative to the game folder; null for all of the layer.</param>
    public TakenBack(RecordedInstall? recorded, TakeBackKind kind, IReadOnlyCollection<string>? paths)
    {
        Recorded = recorded;
        Kind = kind;
        HashSet<string>? asked = paths is null ? null : new(paths, RecordPaths.Comparer);

        // An entry leading outside the game folder is never followed: dropped with the layer, as the uninstall drops it.
        foreach ((RecordEntry entry, string? full) in PlacedEntries.Of(recorded, kind.Layer))
        {
            if (full is null)
            {
                _outside.Add(entry.Path);
            }
            else
            {
                (asked is null || asked.Contains(entry.Path) ? _taken : _kept).Add(entry);
            }
        }
    }

    /// <summary>The folder's record.</summary>
    public RecordedInstall? Recorded { get; }

    /// <summary>The layer taken back.</summary>
    public TakeBackKind Kind { get; }

    /// <summary>The layer's entries leading outside the game folder, as recorded: never followed, dropped with the layer.</summary>
    public IReadOnlyList<string> Outside => _outside;

    /// <summary>Whether the record <paramref name="recorded"/>, or the install an open one was made over, holds entries of the DLSS update.</summary>
    public static bool HoldsUpdate(RecordedInstall? recorded) =>
        recorded?.Record is { } record && (HasUpdate(record) || (record.Previous is { } previous && HasUpdate(previous)));

    /// <summary>
    /// Why the record refuses the take-back before anything is written: a damaged record, or one a removal left part way; null
    /// when it goes ahead or there is <see cref="Nothing"/> to take back.
    /// </summary>
    public InstallRefused? Refusal => Recorded switch
    {
        { Record: null } => new(InstallRefusal.RecordUnreadable) { Problem = Recorded.Problem },
        { State: not InstallState.Installed } => new(InstallRefusal.RemovalUnfinished),
        _ => null,
    };

    /// <summary>
    /// Whether nothing is to be taken back: no record, or nothing of the layer at the paths asked (the DLSS 5 install's parts
    /// count when it is the layer).
    /// </summary>
    public bool Nothing => Recorded?.Record is not { } record
        || (_taken.Count == 0 && Outside.Count == 0 && !(Kind.TakesBackDlss5 && InstallReplay.HoldsDlss5Parts(record)));

    private static bool HasUpdate(InstallRecord record) => record.Entries.Any(entry => entry.Layer == RecordLayer.DlssUpdate);

    /// <summary>The plan taking the layer back: the layer's own entries not taken back kept, nothing else named; no DLSS 5 install of its own.</summary>
    public InstallPlan Plan(string installFolder, string toolVersion) => new(
        Recorded!.GameFolder!,
        installFolder,
        new PlanHeader(toolVersion, Recorded.Record!.Game.Executables, null, new Dictionary<string, string>(), [], [], []),
        [new PlanGroup(Texts.Text("InstallStepSetAside"), [.. _kept.Select(entry => new KeepEntry(entry.Path))])])
    {
        Kind = Kind,
    };
}

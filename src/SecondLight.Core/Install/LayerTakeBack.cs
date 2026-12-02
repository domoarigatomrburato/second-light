using Microsoft.Extensions.Logging;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.State;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// Takes one layer back from a game's record while the other stays (install.md, "Layers"): a transaction over the record whose
/// plan is the layer's own minus what is taken back, everything else kept, which commits whole or rolls back whole and deletes the
/// record when nothing remains. Removing the DLSS 5 install from a record with no DLSS update entries is the uninstall from the
/// record, unchanged. Its entries are released as a route switch releases them, and the report says each as the uninstall does.
/// </summary>
/// <param name="records">Reads and saves the record.</param>
/// <param name="store">The per-game state: the failure note, dropped once the DLSS 5 install is taken back.</param>
/// <param name="space">Names the drives of a full-drive failure.</param>
/// <param name="processes">The running programs, to refuse while the game runs.</param>
/// <param name="time">The clock of the note and of the retries.</param>
/// <param name="logger">Where its lines go.</param>
/// <param name="steps">Told before every change: the tests' crash and lock points.</param>
/// <param name="seam">The renames and deletes the changes go through.</param>
internal sealed class LayerTakeBack(InstallRecords records, GameStateStore store, IFreeSpace space, IProcesses processes, TimeProvider time, ILogger logger, IWriteSteps steps, DiskSeam seam)
{
    /// <summary>The take-back on the real disk, no change told to anyone first.</summary>
    public LayerTakeBack(InstallRecords records, GameStateStore store, IFreeSpace space, IProcesses processes, TimeProvider time, ILogger logger)
        : this(records, store, space, processes, time, logger, NoWriteSteps.Instance, DiskSeam.Real)
    {
    }

    /// <summary>The registry and the layer folder whose registrations and graphics preferences the DLSS 5 install's taking back releases.</summary>
    public SharedPlaces? Shared { get; init; }

    /// <summary>Where each line of the report is said; null for nowhere.</summary>
    public IProgress<string>? Lines { get; init; }

    /// <summary>Removes the DLSS 5 install, as <see cref="RunAsync"/> takes its layer back: the uninstall from the record when there is no DLSS update entry.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<UninstallOutcome> RemoveDlss5Async(string gameFolder, string installFolder, string toolVersion, CancellationToken cancellationToken) =>
        RunAsync(gameFolder, installFolder, toolVersion, RecordLayer.Dlss5, paths: null, cancellationToken);

    /// <summary>
    /// Takes <paramref name="layer"/> back from the record in <paramref name="installFolder"/>: all of its entries, or only those
    /// at <paramref name="paths"/> (relative to the game folder) when given; taking back the DLSS 5 install takes every part of it,
    /// removes its runtime artifacts and drops the per-game state at the commit, as the uninstall does. An open install is
    /// recovered first. Refused, changing nothing, while a program from the game or install folder runs, when the record cannot be
    /// read or names another game folder, and when a backup to put back is not the file recorded beside a file that is not the
    /// game's original again.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the transaction was rolled back.</exception>
    public async Task<UninstallOutcome> RunAsync(string gameFolder, string installFolder, string toolVersion, RecordLayer layer, IReadOnlyCollection<string>? paths, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameFolder);
        installFolder = Path.GetFullPath(installFolder);
        RecordedInstall? recorded = await records.FindAsync(installFolder, cancellationToken);
        if (Uninstaller.RecordRefusal(gameFolder, recorded) is { } refused)
        {
            return refused;
        }

        if (RunningGames.Of(processes, gameFolder, installFolder) is { } running)
        {
            return new UninstallRefused(UninstallRefusal.GameRunning) { Program = running.ImagePath };
        }

        if (IsUninstall(layer, recorded))
        {
            return await NewUninstaller().RunAsync(gameFolder, installFolder, toolVersion, recorded, cancellationToken);
        }

        return recorded is { State: InstallState.Installing, Record: not null }
            ? await RecoveredAsync(gameFolder, installFolder, toolVersion, recorded, layer, paths, cancellationToken)
            : await TakeBackAsync(gameFolder, installFolder, toolVersion, new(recorded, layer, paths), cancellationToken);
    }

    // An open install recovered first, then the record read again and taken back.
    private async Task<UninstallOutcome> RecoveredAsync(string gameFolder, string installFolder, string toolVersion, RecordedInstall recorded, RecordLayer layer, IReadOnlyCollection<string>? paths, CancellationToken cancellationToken)
    {
        if (await Transaction().RecoverAsync(gameFolder, installFolder, toolVersion, recorded) is { } stopped)
        {
            return TakeBackReport.Stopped(stopped) with { Recovered = true };
        }

        TakenBack takenBack = new(await records.FindAsync(installFolder, cancellationToken), layer, paths);
        return await TakeBackAsync(gameFolder, installFolder, toolVersion, takenBack, cancellationToken) with { Recovered = true };
    }

    // Removing the DLSS 5 install with no DLSS update entry, or over a removal left part way, is the uninstall from the record as
    // read, its own recovery first, as without the update.
    private static bool IsUninstall(RecordLayer layer, RecordedInstall? recorded) =>
        layer == RecordLayer.Dlss5 && (recorded is { State: InstallState.Removing } || !TakenBack.HoldsUpdate(recorded));

    // Removing the DLSS 5 install with no DLSS update entry left is the uninstall; otherwise the transaction over the record as read.
    private async Task<UninstallOutcome> TakeBackAsync(string gameFolder, string installFolder, string toolVersion, TakenBack takenBack, CancellationToken cancellationToken) =>
        IsUninstall(takenBack.Layer, takenBack.Recorded)
            ? await NewUninstaller().RunAsync(gameFolder, installFolder, toolVersion, takenBack.Recorded, cancellationToken)
            : await TransactionAsync(takenBack, installFolder, toolVersion, cancellationToken);

    // The record checked, then the transaction over it as read; nothing of the layer to take back changes nothing.
    private async Task<UninstallOutcome> TransactionAsync(TakenBack takenBack, string installFolder, string toolVersion, CancellationToken cancellationToken)
    {
        if (takenBack.Stop() is { } stop)
        {
            return stop;
        }

        try
        {
            InstallOutcome outcome = await Transaction().RunAsync(takenBack.Plan(installFolder, toolVersion), takenBack.Recorded, null, cancellationToken);
            return outcome is InstallCommitted committed ? new TakeBackReport(logger, Lines).Say(committed, takenBack.Outside) : TakeBackReport.Stopped(outcome);
        }
        catch (BackupChangedException changed)
        {
            return new UninstallRefused(UninstallRefusal.BackupChanged) { Path = changed.EntryPath };
        }
    }

    private Uninstaller NewUninstaller() => new(records, store, space, processes, time, logger, steps, seam) { Shared = Shared, Lines = Lines };

    private InstallTransaction Transaction() => new(records, store, space, processes, time, logger, steps, seam) { Shared = Shared };
}

/// <summary>What a take-back takes back of the record as read: the layer's entries, all or those at the paths asked.</summary>
internal sealed class TakenBack
{
    private readonly List<RecordEntry> _taken = [];
    private readonly List<RecordEntry> _kept = [];
    private readonly List<string> _outside = [];

    /// <param name="recorded">The folder's record, past its refusals: readable or damaged, installed or removing.</param>
    /// <param name="layer">The layer taken back.</param>
    /// <param name="paths">The paths asked, relative to the game folder; null for all of the layer.</param>
    public TakenBack(RecordedInstall? recorded, RecordLayer layer, IReadOnlyCollection<string>? paths)
    {
        Recorded = recorded;
        Layer = layer;
        HashSet<string>? asked = paths is null ? null : new(paths.Select(RecordPaths.Key), StringComparer.OrdinalIgnoreCase);
        InstallPaths? folder = recorded?.GameFolder is { } gameFolder ? new(gameFolder) : null;
        foreach (RecordEntry entry in recorded?.Record?.Placed.Where(entry => entry.Layer == layer) ?? [])
        {
            Sort(entry, folder, asked);
        }
    }

    /// <summary>The folder's record.</summary>
    public RecordedInstall? Recorded { get; }

    // An entry leading outside the game folder is never followed: dropped with the layer, as the uninstall drops it.
    private void Sort(RecordEntry entry, InstallPaths? folder, HashSet<string>? asked)
    {
        if (folder is not null && !folder.Contains(folder.Full(entry.Path)))
        {
            _outside.Add(entry.Path);
        }
        else
        {
            (asked is null || asked.Contains(RecordPaths.Key(entry.Path)) ? _taken : _kept).Add(entry);
        }
    }

    /// <summary>The layer taken back.</summary>
    public RecordLayer Layer { get; }

    /// <summary>The layer's entries leading outside the game folder, as recorded: never followed, dropped with the layer.</summary>
    public IReadOnlyList<string> Outside => _outside;

    /// <summary>Whether the record <paramref name="recorded"/>, or the install an open one was made over, holds entries of the DLSS update.</summary>
    public static bool HoldsUpdate(RecordedInstall? recorded) =>
        recorded?.Record is { } record && (HasUpdate(record) || (record.Previous is { } previous && HasUpdate(previous)));

    /// <summary>
    /// What ends the take-back before anything is written: a damaged record, or one a removal left part way, refuses it; nothing
    /// of the layer to take back, or no record, finishes it as it is. Null when it goes ahead.
    /// </summary>
    public UninstallOutcome? Stop() => Recorded switch
    {
        null => new UninstallFinished(0, [], 0),
        { Record: null } => new UninstallRefused(UninstallRefusal.RecordUnreadable) { Problem = Recorded.Problem },
        { State: not InstallState.Installed } => new UninstallRefused(UninstallRefusal.RemovalUnfinished),
        { Record: { } record } when _taken.Count == 0 && Outside.Count == 0 && (Layer != RecordLayer.Dlss5 || !InstallReplay.HoldsDlss5Parts(record)) => new UninstallFinished(0, [], 0),
        _ => null,
    };

    private static bool HasUpdate(InstallRecord record) => record.Entries.Any(entry => entry.Layer == RecordLayer.DlssUpdate);

    /// <summary>The plan taking the layer back: the layer's own entries not taken back kept, nothing else named; no DLSS 5 install of its own.</summary>
    public InstallPlan Plan(string installFolder, string toolVersion) => new(
        Recorded!.GameFolder!,
        installFolder,
        new PlanHeader(toolVersion, Recorded.Record!.Game.Executables, null, new Dictionary<string, string>(), [], [], []),
        [new PlanGroup(Resources.Texts.Text("InstallStepSetAside"), [.. _kept.Select(entry => new KeepEntry(entry.Path))])])
    {
        Layer = Layer,
        TakesBack = true,
    };
}

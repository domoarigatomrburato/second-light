using Microsoft.Extensions.Logging;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.State;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>What the transaction, the uninstall and a layer's taking back run on, the same for each.</summary>
/// <param name="Records">Reads and saves the record.</param>
/// <param name="Store">The per-game state: the failure note, dropped once nothing of the DLSS 5 install is left.</param>
/// <param name="Space">Names the drives of a full-drive failure.</param>
/// <param name="Processes">The running programs: refused while the game runs, and a removal part way not finished.</param>
/// <param name="Time">The clock of the note and of the retries.</param>
/// <param name="Logger">Where the job's lines go.</param>
/// <param name="Steps">Told before every change: the tests' crash, full-drive and lock points.</param>
/// <param name="Seam">The renames, replaces and deletes the changes go through.</param>
internal sealed record TransactionParts(InstallRecords Records, GameStateStore Store, IFreeSpace Space, IProcesses Processes, TimeProvider Time, ILogger Logger, IWriteSteps Steps, DiskSeam Seam)
{
    /// <summary>
    /// The registry and the layer folder a plan's layer and graphics preference steps change, and an uninstall or rollback undoes;
    /// null when there are none: a plan with such steps is refused, and an uninstall leaves them on the record.
    /// </summary>
    public SharedPlaces? Shared { get; init; }

    /// <summary>The parts on the real disk, no change told to anyone first.</summary>
    public static TransactionParts Real(InstallRecords records, GameStateStore store, IFreeSpace space, IProcesses processes, TimeProvider time, ILogger logger) =>
        new(records, store, space, processes, time, logger, NoWriteSteps.Instance, DiskSeam.Real);

    /// <summary>The disks a run makes its changes through.</summary>
    public TransactionDisks Disks() => new(this);

    /// <summary>Keeps the failure notes of <paramref name="subject"/>.</summary>
    public Failures Failures(FailureSubject subject) => new(Store, Space, Time, Logger, subject);
}

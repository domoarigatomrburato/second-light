using Microsoft.Extensions.Logging;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.State;
using SecondLight.Core.Storage;

namespace SecondLight.Core.DlssUpdates;

/// <summary>What the DLSS update and restore original run on: install's records, state, checks and transaction, over the process's seams.</summary>
/// <param name="Records">Reads and saves the records.</param>
/// <param name="Store">The per-game state: the failure note.</param>
/// <param name="Space">The drives' free space.</param>
/// <param name="Processes">The running programs.</param>
/// <param name="Access">Whether a folder can be written.</param>
/// <param name="Time">The clock of the note and of the retries.</param>
/// <param name="Logger">Where the jobs log.</param>
/// <param name="ToolVersion">The build running, as the record names it.</param>
internal sealed record DlssJobParts(InstallRecords Records, GameStateStore Store, IFreeSpace Space, IProcesses Processes, IFolderAccess Access, TimeProvider Time, ILogger Logger, string ToolVersion)
{
    /// <summary>The registry and the layer folder, as the install's transaction has them.</summary>
    public SharedPlaces? Shared { get; init; }

    /// <summary>Install's transaction, its changes made through <paramref name="refused"/>'s disk.</summary>
    public InstallTransaction Transaction(RefusedChange refused) =>
        new(Records, Store, Space, Processes, Time, Logger, NoWriteSteps.Instance, refused.Seam) { Shared = Shared };

    /// <summary>Install's taking back of a layer, its changes made through <paramref name="refused"/>'s disk.</summary>
    public LayerTakeBack TakeBack(RefusedChange refused) =>
        new(Records, Store, Space, Processes, Time, Logger, NoWriteSteps.Instance, refused.Seam) { Shared = Shared };

    /// <summary>The refusal while a program runs from the game or install folder, in <paramref name="textId"/>'s words; null when none does.</summary>
    public DlssRefusal? Running(string gameFolder, string installFolder, string textId) =>
        RunningGames.Of(Processes, gameFolder, installFolder) is { ImagePath: { } image }
            ? new(DlssRefusalKind.Running, Texts.Format(textId, Path.GetFileName(image)))
            : null;

    /// <summary>
    /// A job that rolled back after <paramref name="failed"/>, in its words: a full drive or a held file in install's own; a change
    /// Windows refused in <paramref name="refusedTextId"/>'s, naming the file; anything else as install's note says it. "Nothing was
    /// changed" only when the rollback was whole.
    /// </summary>
    public static DlssRefusal Failure(InstallFailed failed, RefusedChange refused, string gameFolder, string refusedTextId)
    {
        FailureNote note = failed.Note;
        if (note.Outcome == FailureOutcome.RollbackIncomplete)
        {
            return new(DlssRefusalKind.ReadOnly, note.Text.Replace("\n\n", " ", StringComparison.Ordinal));
        }

        string cause = note.Text[(note.Text.IndexOf("\n\n", StringComparison.Ordinal) + 2)..];
        string nothingChanged = cause + " " + Texts.Text("DlssNothingChanged");
        return note.Kind switch
        {
            FailureKind.DiskFull => new(DlssRefusalKind.Space, nothingChanged),
            FailureKind.Locked => new(DlssRefusalKind.Held, nothingChanged),
            _ => new(DlssRefusalKind.ReadOnly, refused.Text(gameFolder, refusedTextId) ?? nothingChanged),
        };
    }

    /// <summary>A refusal of the record or the plan before anything was written, in install's words.</summary>
    public static DlssRefusal Refused(InstallRefused refused) => new(DlssRefusalKind.Record, refused.Text);
}

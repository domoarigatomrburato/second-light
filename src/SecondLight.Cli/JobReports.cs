using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Records;

namespace SecondLight.Cli;

/// <summary>The jobs that write, run through the service, and what they did in Core's words.</summary>
internal static class JobReports
{
    /// <summary>Installs <paramref name="install"/>, its progress shown, then reports how it ended.</summary>
    /// <returns>The exit code.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback, said.</exception>
    public static async Task<int> InstallAsync(GameService service, GameInstall install, CliOutput output, CancellationToken cancellationToken)
    {
        ProgressLines progress = new(output);
        RouteInstallOutcome outcome;
        try
        {
            outcome = await service.InstallAsync(install, null, progress, cancellationToken);
        }
        catch (InstallCancelledException cancelled)
        {
            progress.End();
            Failed(output, cancelled.Failed);
            throw;
        }
        finally
        {
            progress.End();
        }

        if (outcome is RouteTransactionRan { Outcome: InstallCommitted committed })
        {
            Committed(output, committed);
            return CliRunner.Done;
        }

        Stopped(output, outcome, cancellationToken);
        return CliRunner.Failed;
    }

    /// <summary>Uninstalls the game <paramref name="view"/> shows, from its record alone, and prints each action as it is done.</summary>
    /// <returns>The exit code.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled, after a <c>left</c> line per entry the record still lists.</exception>
    public static async Task<int> RemoveAsync(GameService service, GameView view, CliOutput output, CancellationToken cancellationToken)
    {
        output.Line("game", view.Entry.Name);
        UninstallOutcome outcome;
        try
        {
            outcome = await service.UninstallAsync(view.Entry, new PrintedLines(output.Out), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Left(output, await service.ReadFolderAsync(view.Entry.Folder, CancellationToken.None));
            throw;
        }

        if (outcome is UninstallFailed)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        return Removed(output, outcome);
    }

    // What the record of a stopped uninstall still lists.
    private static void Left(CliOutput output, GameView stopped)
    {
        foreach (RecordEntry entry in stopped.Record?.Record?.Entries ?? [])
        {
            output.Line("left", entry.Path);
        }
    }

    // How the uninstall ended, its actions printed as they were done, or why it did not run.
    private static int Removed(CliOutput output, UninstallOutcome outcome)
    {
        switch (outcome)
        {
            case UninstallFinished finished:
                output.Out.WriteLine(finished.Message);
                return finished.Complete ? CliRunner.Done : CliRunner.Failed;
            case UninstallFailed failed:
                output.Fail(failed.Note.Text);
                return CliRunner.Failed;
            case UninstallRefused refused:
                output.Fail(refused.Text);
                return CliRunner.Failed;
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "not an uninstall outcome");
        }
    }

    // Done, the files written, then each warning and note.
    private static void Committed(CliOutput output, InstallCommitted committed)
    {
        output.Out.WriteLine($"Done - {committed.FilesWritten} files written.");
        foreach (string warning in committed.Warnings)
        {
            output.Out.WriteLine("  ! " + warning);
        }

        foreach (string note in committed.Notes)
        {
            output.Out.WriteLine("  " + note);
        }
    }

    /// <summary>
    /// How an install that stopped ended, on one line: the note's text, whose first paragraph is the opening (what became of the
    /// folder) and whose second is why.
    /// </summary>
    public static void Failed(CliOutput output, InstallFailed failed) => output.Fail(failed.Note.Text.Replace("\n\n", " ", StringComparison.Ordinal));

    // Why an install that did not commit stopped.
    private static void Stopped(CliOutput output, RouteInstallOutcome outcome, CancellationToken cancellationToken)
    {
        switch (outcome)
        {
            case RouteTransactionRan { Outcome: InstallFailed failed }:
                cancellationToken.ThrowIfCancellationRequested();
                Failed(output, failed);
                break;
            case RouteRefused { Check: var check }:
                foreach (InstallBlocker blocker in check.Blockers)
                {
                    output.Fail(blocker.Text);
                }

                break;
            case RouteGatherFailed { Failure: var failure }:
                output.Fail(failure.Message);
                break;
            case RouteTransactionRan { Outcome: InstallRefused refused }:
                output.Fail(refused.Text);
                break;
        }
    }
}

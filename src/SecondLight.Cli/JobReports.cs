using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Library;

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

    /// <summary>Uninstalls <paramref name="game"/>, from its record alone, and prints each action as it is done.</summary>
    /// <returns>The exit code.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled while the uninstall failed: the run says it as any cancellation.</exception>
    public static async Task<int> RemoveAsync(GameService service, GameEntry game, CliOutput output, CancellationToken cancellationToken)
    {
        output.Line("game", game.Name);
        UninstallOutcome outcome;
        try
        {
            outcome = await service.UninstallAsync(game, new PrintedLines(output.Out), cancellationToken);
        }
        catch (UninstallCancelledException cancelled)
        {
            return Left(output, cancelled);
        }

        if (outcome is UninstallFailed)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        return Removed(output, outcome);
    }

    // A left line per entry the record of a stopped uninstall still lists, then how a taking back that rolled back ended.
    private static int Left(CliOutput output, UninstallCancelledException cancelled)
    {
        foreach (string path in cancelled.Left)
        {
            output.Line("left", path);
        }

        if (cancelled.Failed is { } failed)
        {
            output.Fail(failed.Note.OneLine);
        }

        return CliRunner.Cancelled;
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

    // How an install that stopped ended, on one line: the opening (what became of the folder), then why.
    private static void Failed(CliOutput output, InstallFailed failed) => output.Fail(failed.Note.OneLine);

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

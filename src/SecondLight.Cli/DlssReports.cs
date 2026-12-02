using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Library;

namespace SecondLight.Cli;

/// <summary>The DLSS update and restore original of one game (cli.md, "The DLSS update"), run through the service, and their lines.</summary>
internal static class DlssReports
{
    private const string Separator = "  ";

    /// <summary>Notes on standard error for the DLSS options given with an action that ignores them.</summary>
    public static void Ignored(CliRequest request, CliOutput output)
    {
        if (request.Families.Count > 0 && request.Action is not (CliAction.DlssUpdate or CliAction.DlssRestore))
        {
            output.Error.WriteLine("note: --family applies to --dlss-update and --dlss-restore only; ignored here");
        }

        if (request.AntiCheatAnyway && request.Action != CliAction.DlssUpdate)
        {
            output.Error.WriteLine("note: --anticheat-anyway applies to --dlss-update only; ignored here");
        }
    }

    /// <summary>Updates the game's runtimes of the families asked, then prints what it did.</summary>
    /// <returns>The exit code.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback, said.</exception>
    public static async Task<int> UpdateAsync(GameService service, GameEntry game, CliRequest request, CliOutput output, CancellationToken cancellationToken)
    {
        output.Line("game", game.Name);
        DlssUpdateOutcome outcome;
        try
        {
            outcome = await service.Dlss.UpdateAsync(new(game, request.Families, request.AntiCheatAnyway), null, cancellationToken);
        }
        catch (InstallCancelledException cancelled)
        {
            JobReports.Failed(output, cancelled.Failed);
            throw;
        }

        return Updated(output, outcome, request.Families);
    }

    // The update's lines, then how it ended.
    private static int Updated(CliOutput output, DlssUpdateOutcome outcome, IReadOnlyList<RuntimeFamily> families)
    {
        Newest(output, outcome.Newest, families);
        foreach (ReplacedRuntime file in outcome.Replaced)
        {
            output.Line("updated", Joined(file.Family, file.Path, $"{file.OldVersion} -> {file.NewVersion}{(file.BackedUp ? " (the game's own is kept beside it)" : "")}"));
        }

        foreach (SkippedRuntime file in outcome.Skipped)
        {
            output.Line("skipped", Joined(file.Family, file.Path, file.Reason));
        }

        Notes(output, outcome.Notes);
        if (outcome.Refusal is { Kind: DlssRefusalKind.AntiCheat } refused)
        {
            output.Fail(refused.Text);
            output.Line("hint", "--anticheat-anyway updates it anyway");
            return CliRunner.Failed;
        }

        return Ended(output, outcome.Refusal, $"Done - {outcome.Replaced.Count} runtimes updated.");
    }

    /// <summary>Puts the game's own runtimes of the families asked back, then prints each entry taken back.</summary>
    /// <returns>The exit code.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback, said.</exception>
    public static async Task<int> RestoreAsync(GameService service, GameEntry game, CliRequest request, CliOutput output, CancellationToken cancellationToken)
    {
        output.Line("game", game.Name);
        DlssRestoreOutcome outcome;
        try
        {
            outcome = await service.Dlss.RestoreAsync(game, request.Families, cancellationToken);
        }
        catch (InstallCancelledException cancelled)
        {
            JobReports.Failed(output, cancelled.Failed);
            throw;
        }

        foreach (RestoredRuntime file in outcome.Restored)
        {
            output.Line("restored", Joined(file.Family, file.Path, file.Report));
        }

        return Ended(output, outcome.Refusal, $"Done - {outcome.Restored.Count(file => file.Restored)} runtimes restored.");
    }

    // NVIDIA's newest of each family asked, once NVIDIA has answered.
    private static void Newest(CliOutput output, RuntimeStamps? newest, IReadOnlyList<RuntimeFamily> families)
    {
        foreach (RuntimeFamily family in Enum.GetValues<RuntimeFamily>().Where(family => families.Count == 0 || families.Contains(family)))
        {
            if (newest?.VersionOf(family) is { } version)
            {
                output.Line("newest", $"{RuntimeLabels.Of(family)}{Separator}{version} (NVIDIA SDK {newest.Tag.TrimStart('v')})");
            }
        }
    }

    private static void Notes(CliOutput output, IReadOnlyList<string> notes)
    {
        foreach (string note in notes)
        {
            output.Line("note", note);
        }
    }

    // Done, nothing to do (exit 0), or the refusal or failure (exit 1).
    private static int Ended(CliOutput output, DlssRefusal? refusal, string done)
    {
        switch (refusal)
        {
            case null:
                output.Out.WriteLine(done);
                return CliRunner.Done;
            case { Kind: DlssRefusalKind.Nothing }:
                output.Line("nothing", refusal.Text);
                return CliRunner.Done;
            default:
                output.Fail(refusal.Text);
                return CliRunner.Failed;
        }
    }

    private static string Joined(RuntimeFamily family, string path, string what) => string.Join(Separator, RuntimeLabels.Of(family), path, what);
}

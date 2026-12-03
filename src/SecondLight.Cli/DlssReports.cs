using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Games;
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

        foreach (AnywayRow row in DlssArguments.AnywayRows.Where(row => request.Anyway.Contains(row.Kind) && request.Action != CliAction.DlssUpdate))
        {
            output.Error.WriteLine($"note: {row.Name} applies to --dlss-update only; ignored here");
        }
    }

    /// <summary>Updates the game's runtimes of the families asked, then prints what it did; a folder with no executable is refused first, as an install is.</summary>
    /// <returns>The exit code.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback, said.</exception>
    public static async Task<int> UpdateAsync(GameService service, GameEntry game, CliRequest request, CliOutput output, CancellationToken cancellationToken)
    {
        if (game.Executable is null)
        {
            GameRun.NoExecutable(output, game);
            return CliRunner.Failed;
        }

        output.Line("game", game.Name);
        IReadOnlyCollection<RuntimeFamily> families = RuntimeFamilies.OrAll(request.Families);
        DlssUpdateOutcome outcome = await service.Dlss.UpdateAsync(
            new(game, families) { AllowAntiCheat = request.Anyway.Contains(DlssRefusalKind.AntiCheat), AllowKept = request.Anyway.Contains(DlssRefusalKind.Kept) },
            null,
            cancellationToken);
        return Updated(output, outcome, families);
    }

    // The update's lines, then how it ended.
    private static int Updated(CliOutput output, DlssUpdateOutcome outcome, IReadOnlyCollection<RuntimeFamily> families)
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

        // The transaction's warnings are notes on the command line (cli.md, "The DLSS update").
        Notes(output, [.. outcome.Notes, .. outcome.Warnings]);
        if (outcome.Refusal is { } refused && DlssArguments.AnywayRows.FirstOrDefault(row => row.Kind == refused.Kind) is { } anyway)
        {
            output.Fail(refused.Text);
            output.Line("hint", $"{anyway.Name} updates it anyway");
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
        DlssRestoreOutcome outcome = await service.Dlss.RestoreAsync(game, request.Families, cancellationToken);
        foreach (RestoredRuntime file in outcome.Restored)
        {
            output.Line("restored", Joined(file.Family, file.Path, file.Report));
        }

        return Ended(output, outcome.Refusal, $"Done - {outcome.Restored.Count(file => file.Restored)} runtimes restored.");
    }

    // NVIDIA's newest of each family asked, once NVIDIA has answered.
    private static void Newest(CliOutput output, RuntimeStamps? newest, IReadOnlyCollection<RuntimeFamily> families)
    {
        foreach (RuntimeFamily family in families)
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

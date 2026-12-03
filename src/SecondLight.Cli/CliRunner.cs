using System.Reflection;
using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Net;

namespace SecondLight.Cli;

/// <summary>
/// One run of the command line: the arguments parsed, then the game read and installed, checked or removed through the one
/// service. It decides nothing of its own; it prints what Core read and did.
/// </summary>
internal static class CliRunner
{
    /// <summary>Exit code: done, or <c>--check</c> found the game ready.</summary>
    public const int Done = 0;

    /// <summary>Exit code: refused or failed.</summary>
    public const int Failed = 1;

    /// <summary>Exit code: a usage error.</summary>
    public const int Usage = 2;

    /// <summary>Exit code: cancelled with Ctrl+C.</summary>
    public const int Cancelled = 130;

    /// <summary>The tool's version, as <c>--version</c> prints it and records name it.</summary>
    public static string Version { get; } =
        typeof(CliRunner).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    /// <summary>The one transport every request of the process goes through.</summary>
    public static SocketsHttpHandler Http() => NetHandler.Create(new NetOptions(Version));

    /// <summary>Runs <paramref name="arguments"/>.</summary>
    /// <param name="arguments">The arguments, the program's name left out.</param>
    /// <param name="host">Composes the data folder and the service, called only for a run on a game folder; it returns null where the command line does not run (any host but Windows).</param>
    /// <param name="output">Where it prints.</param>
    /// <param name="cancellationToken">Ctrl+C: an install rolls back, an uninstall finishes the entry it is on.</param>
    /// <returns>The exit code.</returns>
    public static Task<int> RunAsync(IReadOnlyList<string> arguments, Func<CliHost?> host, CliOutput output, CancellationToken cancellationToken)
    {
        CliArguments grammar = new();
        CliParse parse = grammar.Parse(arguments);
        return parse is CliRun { Request: var request }
            ? RunAsync(request, host, output, cancellationToken)
            : Task.FromResult(Answer(grammar, parse, output));
    }

    // What the tool answers without a game: a usage error, the usage text or the version.
    private static int Answer(CliArguments grammar, CliParse parse, CliOutput output)
    {
        switch (parse)
        {
            case CliUsageError usage:
                foreach (string error in usage.Errors)
                {
                    output.Fail(error);
                }

                return Usage;
            case CliHelp:
                output.Out.Write(grammar.Usage());
                return Done;
            case CliVersion:
                output.Out.WriteLine(Version);
                return Done;
            default:
                output.Error.Write(grammar.Usage());
                return Usage;
        }
    }

    // The game's entry read, then the action asked of it: the full view only for an install or a check.
    private static async Task<int> JobAsync(CliRequest request, CliHost host, CliOutput output, CancellationToken cancellationToken)
    {
        using GameService service = host.Service(new WaitingLine(output.Error));
        GameEntry game = await service.ReadFolderEntryAsync(request.Folder, cancellationToken);
        return request.Action switch
        {
            CliAction.Remove => await JobReports.RemoveAsync(service, game, output, cancellationToken),
            CliAction.DlssUpdate => await DlssReports.UpdateAsync(service, game, request, output, cancellationToken),
            CliAction.DlssRestore => await DlssReports.RestoreAsync(service, game, request, output, cancellationToken),
            _ => await GameRun.InstallOrCheckAsync(service, await service.ReadAsync(game, cancellationToken), request, host.DataFolder, output, cancellationToken),
        };
    }

    // A run on a game folder where the command line does not run.
    private static int NotHere(CliOutput output)
    {
        output.Fail("the command line runs on Windows only");
        return Failed;
    }

    // The run on a game folder; an error nothing below answers is one error line.
    private static async Task<int> RunAsync(CliRequest request, Func<CliHost?> compose, CliOutput output, CancellationToken cancellationToken)
    {
        try
        {
            if (compose() is not { } host)
            {
                return NotHere(output);
            }

            DlssReports.Ignored(request, output);
            return await JobAsync(request, host, output, cancellationToken);
        }
        catch (InstallCancelledException cancelled)
        {
            // A job stopped in its transaction: how it ended, on one line.
            output.Fail(cancelled.Failed.Note.OneLine);
            return Cancelled;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Cancelled;
        }
        catch (JobLockRefusedException refused)
        {
            output.Fail(refused.Message);
            return Failed;
        }
        catch (Exception failure) when (failure is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            output.Fail(failure.Message);
            return Failed;
        }
    }
}

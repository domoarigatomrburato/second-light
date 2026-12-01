using System.Runtime.InteropServices;
using System.Text;

namespace SecondLight.Cli;

internal static class Program
{
    /// <summary>The signals that cancel the run: Ctrl+C, Ctrl+Break (SIGQUIT on Windows) and the console closing (SIGTERM).</summary>
    internal static IReadOnlyList<PosixSignal> Interrupts { get; } = [PosixSignal.SIGINT, PosixSignal.SIGQUIT, PosixSignal.SIGTERM];

    /// <summary>
    /// Runs the arguments, composing the process only for a run on a game folder, and turns each interrupt into a cancellation:
    /// the run then exits 130. The console's encoding is put back as it was.
    /// </summary>
    public static async Task<int> Main(string[] args)
    {
        Encoding encoding = Console.OutputEncoding;
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            using CancellationTokenSource cancel = new();
            PosixSignalRegistration[] interrupts = [.. Interrupts.Select(signal => PosixSignalRegistration.Create(signal, Interrupt(cancel)))];
            try
            {
                CliOutput output = new(Console.Out, Console.Error, Terminal: !Console.IsOutputRedirected);
                return await CliRunner.RunAsync(args, CliRoot.Host, output, cancel.Token);
            }
            finally
            {
                foreach (PosixSignalRegistration interrupt in interrupts)
                {
                    interrupt.Dispose();
                }
            }
        }
        finally
        {
            Console.OutputEncoding = encoding;
        }
    }

    /// <summary>What an interrupt does: the process stays to finish the job's rollback, which cancelling <paramref name="cancel"/> starts.</summary>
    internal static Action<PosixSignalContext> Interrupt(CancellationTokenSource cancel) => context =>
    {
        context.Cancel = true;
        cancel.Cancel();
    };
}

using SecondLight.Core.Games;
using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Cli.Tests;

/// <summary>What a run printed and its exit code.</summary>
/// <param name="Code">The exit code.</param>
/// <param name="Out">Standard output, the game folder written as <c>&lt;game&gt;</c> and line ends as <c>\n</c>.</param>
/// <param name="Error">Standard error, the same way.</param>
internal sealed record CliResult(int Code, string Out, string Error);

/// <summary>
/// The command line over a service bed: a game folder, the tool's data folder and Windows faked, the components served, the job
/// lock the bed's own. Each run builds its own service, as a process does.
/// </summary>
internal sealed class CliBed : IDisposable
{
    /// <summary>A bed whose game folder holds <paramref name="files"/>, <c>Game.exe</c> importing Direct3D 12 unless they name one.</summary>
    public CliBed(TestContext context, params IEnumerable<TreeFile> files) => Bed = new(context, files);

    private CliBed(ServiceBed bed) => Bed = bed;

    /// <summary>A bed whose game folder holds no executable.</summary>
    public static CliBed WithoutExecutable(TestContext context) => new(ServiceBed.WithoutExecutable(context));

    public ServiceBed Bed { get; }

    /// <summary>The game folder.</summary>
    public string Root => Bed.Root;

    /// <summary>The run's host over the bed, its service built by <paramref name="service"/> (the bed's by default).</summary>
    public CliHost Host(Func<IProgress<JobWaiting>, GameService>? service = null) => new(Bed.Host.DataFolder, service ?? (waiting => Bed.Service(waiting)));

    /// <summary>The run's host over the bed on a machine with no network.</summary>
    public CliHost Offline() => Host(waiting => Bed.ServiceThrough(new Unplugged(), waiting));

#if WINDOWS
    /// <summary>
    /// The run's host as <see cref="CliRoot"/> composes it, over Windows' own running programs, folder access, machine registry
    /// and free space. The bed's stand in for the rest: the components it serves (tests are offline), its card (a runner has
    /// none), its signature check (the fixtures are not signed by NVIDIA), its user registry (never the real one of the machine
    /// running the test), its clock and choices, its throwaway local app data folder and System32, and its job lock.
    /// </summary>
    public CliHost Windows()
    {
        ServiceHost host = Bed.Host;
        return CliRoot.Host(new CliSeams(() => host.Http, Bed.Fakes.Card, host.Signatures, Bed.Fakes.User, host.Time, host.Choices, host.Folders, host.SystemFolder, Bed.ServiceOver));
    }
#endif

    /// <summary>Runs <paramref name="arguments"/>, output not a terminal.</summary>
    public Task<CliResult> RunAsync(CancellationToken cancellationToken, params string[] arguments) => RunAsync(new CliRunOptions(), cancellationToken, arguments);

    /// <summary>Runs <paramref name="arguments"/> as <paramref name="options"/> say.</summary>
    public async Task<CliResult> RunAsync(CliRunOptions options, CancellationToken cancellationToken, params string[] arguments)
    {
        using StringWriter output = options.Out ?? new StringWriter();
        using StringWriter error = options.Error ?? new StringWriter();
        int code = await CliRunner.RunAsync(arguments, () => options.NoHost ? null : options.Host ?? Host(), new(output, error, options.Terminal), cancellationToken);
        return new(code, Plain(output.ToString()), Plain(error.ToString()));
    }

    public void Dispose() => Bed.Dispose();

    // text with the bed's folders named for what they are and \n line ends, as the transcripts hold it.
    private string Plain(string text) => text
        .Replace(Bed.Root + Path.DirectorySeparatorChar, "<game>/", StringComparison.Ordinal)
        .Replace(Bed.Root, "<game>", StringComparison.Ordinal)
        .Replace(Bed.Host.DataFolder + Path.DirectorySeparatorChar, "<data>/", StringComparison.Ordinal)
        .Replace(Bed.Host.DataFolder, "<data>", StringComparison.Ordinal)
        .Replace(Environment.NewLine, "\n", StringComparison.Ordinal);
}

/// <summary>How a test runs the command line.</summary>
internal sealed record CliRunOptions
{
    /// <summary>Whether standard output is a terminal.</summary>
    public bool Terminal { get; init; }

    /// <summary>No host: a run on any host but Windows.</summary>
    public bool NoHost { get; init; }

    /// <summary>The host; the bed's when null.</summary>
    public CliHost? Host { get; init; }

    /// <summary>Standard output, when the test watches it as it is written.</summary>
    public StringWriter? Out { get; init; }

    /// <summary>Standard error, the same way.</summary>
    public StringWriter? Error { get; init; }
}

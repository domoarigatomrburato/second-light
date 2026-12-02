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

    // The service each run builds when the test names none; null for the bed's own.
    private Func<IProgress<JobWaiting>, GameService>? _service;

    // Whether disposing this disposes the service bed: not when another bed owns it.
    private bool _ownsBed = true;

    /// <summary>A bed whose game folder holds no executable.</summary>
    public static CliBed WithoutExecutable(TestContext context) => new(ServiceBed.WithoutExecutable(context));

    /// <summary>The command line over <paramref name="bed"/>, which its owner disposes, each run's service built by <paramref name="service"/>.</summary>
    public static CliBed Over(ServiceBed bed, Func<GameService> service) => new(bed) { _service = _ => service(), _ownsBed = false };

    public ServiceBed Bed { get; }

    /// <summary>The game folder.</summary>
    public string Root => Bed.Root;

    /// <summary>The run's host over the bed, its service built by <paramref name="service"/> (the bed's by default).</summary>
    public CliHost Host(Func<IProgress<JobWaiting>, GameService>? service = null) => new(Bed.Host.DataFolder, service ?? _service ?? (waiting => Bed.Service(waiting)));

    /// <summary>The run's host over the bed on a machine with no network.</summary>
    public CliHost Offline() => Host(waiting => Bed.ServiceThrough(new Unplugged(), waiting));

#if WINDOWS
    /// <summary>
    /// The run's host as <see cref="CliRoot"/> composes it, the bed's seams standing in where <see cref="CliSeams"/> lets a
    /// caller's, and a service holding the bed's job lock.
    /// </summary>
    public CliHost Windows()
    {
        ServiceHost fakes = Bed.Host;
        ServiceHost host = CliRoot.Service(new CliSeams(() => fakes.Http, fakes.Gpu, fakes.Signatures, fakes.User, fakes.Time, fakes.Choices, fakes.Folders, fakes.SystemFolder));
        return new(host.DataFolder, waiting => Bed.ServiceOver(host, waiting));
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
        return new(code, Plain(Bed, output.ToString()), Plain(Bed, error.ToString()));
    }

    public void Dispose()
    {
        if (_ownsBed)
        {
            Bed.Dispose();
        }
    }

    // text with bed's folders named for what they are and \n line ends, as the transcripts hold it.
    private static string Plain(ServiceBed bed, string text) => text
        .Replace(bed.Root + Path.DirectorySeparatorChar, "<game>/", StringComparison.Ordinal)
        .Replace(bed.Root, "<game>", StringComparison.Ordinal)
        .Replace(bed.Host.DataFolder + Path.DirectorySeparatorChar, "<data>/", StringComparison.Ordinal)
        .Replace(bed.Host.DataFolder, "<data>", StringComparison.Ordinal)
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

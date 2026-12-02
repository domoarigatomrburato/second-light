using SecondLight.Core.Tests.DlssUpdates;

namespace SecondLight.Cli.Tests;

/// <summary>The command line over an update bed: each run through a new service over the bed, NVIDIA served apart.</summary>
internal static class DlssRuns
{
    /// <summary>Runs <paramref name="arguments"/> on <paramref name="bed"/>, output not a terminal.</summary>
    public static async Task<CliResult> RunAsync(this UpdateBed bed, CancellationToken cancellationToken, params string[] arguments)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        int code = await CliRunner.RunAsync(arguments, () => new(bed.Service.Host.DataFolder, _ => bed.NewService()), new(output, error, false), cancellationToken);
        return new(code, CliBed.Plain(bed.Service, output.ToString()), CliBed.Plain(bed.Service, error.ToString()));
    }
}

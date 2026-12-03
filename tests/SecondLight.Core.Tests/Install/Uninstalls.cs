using SecondLight.Core.Install;

namespace SecondLight.Core.Tests.Install;

/// <summary>Uninstalls run on a transaction bed, as the DLSS 5 install's removal, with its steps, seam, clock and running programs.</summary>
internal static class Uninstalls
{
    /// <summary>
    /// Uninstalls the bed's install folder, as the service does (the DLSS 5 install removed), saying each line to
    /// <paramref name="lines"/>; the bed's shared places undo the changes outside the files, and with none, none is.
    /// </summary>
    public static Task<UninstallOutcome> UninstallAsync(this TransactionBed bed, CancellationToken cancellationToken, IProgress<string>? lines = null) =>
        bed.RemoveDlss5(lines).RemoveDlss5Async(bed.Tree.Root, bed.Tree.PathOf(bed.InstallFolder), "1.0.0-test", cancellationToken);

    /// <summary>Uninstalls <paramref name="installFolder"/> in <paramref name="gameFolder"/>, both relative to the bed's root.</summary>
    public static Task<UninstallOutcome> UninstallAsync(this TransactionBed bed, string gameFolder, string installFolder, CancellationToken cancellationToken) =>
        bed.RemoveDlss5(null).RemoveDlss5Async(bed.Tree.PathOf(gameFolder), bed.Tree.PathOf(installFolder), "1.0.0-test", cancellationToken);

    /// <summary>Uninstalls, which the test expects to end as <typeparamref name="T"/>.</summary>
    public static async Task<T> UninstallAsAsync<T>(this TransactionBed bed, CancellationToken cancellationToken)
        where T : UninstallOutcome
    {
        UninstallOutcome outcome = await bed.UninstallAsync(cancellationToken);
        return outcome as T ?? throw new AssertFailedException($"the uninstall ended as {outcome}, not {typeof(T).Name}");
    }

    /// <summary>Uninstalls, which the test expects to run to its end.</summary>
    public static Task<UninstallFinished> UninstallFinishedAsync(this TransactionBed bed, CancellationToken cancellationToken) =>
        bed.UninstallAsAsync<UninstallFinished>(cancellationToken);

    private static LayerTakeBack RemoveDlss5(this TransactionBed bed, IProgress<string>? lines) => new(bed.Parts()) { Lines = lines };
}

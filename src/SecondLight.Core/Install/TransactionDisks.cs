namespace SecondLight.Core.Install;

/// <summary>The disks a transaction's runs make their changes through, and the undo of the changes outside the files over them.</summary>
/// <param name="parts">What the transaction runs on; its shared places, when none, leave nothing outside the files undone.</param>
internal sealed class TransactionDisks(TransactionParts parts)
{
    /// <summary>Undoes the registrations and graphics preferences of one run, through its disk.</summary>
    public IOutsideWork Outside { get; } = OutsideWork.Of(parts.Shared, parts.Store, parts.Records, parts.Logger);

    /// <summary>A disk whose held files are tried with the atomic write's waits.</summary>
    public InstallDisk New() => new(parts.Records, parts.Steps, parts.Time, parts.Seam);

    /// <summary>A disk for a removal part way, a held file tried a little longer, as the uninstall does.</summary>
    public InstallDisk Removal() => RecordRemoval.NewDisk(parts.Records, parts.Steps, parts.Time, parts.Seam);

    /// <summary>
    /// The removal of the record in <paramref name="installFolder"/>, its changes, outside the files too, made through
    /// <paramref name="disk"/>; a person's uninstall when <paramref name="forUninstall"/>, its lines said to <paramref name="lines"/>.
    /// </summary>
    public RecordRemoval Removal(InstallDisk disk, string installFolder, bool forUninstall = false, IProgress<string>? lines = null) =>
        new(disk, Outside.For(disk, installFolder), parts.Logger) { ForUninstall = forUninstall, Lines = lines };

    /// <summary>
    /// The recovery of the transaction left open in <paramref name="installFolder"/>: a removal part way finished on the removal
    /// disk when <paramref name="removal"/>, else on a plain one, and only while <paramref name="gameRuns"/> says no.
    /// </summary>
    public TransactionRecovery Recovery(string installFolder, Failures failures, bool removal, Func<bool> gameRuns) =>
        Recovery(installFolder, failures, New, removal ? Removal() : New(), gameRuns);

    /// <summary>
    /// The recovery of the transaction left open in <paramref name="installFolder"/>, every change of it made through
    /// <paramref name="removal"/>'s <paramref name="disk"/>, a removal part way finished by <paramref name="removal"/>.
    /// </summary>
    public TransactionRecovery Recovery(string installFolder, Failures failures, InstallDisk disk, RecordRemoval removal, Func<bool> gameRuns) =>
        new(() => disk, installFolder, failures, Outside, removal, gameRuns, parts.Logger);

    private TransactionRecovery Recovery(string installFolder, Failures failures, Func<InstallDisk> newDisk, InstallDisk removalDisk, Func<bool> gameRuns) =>
        new(newDisk, installFolder, failures, Outside, Removal(removalDisk, installFolder), gameRuns, parts.Logger);

    /// <summary>One install's run, its plan's shared steps resolved against the registry and the layer folder.</summary>
    public InstallRun Run(Failures failures) => new(New, Outside, parts.Logger, failures, parts.Shared);

    /// <summary>Deletes the layer folder's files no registration needs any more; nothing without a layer folder.</summary>
    public Task CleanUpLayerFilesAsync() => Outside.CleanUpLayerFilesAsync(New());
}

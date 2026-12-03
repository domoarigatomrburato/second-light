using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// What a plan is (install.md, "Layers"): the route install, the DLSS update, or the taking back of a layer. A closed set; each
/// kind answers the questions the resolution, the checks, the journal and a failure ask of the plan.
/// </summary>
internal abstract record PlanKind
{
    private protected PlanKind()
    {
    }

    /// <summary>The route install: the DLSS 5 install, its parts from the plan's header.</summary>
    public static PlanKind Route { get; } = new RouteInstall();

    /// <summary>The DLSS update: its own entries, every other part of the record kept as it is.</summary>
    public static PlanKind DlssUpdate { get; } = new UpdateInstall();

    /// <summary>
    /// The layer the plan is: its entries are this layer's, and it keeps every entry of the other layer without naming it.
    /// </summary>
    public abstract RecordLayer Layer { get; }

    /// <summary>
    /// Whether the plan installs a DLSS 5 install of its own: its header's replay, notes and config edits go on the record, and a
    /// record whose replay is unknown refuses it. Only the route install's does.
    /// </summary>
    public virtual bool InstallsDlss5 => false;

    /// <summary>Whether the plan's record keeps every part of the record as it is but its entries: the DLSS update's layer's.</summary>
    public bool KeepsRecordParts => Layer == RecordLayer.DlssUpdate;

    /// <summary>
    /// Whether the report's notes and warnings are the record's, which a step it tolerated adds to (the DLSS 5 install's layer);
    /// else the plan's own, the record's kept as they are.
    /// </summary>
    public bool SaysRecord => Layer == RecordLayer.Dlss5;

    /// <summary>Whether a step naming a DLSS 5 install's entry, or a file in a folder that is not there, conflicts: never taken over, never created.</summary>
    public bool ChecksUpdateConflicts => Layer == RecordLayer.DlssUpdate;

    /// <summary>
    /// Whether the plan takes a layer back: a backup to put back that is not the file recorded, beside a file that is not the
    /// game's original again, refuses it before the journal (<see cref="BackupChangedException"/>).
    /// </summary>
    public virtual bool TakesBack => false;

    /// <summary>Whether the plan takes the DLSS 5 install back, every part of it with its entries.</summary>
    public virtual bool TakesBackDlss5 => false;

    /// <summary>Whether a placed file over a DLSS update entry takes the update's build over: the route install's.</summary>
    public virtual bool TakesOverUpdate => false;

    /// <summary>The note the plan's failure keeps, and the result the person sees: an install's, by default.</summary>
    public virtual InstallFailed Failed(Failures failures, Exception failure, FailureOutcome outcome) =>
        failures.Failed(FailureOperation.Install, failure, outcome);

    /// <summary>The taking back of <paramref name="layer"/>, whose cancellation the note says as <paramref name="cancelled"/>.</summary>
    public static TakeBackKind TakeBack(RecordLayer layer, string cancelled) => new(layer, cancelled);

    private sealed record RouteInstall : PlanKind
    {
        public override RecordLayer Layer => RecordLayer.Dlss5;

        public override bool InstallsDlss5 => true;

        public override bool TakesOverUpdate => true;
    }

    private sealed record UpdateInstall : PlanKind
    {
        public override RecordLayer Layer => RecordLayer.DlssUpdate;
    }
}

/// <summary>The taking back of a layer: no DLSS 5 install of its own, and a failure noted as an uninstall's.</summary>
/// <param name="Taken">The layer taken back.</param>
/// <param name="Cancelled">What the note says of a cancellation: restore original's or the uninstall's words.</param>
internal sealed record TakeBackKind(RecordLayer Taken, string Cancelled) : PlanKind
{
    public override RecordLayer Layer => Taken;

    public override bool TakesBack => true;

    public override bool TakesBackDlss5 => Taken == RecordLayer.Dlss5;

    public override InstallFailed Failed(Failures failures, Exception failure, FailureOutcome outcome) =>
        failures.TakeBackFailed(failure, outcome, Cancelled);
}

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>Every kind of line of every reader, so the report can enumerate what a rule may have read.</summary>
internal static class LineKinds
{
    /// <summary>The readers' lists, joined: a reader adds its static list here.</summary>
    public static IReadOnlyList<LineKind> All { get; } =
    [
        .. ReshadeLog.Kinds, .. FeedLog.Kinds, .. HostLog.Kinds, .. BridgeLog.Kinds,
        .. OptiScalerLog.Kinds, .. StandaloneLog.Kinds, .. RemixLog.Kinds,
    ];
}

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// What ReShade's last session says (diagnosis.md, "Every log and file the tool reads", the ReShade log's row): the session read as
/// <see cref="ReshadeLog.Kinds"/>, and the facts that span its lines.
/// </summary>
/// <param name="Session">The session's lines, by kind.</param>
internal sealed record ReshadeEvidence(SessionLines Session)
{
    /// <summary>The name ReShade registers the bridge add-on under; its registration ties the bridge's log to this session.</summary>
    public const string BridgeAddOn = "DLSS 5 Bridge";

    /// <summary>The session's last registration of the bridge add-on, or null when it has none.</summary>
    public LogLine? BridgeRegistered =>
        Session.Facts(ReshadeLog.AddOnRegistered).LastOrDefault(addOn => addOn.Value.Name.StartsWith(BridgeAddOn, StringComparison.Ordinal))?.Line;

    /// <summary>
    /// routes.py:1098: the last <c>[NRPRE]</c> line resets the add-on for a new device or a rebuilt swap chain and ReShade never shut
    /// down in order after it; null otherwise.
    /// </summary>
    public LogLine? EndedOnReset =>
        Session.Last(UpstreamLines.Reset) is { } reset
        && Session.Last(UpstreamLines.Said)?.Number == reset.Number
        && !Session.Of(ReshadeLog.Shutdown).Any(shutdown => shutdown.Number >= reset.Number)
            ? reset
            : null;

    /// <summary>The evidence in <paramref name="text"/>, the log's tail: its last session read as <see cref="ReshadeLog.Kinds"/>.</summary>
    public static ReshadeEvidence Of(string text) => new(SessionLines.Of(ReshadeLog.Session(text), ReshadeLog.Kinds));
}

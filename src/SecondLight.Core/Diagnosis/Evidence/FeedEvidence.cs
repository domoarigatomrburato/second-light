namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>The DLSS 5 add-on the feeder drives: <c>DLSS 5 add-on: &lt;file&gt; v&lt;version&gt; -- &lt;engine&gt;</c>.</summary>
/// <param name="File">The add-on's file as the line names it.</param>
/// <param name="Version">Its version (<c>v4.1.5</c>), or null when the line gives none.</param>
/// <param name="Engine">The engine's tag after <c>--</c> (<c>classic</c>), or null.</param>
internal sealed record FeedAddOn(string File, string? Version, string? Engine);

/// <summary>The motion-vector provider: <c>DLSS5_MV_PROVIDER=n (name) -> technique (state)</c>.</summary>
/// <param name="Number">The provider's number.</param>
/// <param name="Name">Its name.</param>
/// <param name="Technique">The technique it maps to, or null for the feeder's own estimator.</param>
/// <param name="State">The technique's state (<c>enabled</c>, <c>not installed</c>...), or null for the feeder's own estimator.</param>
internal sealed record MvProvider(int Number, string Name, string? Technique, string? State);

/// <summary>
/// What the feed log's last session says (diagnosis.md, "Every log and file the tool reads", the feed log's row): the session read
/// as <see cref="FeedLog.Kinds"/>, and the facts that span its lines.
/// </summary>
/// <param name="Session">The session's lines, by kind.</param>
internal sealed record FeedEvidence(SessionLines Session)
{
    /// <summary>chain.py:2245 to 2257: the last <c>stopped: &lt;reason&gt;</c> after the last frame delivered (any, with none), as the reason; null with none.</summary>
    public Fact<string>? StopAfterLastFrame
    {
        get
        {
            int frame = Session.Last(FeedLog.Decisive.FrameDelivered)?.Line.Number ?? -1;
            return Session.Facts(FeedLog.Decisive.Stopped).LastOrDefault(stop => stop.Line.Number >= frame);
        }
    }

    /// <summary>The evidence in <paramref name="text"/>, the log's tail: its last session read as <see cref="FeedLog.Kinds"/>.</summary>
    public static FeedEvidence Of(string text) => new(SessionLines.Of(FeedLog.Session(text), FeedLog.Kinds));
}

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// Whether a log describes this install: one whose newest write is older than the install, less a slack for the clocks of the
/// files and of the tool, describes the previous setup and is no evidence about this one (diagnosis.md, "Every log and file the
/// tool reads").
/// </summary>
internal static class LogFreshness
{
    /// <summary>The slack: a log written this long before the install still counts as written since it.</summary>
    public static readonly TimeSpan Slack = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Whether a file last written at <paramref name="lastWrite"/> is older than the install at <paramref name="installed"/> by more
    /// than <see cref="Slack"/>; false with no write time, which says nothing about its age.
    /// </summary>
    public static bool IsStale(DateTimeOffset? lastWrite, DateTimeOffset installed) => lastWrite < installed - Slack;
}

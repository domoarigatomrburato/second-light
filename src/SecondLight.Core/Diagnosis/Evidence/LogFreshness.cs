namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A log's age against the install.</summary>
internal enum LogAge
{
    /// <summary>There is no install time or no write time to date it by: nothing is said about its age.</summary>
    Undated,

    /// <summary>Written since the install, less the slack: evidence about this install.</summary>
    SinceInstall,

    /// <summary>Last written before the install, less the slack: it describes the previous setup, no evidence about this one.</summary>
    BeforeInstall,
}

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
    /// The age of a file last written at <paramref name="lastWrite"/> against the install at <paramref name="installed"/>;
    /// <see cref="LogAge.Undated"/> when either is not known.
    /// </summary>
    public static LogAge Of(DateTimeOffset? lastWrite, DateTimeOffset? installed) =>
        lastWrite is { } written && installed is { } at ? (written < at - Slack ? LogAge.BeforeInstall : LogAge.SinceInstall) : LogAge.Undated;
}

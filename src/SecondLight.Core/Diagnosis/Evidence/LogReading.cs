namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// What a reader made of one log (diagnosis.md, "Every log and file the tool reads"): how the file was found, the evidence read
/// off its text, or the exception that stopped the reader, which the diagnosis turns into a finding rather than an answer.
/// </summary>
/// <typeparam name="T">The reader's evidence.</typeparam>
/// <param name="State">Whether the file was missing, unreadable or read.</param>
/// <param name="Evidence">What the text says; null unless the file was read and the reader finished.</param>
/// <param name="Failure">The exception the reader stopped on; null unless it failed.</param>
/// <param name="Stale">Whether the log's newest write is older than the install (<see cref="LogFreshness"/>); false with no install time.</param>
/// <param name="LastWrite">The file's last write time, when it was read.</param>
/// <param name="Cut">Whether the cap cut the file.</param>
internal sealed record LogReading<T>(LogState State, T? Evidence, Exception? Failure, bool Stale, DateTimeOffset? LastWrite, bool Cut)
    where T : class;

/// <summary>Builds a <see cref="LogReading{T}"/>, catching a reader's exception at its edge.</summary>
internal static class LogReading
{
    /// <summary>
    /// <paramref name="read"/> applied to <paramref name="log"/>'s text when the file was read, dated against
    /// <paramref name="installed"/> (null when there is no install record, so nothing is dated against it).
    /// </summary>
    public static LogReading<T> Of<T>(LogText log, DateTimeOffset? installed, Func<string, T> read)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(read);
        bool stale = installed is { } at && LogFreshness.IsStale(log.LastWrite, at);
        if (log.State != LogState.Read)
        {
            return new LogReading<T>(log.State, null, null, stale, log.LastWrite, log.Cut);
        }

        try
        {
            return new LogReading<T>(log.State, read(log.Text), null, stale, log.LastWrite, log.Cut);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            return new LogReading<T>(log.State, null, failure, stale, log.LastWrite, log.Cut);
        }
    }
}

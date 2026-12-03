namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>What a reader answers: its evidence, or the exception that stopped it (a reader failure the diagnosis turns into a finding).</summary>
/// <typeparam name="T">The reader's evidence.</typeparam>
/// <param name="Evidence">The evidence; null when the reader failed.</param>
/// <param name="Failure">The exception caught at the reader's edge; null when it read.</param>
internal record EvidenceReading<T>(T? Evidence, Exception? Failure);

/// <summary>Builds <see cref="EvidenceReading{T}"/>s: every reader's edge, where its exception is caught.</summary>
internal static class EvidenceReading
{
    /// <summary>What <paramref name="read"/> answers, its exception caught; a cancellation and running out of memory go through.</summary>
    public static EvidenceReading<T> Of<T>(Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        try
        {
            return new(read(), null);
        }
        catch (Exception e) when (Caught(e))
        {
            return new(default, e);
        }
    }

    /// <summary>What <paramref name="read"/> answers, its exception caught; a cancellation and running out of memory go through.</summary>
    public static async Task<EvidenceReading<T>> OfAsync<T>(Func<Task<T>> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        try
        {
            return new(await read(), null);
        }
        catch (Exception e) when (Caught(e))
        {
            return new(default, e);
        }
    }

    private static bool Caught(Exception e) => e is not (OperationCanceledException or OutOfMemoryException);
}

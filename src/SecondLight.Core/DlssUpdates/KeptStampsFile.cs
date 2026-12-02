using System.Text.Json;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Storage;

namespace SecondLight.Core.DlssUpdates;

/// <summary>The stamps of NVIDIA's runtimes kept on disk: the last tag checked and each family's version, written atomically.</summary>
/// <param name="path">The file's full path, in the per-user cache.</param>
/// <param name="time">The clock the write's retries run on.</param>
/// <param name="logger">Where a file that could not be kept is said.</param>
internal sealed partial class KeptStampsFile(string path, TimeProvider time, ILogger logger)
{
    // A few short strings; anything larger was not written here.
    private const long MaxFileBytes = 64 * 1024;

    /// <summary>The kept stamps; a missing, damaged or foreign file is none.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<RuntimeStamps?> ReadAsync(CancellationToken cancellationToken)
    {
        KeptStamps? kept = await UntrustedJson.ReadAsync(path, MaxFileBytes, DlssUpdatesJsonContext.Default.KeptStamps, cancellationToken);
        if (kept is null || string.IsNullOrWhiteSpace(kept.Tag))
        {
            return null;
        }

        Dictionary<RuntimeFamily, string> versions = [];
        foreach ((string name, string? version) in kept.Versions)
        {
            if (RuntimeFamilies.Of(name) is not { } family || !IsVersion(version))
            {
                return null;
            }

            versions[family] = version;
        }

        return new(kept.Tag, versions);
    }

    /// <summary>Keeps the stamps. Keeping them only saves the next check its downloads, so a failure is logged and the answer stands.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task WriteAsync(RuntimeStamps stamps, CancellationToken cancellationToken)
    {
        var kept = KeptStamps.Of(stamps);
        try
        {
            await AtomicFile.WriteAsync(path, (file, token) => JsonSerializer.SerializeAsync(file, kept, DlssUpdatesJsonContext.Default.KeptStamps, token), check: null, time, cancellationToken);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                LogNotKept(logger, failure.GetType().Name);
            }
        }
    }

    // Two to four numbers of a fixed file info joined by dots, as the version reader writes them; Version alone would take signs and spaces.
    private static bool IsVersion(string? text) =>
        text is not null
        && text.All(c => char.IsAsciiDigit(c) || c == '.')
        && Version.TryParse(text, out Version? version)
        && new[] { version.Major, version.Minor, version.Build, version.Revision }.Max() <= ushort.MaxValue;

    [LoggerMessage(Level = LogLevel.Warning, Message = "The stamps of NVIDIA's runtimes could not be kept in the cache ({Reason})")]
    private static partial void LogNotKept(ILogger logger, string reason);
}

/// <summary>The stamps kept on disk: the tag, and each family's version by its file name.</summary>
internal sealed record KeptStamps(string Tag, Dictionary<string, string> Versions)
{
    public static KeptStamps Of(RuntimeStamps stamps) =>
        new(stamps.Tag, stamps.Versions.ToDictionary(pair => RuntimeFamilies.FileNameOf(pair.Key), pair => pair.Value, StringComparer.Ordinal));
}

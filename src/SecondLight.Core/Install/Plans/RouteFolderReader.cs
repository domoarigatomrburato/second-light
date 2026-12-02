using SecondLight.Core.Library.Protection;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>Reads what a game's folder says about the routes besides what the library keeps: the one place <see cref="RouteFolderFacts"/> is built.</summary>
internal static class RouteFolderReader
{
    /// <summary>
    /// Whether the game is a Capcom RE Engine game (its marker beside the executable or in the game folder), and whether the
    /// multi-frame generation unlock's loader can go in, whatever the route: the loader facts and the loader names beside the
    /// executable read as the survey reads them, with the record, and decided as the plan decides. On an RE Engine game
    /// <c>dinput8.dll</c> is REFramework's. A file that cannot be read leaves no name free. Reads only.
    /// </summary>
    /// <param name="gameFolder">The game folder, full.</param>
    /// <param name="installFolder">The install folder, full, at or below <paramref name="gameFolder"/>.</param>
    /// <param name="executable">The game's executable, full.</param>
    /// <param name="recorded">The record found in <paramref name="installFolder"/>; null when there is none.</param>
    /// <param name="cancellationToken">Stops the reads.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<RouteFolderFacts> ReadAsync(string gameFolder, string installFolder, string executable, RecordedInstall? recorded, CancellationToken cancellationToken)
    {
        bool reEngine = ReEngine.IsReEngine(Path.GetDirectoryName(executable) ?? installFolder, gameFolder);
        try
        {
            LoaderFolder loader = await LoaderFolder.ReadAsync(gameFolder, installFolder, executable, recorded, cancellationToken);
            return new(reEngine, MultiFrameGeneration.CanGoIn(loader, reframework: reEngine));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new(reEngine, LoaderNameFree: false);
        }
    }
}

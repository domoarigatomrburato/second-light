namespace SecondLight.Core.Platform;

/// <summary>Which running processes belong to a game: their executable image lies inside one of its folders.</summary>
internal static class RunningGames
{
    /// <summary>
    /// The processes whose image lies inside any of <paramref name="folders"/>, compared by whole path
    /// parts, ignoring case, either slash; a process whose image cannot be read is never one of them.
    /// </summary>
    public static IReadOnlyList<RunningProcess> Inside(IEnumerable<RunningProcess> processes, IEnumerable<string> folders)
    {
        string[] searched = [.. folders];
        return [.. processes.Where(process => process.ImagePath is { } image && searched.Any(folder => PathParts.IsAtOrBelow(folder, image)))];
    }

    /// <summary>
    /// A game's program running now from <paramref name="gameFolder"/> or <paramref name="installFolder"/>, each made full here
    /// and searched both as spelled and resolved through its links, since Windows reports an image by its final path: the one
    /// "is the game running" of install and uninstall. Null when none runs.
    /// </summary>
    public static RunningProcess? Of(IProcesses processes, string gameFolder, string installFolder)
    {
        ArgumentNullException.ThrowIfNull(processes);
        return Of(processes.List(), gameFolder, installFolder);
    }

    /// <summary>As <see cref="Of(IProcesses, string, string)"/>, over <paramref name="snapshot"/>, one listing taken for several games.</summary>
    public static RunningProcess? Of(IReadOnlyList<RunningProcess> snapshot, string gameFolder, string installFolder)
    {
        string[] folders = [gameFolder, installFolder];
        return Inside(snapshot, [.. folders.Select(Path.GetFullPath), .. folders.Select(ResolvedPath.Of)]) is [{ } first, ..] ? first : null;
    }
}

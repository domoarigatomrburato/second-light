namespace SecondLight.Core.Platform;

/// <summary>A folder's path after its junctions and symbolic links, so one folder reached two ways is one folder.</summary>
internal static class ResolvedPath
{
    // Deeper than any real chain of links; a loop stops here instead of running forever.
    private const int MaxLinks = 32;

    /// <summary>
    /// Follows every link along <paramref name="path"/>, part by part from the root, and the links
    /// along each target in turn. A part that cannot be read is kept as spelled.
    /// </summary>
    public static string Of(string path) => Of(path, Target, MaxLinks);

    /// <summary>As <see cref="Of(string)"/>, reading each link through <paramref name="target"/>: <see cref="PathResolver"/>'s memo.</summary>
    internal static string Of(string path, Func<string, string?> target) => Of(path, target, MaxLinks);

    /// <summary>
    /// As <see cref="Of(string)"/>, for a path that is untrusted input (a record's, one written by hand); null when it is
    /// empty, not a full path, or not a path at all.
    /// </summary>
    public static string? TryOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return null;
        }

        try
        {
            return Of(path);
        }
        catch (Exception unusable) when (unusable is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static string Of(string path, Func<string, string?> target, int linksLeft)
    {
        string full = PathParts.FullFolder(path);
        string current = Path.GetPathRoot(full) ?? "";
        foreach (string part in full[current.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Join(current, part);
            if (linksLeft > 0 && target(current) is { } linked)
            {
                current = Of(linked, target, --linksLeft);
            }
        }

        return Path.TrimEndingDirectorySeparator(current);
    }

    /// <summary>The full path the link at <paramref name="path"/> points to; null when it is no link or cannot be read.</summary>
    internal static string? Target(string path)
    {
        try
        {
            return new DirectoryInfo(path).LinkTarget is { } target ? Path.GetFullPath(target, Path.GetDirectoryName(path)!) : null;
        }
        catch (Exception e) when (DrivePaths.IsNotThere(e))
        {
            return null;
        }
    }
}

using SecondLight.Core.Storage;

namespace SecondLight.Core.Platform;

/// <summary>
/// A game is its install folder (the folder holding the executable the tool installs beside),
/// normalised, so one folder reached two ways is one game. A game moved to another folder is a new game.
/// </summary>
public sealed record GameIdentity
{
    // Of the SHA-256's 64 hex digits, the key keeps the first 32.
    private const int KeyDigits = 32;

    private GameIdentity(string folder)
    {
        Folder = folder;
        Key = FileDigest.Key(folder.Replace('/', '\\').ToUpperInvariant(), KeyDigits).ToUpperInvariant();
    }

    /// <summary>
    /// The install folder in the host's form: the final path after junctions and symbolic links, with
    /// the host's separators (<c>\</c> on Windows) and no trailing separator. On Windows,
    /// <see cref="Path.GetFullPath(string)"/> (through <see cref="ResolvedPath"/>) also expands an
    /// 8.3 part (<c>PROGRA~1</c>) to its long name; that is checked on Windows in M7.
    /// </summary>
    public string Folder { get; }

    /// <summary>
    /// The per-game state key: the first 32 hex digits, upper case, of the SHA-256 of the UTF-8 of
    /// <see cref="Folder"/> with <c>\</c> separators, upper-cased invariantly, so it is the same on every host.
    /// </summary>
    public string Key { get; }

    /// <summary>The game whose install folder is <paramref name="installFolder"/>, spelled with either slash.</summary>
    /// <exception cref="ArgumentException">The folder is empty.</exception>
    public static GameIdentity Of(string installFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installFolder);
        return new(ResolvedPath.Of(Spelled(installFolder)));
    }

    /// <summary>
    /// The game whose install folder is <paramref name="installFolder"/>, a folder written by hand; null when it does not
    /// normalise: empty, not a full path, or not a path at all.
    /// </summary>
    public static GameIdentity? TryOf(string? installFolder)
    {
        string? spelled = string.IsNullOrWhiteSpace(installFolder) ? null : Spelled(installFolder);
        if (spelled is null || !Path.IsPathFullyQualified(spelled))
        {
            return null;
        }

        try
        {
            return new(ResolvedPath.Of(spelled));
        }
        catch (ArgumentException)
        {
            // A character no path may hold.
            return null;
        }
    }

    /// <summary>Two identities are one game when their folders are equal, ordinal, ignoring case.</summary>
    public bool Equals(GameIdentity? other) => other is not null && string.Equals(Folder, other.Folder, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Folder);

    // The folder in the host's separators, spelled with either slash.
    private static string Spelled(string folder) => folder.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
}

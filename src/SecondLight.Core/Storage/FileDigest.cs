using System.Security.Cryptography;
using System.Text;

namespace SecondLight.Core.Storage;

/// <summary>The SHA-256 of a file on disk, streamed: the one hash every check of a file's content uses.</summary>
internal static class FileDigest
{
    private const int BufferSize = 1024 * 1024;

    /// <summary>The SHA-256 of the file at <paramref name="path"/>, as lowercase hex.</summary>
    /// <exception cref="IOException">The file cannot be read (missing, locked).</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<string> Sha256Async(string path, CancellationToken cancellationToken)
    {
        // A large buffer, so Windows issues one overlapped read per mebibyte rather than per 4 KB.
        await using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken));
    }

    /// <summary>The SHA-256 of <paramref name="bytes"/> held in memory, as lowercase hex.</summary>
    public static string Sha256(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>Whether the file at <paramref name="path"/> is there, <paramref name="size"/> bytes long, and hashes to <paramref name="sha256"/>.</summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<bool> HoldsAsync(string path, string sha256, long size, CancellationToken cancellationToken)
    {
        FileInfo file = new(path);
        return file.Exists && file.Length == size && SameHash(await Sha256Async(path, cancellationToken), sha256);
    }

    /// <summary>A key for <paramref name="text"/>: the first <paramref name="digits"/> lowercase hex digits of the SHA-256 of its UTF-8.</summary>
    public static string Key(string text, int digits) => Sha256(Encoding.UTF8.GetBytes(text))[..digits];

    /// <summary>Whether two hex hashes are one, whatever their case.</summary>
    public static bool SameHash(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}

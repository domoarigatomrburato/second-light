using System.Buffers;
using System.Text;
using SecondLight.Core.Graphics;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Install;

/// <summary>What a file under one of the proxy names carries, when it is not the previous install's.</summary>
internal enum ProxyContent
{
    /// <summary>ReShade.</summary>
    ReShade,

    /// <summary>OptiScaler installed by hand.</summary>
    OptiScaler,

    /// <summary>DXVK.</summary>
    Dxvk,

    /// <summary>REFramework.</summary>
    Reframework,

    /// <summary>Special K, which can load ReShade itself.</summary>
    SpecialK,

    /// <summary>Anything else: the game's own file, another injector.</summary>
    Other,
}

/// <summary>
/// Tells a component's DLL from a game's own file of the same name by what it carries: ReShade, DXVK and
/// REFramework each name themselves in their DLLs, which are over 1 MB, and OptiScaler's version resource names
/// its original file in UTF-16 whatever the file is called (what OptiScaler's own setup reads). With no install
/// record, this is how uninstall decides a proxy is one it may delete, and how an install tells what sits under
/// the name ReShade needs.
/// </summary>
internal static class ContentMarks
{
    /// <summary>ReShade's mark.</summary>
    public const string ReShade = "ReShade";

    /// <summary>DXVK's mark.</summary>
    public const string Dxvk = "DXVK";

    /// <summary>REFramework's mark.</summary>
    public const string Reframework = "REFramework";

    /// <summary>Special K's mark: an injector that can load ReShade, and names it.</summary>
    public const string SpecialK = "SpecialK";

    /// <summary>OptiScaler's original file name, which its version resource carries in UTF-16.</summary>
    public const string OptiScaler = KnownFiles.OptiScalerDll;

    private const long MinSize = 1 << 20;
    private const int ChunkSize = 4 << 20;

    // Every mark as the files carry it, in the order that decides: OptiScaler and Special K DLLs (the first two) may name
    // ReShade, and ReShade names neither. The components' names in ASCII, OptiScaler's file name in UTF-16.
    private static readonly (ProxyContent Kind, byte[] Bytes)[] _marks =
    [
        (ProxyContent.OptiScaler, Encoding.Unicode.GetBytes(OptiScaler)),
        (ProxyContent.SpecialK, Encoding.ASCII.GetBytes(SpecialK)),
        (ProxyContent.ReShade, Encoding.ASCII.GetBytes(ReShade)),
        (ProxyContent.Dxvk, Encoding.ASCII.GetBytes(Dxvk)),
        (ProxyContent.Reframework, Encoding.ASCII.GetBytes(Reframework)),
    ];

    private static readonly byte[][] _wanted = [.. _marks.Select(mark => mark.Bytes)];

    /// <summary>
    /// What the file at <paramref name="path"/> is, by the first of its marks in the order that decides;
    /// <see cref="ProxyContent.Other"/> when it carries none, is under 1 MB, is not there or cannot be read.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<ProxyContent> ProxyAsync(string path, CancellationToken cancellationToken)
    {
        bool[] found = await FindAsync(path, marks => marks[0], cancellationToken);
        int first = Array.IndexOf(found, true);
        return first < 0 ? ProxyContent.Other : _marks[first].Kind;
    }

    /// <summary>
    /// Whether the file at <paramref name="path"/> is one of <paramref name="kinds"/>: never when it carries OptiScaler's or
    /// Special K's mark, which make it theirs whatever else it names, as <see cref="ProxyAsync"/> decides; otherwise when it
    /// carries any of <paramref name="kinds"/>' marks. False when it is under 1 MB, not there or cannot be read.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<bool> IsAnyOfAsync(string path, IReadOnlyCollection<ProxyContent> kinds, CancellationToken cancellationToken)
    {
        bool[] found = await FindAsync(path, marks => marks[0] || marks[1], cancellationToken);
        return !found[0] && !found[1] && _marks.Where((_, at) => found[at]).Any(mark => kinds.Contains(mark.Kind));
    }

    // Which of the marks the file carries, the scan stopping once stop says so; none when it is under 1 MB, not there or cannot be read.
    private static async Task<bool[]> FindAsync(string path, Func<bool[], bool> stop, CancellationToken cancellationToken)
    {
        try
        {
            await using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
            return file.Length < MinSize ? new bool[_wanted.Length] : await ScanAsync(file, _wanted, stop, cancellationToken);
        }
        catch (Exception unreadable) when (DrivePaths.IsNotThere(unreadable))
        {
            return new bool[_wanted.Length];
        }
    }

    /// <summary>
    /// Which of <paramref name="wanted"/> <paramref name="file"/> carries, read from where it stands in 4 MiB chunks,
    /// never held whole, until <paramref name="stop"/> says what is found is enough or the file ends.
    /// </summary>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<bool[]> ScanAsync(Stream file, IReadOnlyList<byte[]> wanted, Func<bool[], bool> stop, CancellationToken cancellationToken)
    {
        bool[] found = new bool[wanted.Count];

        // Every mark is looked for in each chunk; chunks overlap by the longest mark's length less one, so a mark across two is found.
        int overlap = wanted.Max(mark => mark.Length) - 1;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(ChunkSize + overlap);
        try
        {
            int kept = 0;
            int read;
            while ((read = await file.ReadAsync(buffer.AsMemory(kept, ChunkSize), cancellationToken)) > 0)
            {
                int filled = kept + read;
                for (int at = 0; at < wanted.Count; at++)
                {
                    found[at] |= buffer.AsSpan(0, filled).IndexOf(wanted[at]) >= 0;
                }

                if (stop(found))
                {
                    break;
                }

                kept = Math.Min(overlap, filled);
                buffer.AsSpan(filled - kept, kept).CopyTo(buffer);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return found;
    }
}

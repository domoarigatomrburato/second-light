using SecondLight.Core.Executables;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Components.Mirror;

/// <summary>
/// The PE checks of the integrity table for a DLL taken raw from NVIDIA's SDK tree. The signer every
/// NVIDIA runtime carries is the catalog row's (<see cref="Catalog.CatalogEntry.Signer"/>).
/// </summary>
internal static class NvidiaFiles
{
    /// <summary>The smallest a real runtime is; anything smaller is a page or a stub.</summary>
    public const long MinRawSize = 200_000;

    /// <summary>The most one runtime may take: the largest published runtime with a wide margin.</summary>
    public const long MaxRawSize = 256L << 20;

    /// <summary>
    /// The raw-DLL checks: 200,000 bytes or more, <c>MZ</c>, a <c>PE\0\0</c> signature at the header's
    /// offset, machine <c>0x8664</c>. The refusal's words; <see langword="null"/> when the file passes.
    /// </summary>
    public static async Task<string?> CheckRawAsync(string path, CancellationToken cancellationToken)
    {
        string name = Path.GetFileName(path);
        long size = new FileInfo(path).Length;
        if (size < MinRawSize)
        {
            return Texts.Format("RawDllTooSmall", name, size);
        }

        try
        {
            using PeImage image = await PeImage.OpenAsync(path, cancellationToken);
            return image.Bitness == Bitness.Bits64 ? null : Texts.Format("RawDllNot64Bit", name);
        }
        catch (PeException failure)
        {
            return failure.Message;
        }
        catch (UnauthorizedAccessException failure)
        {
            return new PeException(PeFailure.Unreadable, path, failure).Message;
        }
    }
}

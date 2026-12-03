using System.Text;

namespace SecondLight.Core.Executables;

/// <summary>The DLL names in an executable's import and delay-load import tables.</summary>
internal static class ImportTables
{
    /// <summary>Descriptors read at most, so a table with no terminator ends.</summary>
    private const int MaxDescriptors = 1024;

    /// <summary>A DLL name is a short string; the bytes read for one, terminator included.</summary>
    private const int MaxNameBytes = 256;

    /// <summary>The span of a table's names read in one block at most; a name past it is read on its own.</summary>
    private const int MaxNameBlock = 64 * 1024;

    private static readonly Layout _static = new(DataDirectory.Import, DescriptorSize: 20, NameOffset: 12, NeedsRvaFlag: false);

    // Attributes bit 0 set means the descriptor holds RVAs; old linkers wrote virtual addresses,
    // which cannot be resolved without the image base, so those descriptors are skipped.
    private static readonly Layout _delay = new(DataDirectory.DelayImport, DescriptorSize: 32, NameOffset: 4, NeedsRvaFlag: true);

    public static Task<IReadOnlySet<string>> StaticAsync(PeImage image, CancellationToken cancellationToken) =>
        ReadAsync(image, _static, cancellationToken);

    public static Task<IReadOnlySet<string>> DelayAsync(PeImage image, CancellationToken cancellationToken) =>
        ReadAsync(image, _delay, cancellationToken);

    private static async Task<IReadOnlySet<string>> ReadAsync(PeImage image, Layout layout, CancellationToken cancellationToken)
    {
        List<long> nameRvas = [];
        if (image.DirectoryRva(layout.Directory) is { } rva)
        {
            // One read for the whole table; it stops short at the end of its section's raw data.
            byte[] table = await image.ReadRvaAsync(rva, layout.DescriptorSize * MaxDescriptors, cancellationToken);
            for (int at = 0; at + layout.DescriptorSize <= table.Length; at += layout.DescriptorSize)
            {
                ReadOnlySpan<byte> descriptor = table.AsSpan(at, layout.DescriptorSize);
                if (!descriptor.ContainsAnyExcept((byte)0))
                {
                    break;
                }

                if (layout.Resolvable(descriptor))
                {
                    nameRvas.Add(PeImage.U32(descriptor, layout.NameOffset));
                }
            }
        }

        HashSet<string> names = [with(StringComparer.OrdinalIgnoreCase), .. (await NamesAsync(image, nameRvas, cancellationToken)).Select(LowerCase)];
        return names;
    }

    // The names a linker writes side by side, read in one block from the lowest; a name the block does not hold whole (in another
    // section, or past the block's bound) is read on its own, so each name sees the bytes a read of its own would.
    private static async Task<List<string>> NamesAsync(PeImage image, List<long> rvas, CancellationToken cancellationToken)
    {
        List<string> names = [];
        if (rvas.Count == 0)
        {
            return names;
        }

        long first = rvas.Min();
        int wanted = (int)Math.Min(rvas.Max() - first + MaxNameBytes, MaxNameBlock);
        byte[] block = await image.ReadRvaAsync(first, wanted, cancellationToken);
        // A block shorter than asked ends where its section's raw data or the file ends, as a read of one name would.
        bool cut = block.Length < wanted;
        foreach (long rva in rvas)
        {
            long at = rva - first;
            string? name = at < block.Length && (cut || at + MaxNameBytes <= block.Length)
                ? PeImage.Ascii(block.AsSpan((int)at, (int)Math.Min(MaxNameBytes, block.Length - at)))
                : await image.ReadAsciiAsync(rva, MaxNameBytes, cancellationToken);
            if (name is { Length: > 0 })
            {
                names.Add(name);
            }
        }

        return names;
    }

    // Names are printable ASCII by now, so ASCII case rules are the whole story.
    private static string LowerCase(string name) =>
        string.Create(name.Length, name, static (lower, source) => Ascii.ToLower(source, lower, out _));

    private sealed record Layout(DataDirectory Directory, int DescriptorSize, int NameOffset, bool NeedsRvaFlag)
    {
        public bool Resolvable(ReadOnlySpan<byte> descriptor) => !NeedsRvaFlag || (PeImage.U32(descriptor, 0) & 1) != 0;
    }
}

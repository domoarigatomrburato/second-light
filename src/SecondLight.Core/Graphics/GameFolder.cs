using SecondLight.Core.Executables;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Graphics;

/// <summary>
/// The executable as read and the files beside it: what every rule of the decision consults.
/// The folder is listed once; files are read only when a rule asks.
/// </summary>
internal sealed class GameFolder
{
    private GameFolder(string executable, ExecutableReading reading, ApiSearch search, Dictionary<string, string> files, OwnedFiles owned)
    {
        Executable = executable;
        Folder = Path.GetDirectoryName(executable) ?? "";
        Search = search;
        Files = files;
        Written = Names(files, owned.IsListed);
        Ours = Names(files, owned.IsListedAsOurs);
        if (reading is ReadableExecutable readable)
        {
            Bitness = readable.Bitness;
            Imports = readable.Imports;
            DelayImports = readable.DelayImports;
        }
    }

    public string Executable { get; }

    public string Folder { get; }

    public ApiSearch Search { get; }

    /// <summary>Null for a protected executable, whose bitness is not known.</summary>
    public Bitness? Bitness { get; }

    public IReadOnlySet<string> Imports { get; } = new HashSet<string>();

    public IReadOnlySet<string> DelayImports { get; } = new HashSet<string>();

    /// <summary>The files directly in the executable's folder, by name ignoring case.</summary>
    public IReadOnlyDictionary<string, string> Files { get; }

    /// <summary>The names beside the executable that the install record lists as written by this tool, over the game's own file or not.</summary>
    public IReadOnlySet<string> Written { get; }

    /// <summary>The written names that are not the game's: the record keeps no original of the game's under them.</summary>
    public IReadOnlySet<string> Ours { get; }

    // Several rules ask about the same file within one decision: each is read once.
    private readonly Dictionary<string, Bitness?> _bitness = [with(StringComparer.Ordinal)];

    /// <param name="executable">The game's executable.</param>
    /// <param name="reading">What was read from it.</param>
    /// <param name="search">Where else the decision may look.</param>
    /// <param name="record">The install record found for the game, beside the executable or elsewhere in its folder, or null: the files it lists beside the executable are this tool's.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    public static GameFolder Open(string executable, ExecutableReading reading, ApiSearch search, RecordedInstall? record, CancellationToken cancellationToken)
    {
        string full = Path.GetFullPath(executable);
        string folder = Path.GetDirectoryName(full) ?? "";
        // A case-sensitive folder can hold two names Windows would take for one: the first in name order stands.
        var files = DrivePaths.FilesByName(folder, cancellationToken)
            .DistinctBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(path => Path.GetFileName(path), path => path, StringComparer.OrdinalIgnoreCase);
        return new GameFolder(full, reading, search, files, new OwnedFiles(record));
    }

    private static HashSet<string> Names(Dictionary<string, string> files, Func<string, bool> listed) =>
        files.Where(file => listed(file.Value)).Select(file => file.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The path of a file beside the executable that the game shipped (not ours), or null.</summary>
    public string? GameFile(string name) => !Ours.Contains(name) && Files.TryGetValue(name, out string? path) ? path : null;

    /// <summary>
    /// Whether the executable's process could load a file of this bitness: for a 32-bit executable only a
    /// 32-bit file is evidence, and an unreadable one (null) is none; any other bitness keeps every file.
    /// </summary>
    public bool Fits(Bitness? bitness) => Bitness != Executables.Bitness.Bits32 || bitness == Executables.Bitness.Bits32;

    /// <summary>Whether the executable's process could load the file at <paramref name="path"/>, as <see cref="Fits(Bitness?)"/> says.</summary>
    public async Task<bool> FitsAsync(string path, CancellationToken cancellationToken)
    {
        if (Bitness != Executables.Bitness.Bits32)
        {
            return true;
        }

        if (!_bitness.TryGetValue(path, out Bitness? bitness))
        {
            bitness = await PeImage.BitnessOfAsync(path, cancellationToken);
            _bitness[path] = bitness;
        }

        return Fits(bitness);
    }
}

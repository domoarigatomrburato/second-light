using System.Collections.Frozen;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A file the game wrote after the install.</summary>
/// <param name="Path">Where it is, relative to the folder named after the game (or the executable's folder) it was found under.</param>
/// <param name="LastWrite">Its last write time.</param>
internal sealed record GameWrite(string Path, DateTimeOffset LastWrite);

/// <summary>What the walk of the game's own files found.</summary>
/// <param name="Newest">The newest file the game wrote after the install; null when the walk found none.</param>
/// <param name="Entries">How many entries the walk looked at.</param>
/// <param name="Stopped">Whether a cap or the time budget left an entry or a folder unvisited.</param>
internal sealed record GameWrites(GameWrite? Newest, int Entries, bool Stopped);

/// <summary>
/// Did the game write anything since the install (diagnosis.md, "Did the game write anything since the install"): a bounded walk
/// of the per-user data folders named after the game and of the executable's folder tree. Evidence, never proof: a store update
/// writes into a game folder too.
/// </summary>
internal static class GameWritesWalk
{
    /// <summary>The most entries the walk looks at.</summary>
    public const int MaxEntries = 4_000;

    /// <summary>The most entries it looks at in one folder.</summary>
    public const int PerFolder = 400;

    // How many container folders the walk climbs above the executable's, and how many names it tries per root.
    private const int Parents = 3;
    private const int MaxNames = 6;

    /// <summary>How long the walk may take.</summary>
    public static readonly TimeSpan Budget = TimeSpan.FromSeconds(1);

    /// <summary>A file counts when written this long after the install.</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(60);

    // The folders under a game's folder where engines write: "" is the folder itself. Names are compared ignoring case, as NTFS
    // lists one folder for "Logs" and "logs".
    private static readonly string[] _looked =
    [
        "", "Saved/Logs", "Saved/SaveGames", "Saved/Config/WindowsClient", "Saved/Config/Windows", "Saved", "Logs", "Config", "SavedGames", "profiles",
        "UserData", "savegames",
    ];

    // The executable-stem endings an engine adds to the game's name, cut longest first.
    private static readonly string[] _shipping = ["-Win64-Shipping", "-WinGDK-Shipping", "-Win32-Shipping", "-Shipping"];

    private static readonly string[] _tails = ["Client", "Game", "_x64", "64"];

    // Folders an engine nests its executable in: the walk climbs out of them, and never takes them for the game's name.
    private static readonly FrozenSet<string> _containers =
        FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "binaries", "win64", "win32", "wingdk", "winarm64", "bin", "bin64", "x64", "x86", "retail", "shipping", "game");

    // Store, launcher and system folder names: never a game's.
    private static readonly FrozenSet<string> _notAName = _containers.Concat(
    [
        "common", "steamapps", "steamlibrary", "steam", "epic games", "gog galaxy", "gog games", "ubisoft", "ubisoft game launcher", "origin games",
        "ea games", "ea", "battle.net", "riot games", "amazon games", "xboxgames", "program files", "program files (x86)", "games", "program data",
    ]).ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    // The files this tool and the add-ons write while the game runs.
    private static readonly FrozenSet<string> _ours = FrozenSet.Create(
        StringComparer.OrdinalIgnoreCase,
        RecordNames.InstallRecord, ReshadeLog.FileName, ReshadeLog.PreviousFileName, FeedLog.FileName, HostLog.FileName, BridgeLog.FileName, OptiScalerLog.FileName,
        StandaloneLog.FileName, PlanNames.ReShadeIni, PlanNames.ReShadePreset, KnownFiles.OptiScalerIni, PlanNames.FeederConfig, "dlss5-feed-crash.dmp");

    // Our sidecars, anywhere in a name: backups, held and superseded files, the add-ons' .dlss5-* files.
    private static readonly string[] _ourParts = [".second-light-", ".dlss5-"];

    // Code and archives, whose times move with store updates, and temporary files.
    private static readonly string[] _notEvidence = [".dll", ".addon64", ".addon32", ".fx", ".fxh", ".asi", ".json", ".7z", ".zip", ".pdb", ".exe", ".tmp"];

    /// <summary>
    /// The per-user data roots under <paramref name="folders"/>: <c>%LOCALAPPDATA%</c>, <c>%LOCALAPPDATA%Low</c>, <c>%APPDATA%</c>,
    /// <c>Documents\My Games</c>, and <c>Saved Games</c> in <paramref name="userProfile"/>; each only when its folder is set.
    /// </summary>
    public static IReadOnlyList<string> UserDataRoots(HostFolders folders, string? userProfile)
    {
        ArgumentNullException.ThrowIfNull(folders);
        return
        [
            .. new[]
            {
                folders.LocalAppData,
                folders.LocalAppData is { } local ? Path.TrimEndingDirectorySeparator(local) + "Low" : null,
                folders.AppData,
                folders.Documents is { } documents ? Path.Join(documents, "My Games") : null,
                userProfile is null ? null : Path.Join(userProfile, "Saved Games"),
            }.OfType<string>(),
        ];
    }

    /// <summary>
    /// The names the game's per-user folder may have: the executable's stem without its engine ending, that stem less a
    /// <c>Client</c>, <c>Game</c>, <c>_x64</c> or <c>64</c>, then the install folder's name and its parents' while they are containers;
    /// never a store or launcher name, at most six.
    /// </summary>
    public static IReadOnlyList<string> UserDataNames(string installFolder, string executable)
    {
        string stem = Path.GetFileNameWithoutExtension(PathParts.FileName(executable));
        stem = _shipping.FirstOrDefault(ending => stem.EndsWith(ending, StringComparison.OrdinalIgnoreCase)) is { } cut ? stem[..^cut.Length] : stem;
        List<string> names = [stem, .. _tails.Where(tail => stem.Length > tail.Length && stem.EndsWith(tail, StringComparison.OrdinalIgnoreCase)).Select(tail => stem[..^tail.Length])];
        names.AddRange(Climb(installFolder).Select(Path.GetFileName).OfType<string>());
        return [.. names.Select(name => name.Trim()).Where(name => name.Length > 0 && !_notAName.Contains(name)).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxNames)];
    }

    /// <summary>
    /// The newest file the game wrote more than <see cref="Margin"/> after <paramref name="installed"/>: under each of
    /// <paramref name="userDataRoots"/> in the folders named after the game, then in the executable's folder and the named
    /// sub-folders of the containers above it, up to the game's root; at most <see cref="MaxEntries"/> entries, <see cref="PerFolder"/>
    /// per folder, for <see cref="Budget"/> by <paramref name="clock"/>. Our files (<paramref name="ours"/>, names or paths of the
    /// record's files, and the logs and settings the tool and the add-ons write), code and archives do not count.
    /// </summary>
    public static EvidenceReading<GameWrites> Walk(
        string installFolder, string executable, DateTimeOffset installed, IReadOnlyList<string> userDataRoots, IEnumerable<string> ours, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(userDataRoots);
        ArgumentNullException.ThrowIfNull(ours);
        ArgumentNullException.ThrowIfNull(clock);
        return EvidenceReading.Of(() =>
        {
            HashSet<string> recorded = [with(StringComparer.OrdinalIgnoreCase), .. ours.Select(PathParts.FileName)];
            Search search = new(installed + Margin, recorded, clock);
            foreach ((string shownFrom, string folder) in Places(installFolder, executable, userDataRoots))
            {
                if (!search.Look(shownFrom, folder))
                {
                    break;
                }
            }

            return new GameWrites(search.Newest, search.Entries, search.Stopped);
        });
    }

    // Where to look, each with the folder its finds are shown relative to: the per-user folders first (small, named after this game),
    // then the executable's folder and the named sub-folders of the containers above it.
    private static IEnumerable<(string ShownFrom, string Folder)> Places(string installFolder, string executable, IReadOnlyList<string> userDataRoots)
    {
        IReadOnlyList<string> names = UserDataNames(installFolder, executable);
        foreach (string game in userDataRoots.SelectMany(root => names.Select(name => Path.Join(root, name))).Where(DrivePaths.IsDirectory))
        {
            foreach (string below in _looked)
            {
                yield return (game, Path.Join(game, below));
            }
        }

        foreach ((string root, int depth) in Climb(installFolder).Select((root, depth) => (root, depth)))
        {
            foreach (string below in _looked.Where(below => below.Length > 0 || depth == 0))
            {
                yield return (root, Path.Join(root, below));
            }
        }
    }

    // The install folder, and its parents while the one below is a container folder: at the game's root the climb stops.
    private static IEnumerable<string> Climb(string installFolder)
    {
        string? folder = Path.TrimEndingDirectorySeparator(installFolder);
        for (int depth = 0; depth <= Parents && folder is not null; depth++)
        {
            yield return folder;
            if (!_containers.Contains(Path.GetFileName(folder)))
            {
                yield break;
            }

            folder = Path.GetDirectoryName(folder);
        }
    }

    private static bool IsOurs(string name, HashSet<string> recorded) =>
        _ours.Contains(name)
        || recorded.Contains(name)
        || _ourParts.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase))
        || _notEvidence.Any(extension => name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    // The walk's state: the entries looked at, the newest find, and whether a cap or the budget left an entry or a folder unvisited.
    private sealed class Search(DateTimeOffset after, HashSet<string> recorded, TimeProvider clock)
    {
        private readonly long _started = clock.GetTimestamp();

        public GameWrite? Newest { get; private set; }

        public int Entries { get; private set; }

        public bool Stopped { get; private set; }

        // Looks through the first entries of folder; false once a cap or the budget ends the walk with an entry left to look at.
        public bool Look(string shownFrom, string folder)
        {
            try
            {
                using IEnumerator<FileSystemInfo> entries = new DirectoryInfo(folder).EnumerateFileSystemInfos().GetEnumerator();
                for (int seen = 0; entries.MoveNext(); seen++)
                {
                    if (seen == PerFolder)
                    {
                        Stopped = true;
                        return true;
                    }

                    if (Entries == MaxEntries || Spent())
                    {
                        Stopped = true;
                        return false;
                    }

                    Entries++;
                    Consider(shownFrom, entries.Current);
                }
            }
            catch (Exception e) when (DrivePaths.IsNotThere(e))
            {
                // A folder that is not there, or cannot be listed, holds nothing to read.
            }

            return true;
        }

        private bool Spent() => clock.GetElapsedTime(_started) > Budget;

        private void Consider(string shownFrom, FileSystemInfo entry)
        {
            if (entry is FileInfo file && !IsOurs(file.Name, recorded) && file.LastWriteTimeUtc > after && (Newest is null || file.LastWriteTimeUtc > Newest.LastWrite))
            {
                Newest = new(Path.GetRelativePath(shownFrom, file.FullName), file.LastWriteTimeUtc);
            }
        }
    }
}

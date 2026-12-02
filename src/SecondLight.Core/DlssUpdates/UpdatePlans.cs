using SecondLight.Core.Archives;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>A game an update replaces runtimes of: its folders and record as read, the files to replace and NVIDIA's newest.</summary>
/// <param name="GameFolder">The game folder, full.</param>
/// <param name="InstallFolder">The install folder, full, where the record is.</param>
/// <param name="Game">The game, as the library read it.</param>
/// <param name="Recorded">The folder's record past the guards.</param>
/// <param name="Replaced">The files to replace, as step 2 read them.</param>
/// <param name="Newest">NVIDIA's newest, pinned for the run.</param>
internal sealed record UpdateTarget(string GameFolder, string InstallFolder, GameEntry Game, RecordedInstall? Recorded, IReadOnlyList<GameRuntime> Replaced, RuntimeStamps Newest);

/// <summary>
/// The update's plan (dlss-updates.md, "Update, one game", step 5): one placed file per runtime replaced, NVIDIA's, class
/// <c>component</c>, of the DLSS update layer; every other DLSS update entry kept as it is but one whose file and backup are
/// both gone, dropped with its line; the DLSS 5 install's entries and parts kept without being named.
/// </summary>
internal static class UpdatePlans
{
    /// <summary>The plan over <paramref name="gathered"/>, each family's file in the cache, and the lines of the entries it drops.</summary>
    /// <exception cref="IOException">A gathered file cannot be read.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<(InstallPlan Plan, IReadOnlyList<string> Dropped)> PlanAsync(UpdateTarget target, IReadOnlyDictionary<RuntimeFamily, string> gathered, string toolVersion, CancellationToken cancellationToken)
    {
        List<PlanStep> steps = [.. await PlacedAsync(target.Replaced, gathered, cancellationToken)];
        List<string> dropped = [];
        steps.AddRange(Kept(target, dropped));
        return (Plan(target, steps, toolVersion), dropped);
    }

    // NVIDIA's file placed over each runtime replaced.
    private static async Task<IReadOnlyList<PlaceFile>> PlacedAsync(IReadOnlyList<GameRuntime> replaced, IReadOnlyDictionary<RuntimeFamily, string> gathered, CancellationToken cancellationToken)
    {
        List<PlaceFile> placed = [];
        foreach (GameRuntime file in replaced)
        {
            string source = gathered[file.Family];
            placed.Add(new(file.Path, EntryClass.Component, (await FileFacts.OfAsync(source, cancellationToken))!, new CachedSource(source)));
        }

        return placed;
    }

    // A DLSS update plan: no replay, no components; the game's executable added to those the record lists.
    private static InstallPlan Plan(UpdateTarget target, IReadOnlyList<PlanStep> steps, string toolVersion)
    {
        string[] executables = target.Game.Executable is { } executable ? [Path.GetFileName(executable)] : [];
        return new(
            target.GameFolder,
            target.InstallFolder,
            new PlanHeader(toolVersion, executables, null, new Dictionary<string, string>(), [], [], []),
            [new PlanGroup(Texts.Text("DlssUpdateStep"), steps)])
        {
            Layer = RecordLayer.DlssUpdate,
        };
    }

    // Every other DLSS update entry kept, but one whose file and backup are both gone, whose line goes to dropped.
    private static IEnumerable<KeepEntry> Kept(UpdateTarget target, List<string> dropped)
    {
        InstallPaths paths = new(target.GameFolder);
        foreach (RecordEntry entry in Others(target, paths))
        {
            if (BothGone(paths, entry))
            {
                dropped.Add(Texts.Format("DlssBothGone", entry.Path));
            }
            else
            {
                yield return new KeepEntry(entry.Path);
            }
        }
    }

    // The DLSS update's entries inside the game folder that the update does not replace, by their recorded paths.
    private static IEnumerable<RecordEntry> Others(UpdateTarget target, InstallPaths paths)
    {
        HashSet<string> replaced = [with(StringComparer.OrdinalIgnoreCase), .. target.Replaced.Select(file => RecordPaths.Key(file.Path))];
        return [.. (target.Recorded?.Record?.Placed ?? []).Where(entry => entry.Layer == RecordLayer.DlssUpdate && !replaced.Contains(RecordPaths.Key(entry.Path)) && IsInside(paths, entry.Path))];
    }

    private static bool IsInside(InstallPaths paths, string path)
    {
        try
        {
            return paths.Contains(paths.Full(path));
        }
        catch (UnsafePathException)
        {
            return false;
        }
    }

    // An entry whose file and backup are both gone: nothing of the game's is left to keep.
    private static bool BothGone(InstallPaths paths, RecordEntry entry)
    {
        string full = paths.Full(entry.Path);
        return !File.Exists(full) && (entry.Original is null || !File.Exists(RecordPaths.BackupOf(full, entry.Original.Backup)));
    }
}

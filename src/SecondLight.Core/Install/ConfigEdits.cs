using SecondLight.Core.Install.Plans;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install;

/// <summary>
/// One key set in a config file the person owns: the edit journaled on the record before the file is rewritten, by the
/// <see cref="RewriteConfig"/> after its last key.
/// </summary>
/// <param name="Path">The file, relative to the game folder.</param>
/// <param name="Edit">What this run changes: the key's line as it found it.</param>
internal sealed record EditConfigKey(string Path, ConfigEdit Edit) : InstallAction(Path)
{
    public override IEnumerable<RecordEntry> Journal => [];

    public override IEnumerable<ConfigEdit> ConfigEdits => [Edit];

    /// <summary>An edit, not a file written: the file stays the person's.</summary>
    public override PreviewLists Preview => PreviewLists.None;

    public override RouteMessage? Outside => new("OutsideConfigEdit", Path, Edit.Key, Edit.Value);

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths) => [];
}

/// <summary>A config file the person owns rewritten once, with every key the plan sets in it, after the last one's edit.</summary>
/// <param name="Path">The file, relative to the game folder.</param>
/// <param name="Bytes">Its new bytes.</param>
internal sealed record RewriteConfig(string Path, ReadOnlyMemory<byte> Bytes) : InstallAction(Path)
{
    public override IEnumerable<RecordEntry> Journal => [];

    /// <summary>Said by its keys' edits.</summary>
    public override PreviewLists Preview => PreviewLists.None;

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths) => [Rewrite(paths.Full(Path), Bytes)];

    /// <summary>The file at <paramref name="full"/> rewritten as <paramref name="bytes"/>: to a temporary name, flushed, checked, renamed over it.</summary>
    public static WriteFile Rewrite(string full, ReadOnlyMemory<byte> bytes) => new(full, FileFacts.Of(bytes.Span), new GeneratedSource(bytes)) { Over = true };
}

/// <summary>
/// The config edits of one resolution: each <see cref="SetConfigKey"/> made concrete against its file, read once and edited key
/// after key, and the previous install's edits the plan makes again unchanged, which the new record carries.
/// </summary>
/// <param name="paths">The game folder.</param>
/// <param name="prior">The previous install.</param>
internal sealed class ConfigSteps(InstallPaths paths, PriorInstall prior)
{
    private readonly Dictionary<string, IniText> _files = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly List<ConfigEdit> _carried = [];

    /// <summary><paramref name="opening"/> with the previous install's edits of keys that already hold the value the plan sets.</summary>
    public InstallRecord Carrying(InstallRecord opening) => opening with { ConfigEdits = [.. _carried] };

    /// <summary>
    /// The edit of <paramref name="step"/>'s key, in its file as the plan's earlier keys left it; none when the key already
    /// holds the value, the previous install's edit of it then carried.
    /// </summary>
    /// <exception cref="IOException">The file is not there, or cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<IReadOnlyList<InstallAction>> EditAsync(SetConfigKey step, CancellationToken cancellationToken)
    {
        string full = step.FullIn(paths);
        if (!_files.TryGetValue(full, out IniText? text))
        {
            text = IniText.ParseOwned(await File.ReadAllBytesAsync(full, cancellationToken));
            _files.Add(full, text);
        }

        string relative = paths.Relative(full);
        if (text.SetOwned(relative, step.Section, step.Key, step.Value) is { } edit)
        {
            return [new EditConfigKey(relative, edit)];
        }

        _carried.AddRange(prior.ConfigEdits.Where(previous => previous.IsAt(relative, step.Section, step.Key)));
        return [];
    }

    /// <summary><paramref name="groups"/> with each edited file rewritten once, right after the edit of its last key.</summary>
    public IReadOnlyList<ResolvedGroup> Rewritten(IReadOnlyList<ResolvedGroup> groups)
    {
        HashSet<string> written = [with(StringComparer.OrdinalIgnoreCase)];
        ResolvedGroup[] rewritten = [.. groups];
        for (int group = rewritten.Length - 1; group >= 0; group--)
        {
            List<InstallAction> actions = [.. rewritten[group].Actions];
            for (int at = actions.Count - 1; at >= 0; at--)
            {
                if (actions[at] is EditConfigKey edit && written.Add(edit.Path))
                {
                    actions.Insert(at + 1, new RewriteConfig(edit.Path, _files[paths.Full(edit.Path)].ToBytes()));
                }
            }

            rewritten[group] = rewritten[group] with { Actions = actions };
        }

        return rewritten;
    }
}

/// <summary>
/// Puts config edits back by their records, through the run's disk so the write steps and a held file reach them: what
/// rollback, uninstall and the release of a replaced install's edits share, with or without the registry. Never cancelled.
/// </summary>
/// <param name="disk">Makes the changes.</param>
/// <param name="paths">The game folder the edits' files are relative to.</param>
internal sealed class ConfigEditUndo(InstallDisk disk, InstallPaths paths)
{
    /// <summary><paramref name="record"/> with only the config edits that could not be put back, its own and those it still releases.</summary>
    public async Task<InstallRecord> UndoneAsync(InstallRecord record) => record with
    {
        ConfigEdits = await UndoAsync(record.ConfigEdits),
        Releasing = record.Releasing is { } releasing ? releasing with { ConfigEdits = await UndoAsync(releasing.ConfigEdits) } : null,
    };

    /// <summary>
    /// Puts back <paramref name="edits"/>, file by file, each file read once and its edits put back the last first: a key that
    /// still holds the value written gets its line back (<see cref="IniText.Restore"/>); one the person changed, or a file gone,
    /// is theirs and settles the edit. A file is rewritten atomically, once, and never deleted.
    /// </summary>
    /// <returns>The edits whose file could not be read or rewritten, which stay on the record.</returns>
    public async Task<IReadOnlyList<ConfigEdit>> UndoAsync(IReadOnlyList<ConfigEdit> edits)
    {
        List<ConfigEdit> left = [];
        foreach (IGrouping<string, ConfigEdit> file in edits.GroupBy(edit => paths.Full(edit.File), StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                await RestoreAsync(file.Key, file);
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
                left.AddRange(file);
            }
        }

        return left;
    }

    private async Task RestoreAsync(string full, IEnumerable<ConfigEdit> edits)
    {
        if (!File.Exists(full))
        {
            return;
        }

        var text = IniText.ParseOwned(await File.ReadAllBytesAsync(full, CancellationToken.None));
        bool restored = false;
        foreach (ConfigEdit edit in edits.Reverse())
        {
            restored |= text.Restore(edit);
        }

        if (restored)
        {
            await disk.RunAsync(RewriteConfig.Rewrite(full, text.ToBytes()), CancellationToken.None);
        }
    }
}

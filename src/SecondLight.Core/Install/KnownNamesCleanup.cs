using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// Uninstall with no usable record: backups with the tool's suffixes put back, names unique to the tool's
/// components deleted, proxies deleted only when their content says they are ReShade, DXVK or REFramework (never
/// a hand-installed OptiScaler or Special K that names ReShade too), and names games commonly ship left with a
/// line saying so. With no record there is no hash to compare.
/// </summary>
/// <param name="disk">Makes the changes.</param>
/// <param name="logger">Where what was done is logged.</param>
/// <param name="lines">Where each line is said as it is reached; null for nowhere.</param>
internal sealed partial class KnownNamesCleanup(InstallDisk disk, ILogger logger, IProgress<string>? lines)
{
    private readonly UninstallReport _report = new(logger, lines);

    /// <summary>
    /// Cleans <paramref name="installFolder"/> up by known names, and puts back the backups of runtimes swapped
    /// elsewhere in <paramref name="gameFolder"/>. A damaged record (<paramref name="problem"/>) is first moved
    /// aside, kept as evidence.
    /// </summary>
    /// <exception cref="IOException">A change failed other than by a held file.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled before a change.</exception>
    public async Task<UninstallFinished> RunAsync(RecordProblem? problem, string gameFolder, string installFolder, CancellationToken cancellationToken)
    {
        installFolder = Path.GetFullPath(installFolder);
        LogNoRecord(logger, installFolder);
        if (problem is not null)
        {
            await KeepDamagedAsync(installFolder);
        }

        _report.Say(Texts.Text("UninstallNoRecord"));
        (List<string> backups, bool remix) = KnownNames.Scan(gameFolder, installFolder, cancellationToken);
        HashSet<string> restored = await RestoreAsync(gameFolder, backups);
        foreach (string full in KnownNames.PresentIn(installFolder, KnownNames.Ours).Where(full => !restored.Contains(full)))
        {
            await DeleteAsync(full, gameFolder);
        }

        await ByContentAsync(gameFolder, installFolder, restored, remix, cancellationToken);
        await LastAsync(installFolder, restored);
        return _report.Finished(outsideKept: false) with { WithoutRecord = true };
    }

    // The helper's own folder goes once the deletes left it empty, anything still in it keeping it; then the names
    // games ship themselves are said, left as they are.
    private async Task LastAsync(string installFolder, HashSet<string> restored)
    {
        await FolderCleanup.IfEmptyAsync(Path.Join(installFolder, RecordNames.HelperFolder), disk);
        foreach (string full in KnownNames.PresentIn(installFolder, KnownNames.CommonlyShipped).Where(full => !restored.Contains(full)))
        {
            _report.Say(Texts.Format("UninstallLineNotTold", Path.GetFileName(full)));
        }
    }

    // The report names a file by its path in the game folder, as a record does.
    private static string Relative(string gameFolder, string full) => RecordPaths.KeyBelow(gameFolder, full) ?? Path.GetFileName(full);

    /// <summary>Moves the damaged record aside, out of the next install's way: kept as evidence, never deleted.</summary>
    private async Task KeepDamagedAsync(string installFolder)
    {
        string record = InstallRecords.PathOf(installFolder);
        string aside = InstallPaths.FirstFree(record, CorruptFiles.Suffix);
        await disk.MoveAsync(record, aside, CancellationToken.None);
        LogDamagedKept(logger, installFolder, Path.GetFileName(aside));
        _report.Say(Texts.Format("UninstallDamagedKept", Path.GetFileName(aside)));
    }

    /// <summary>Puts each backup back over whatever is at its name, in one step; gives the names put back.</summary>
    private async Task<HashSet<string>> RestoreAsync(string gameFolder, IEnumerable<string> backups)
    {
        HashSet<string> restored = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (string backup in backups)
        {
            string original = KnownNames.OriginalOf(backup);
            string path = Relative(gameFolder, original);
            if (await _report.TryAsync(path, () => disk.PutBackAsync(backup, original)))
            {
                _ = restored.Add(original);
                _report.Say(Texts.Format("UninstallLineRestored", path), counts: true);
            }
        }

        if (restored.Count > 0)
        {
            _report.Say(Texts.Text("UninstallRestoredNoRecord"));
        }

        return restored;
    }

    // A d3d9.dll beside a Remix runtime is the runtime's: left alone, whatever it carries.
    private async Task ByContentAsync(string gameFolder, string installFolder, HashSet<string> restored, bool remix, CancellationToken cancellationToken)
    {
        foreach (ContentRule rule in KnownNames.ByContent)
        {
            string full = Path.GetFullPath(Path.Join(installFolder, rule.Path));
            if (restored.Contains(full) || !File.Exists(full))
            {
                continue;
            }

            if (remix && rule.IsD3d9)
            {
                _report.Say(Texts.Text("UninstallLineRemixRuntime"));
            }
            else if (await rule.SaysComponentAsync(full, cancellationToken))
            {
                await DeleteAsync(full, gameFolder);
            }
        }
    }

    private async Task DeleteAsync(string full, string gameFolder)
    {
        string path = Relative(gameFolder, full);
        if (await _report.TryAsync(path, () => disk.DeleteAsync(full, CancellationToken.None)))
        {
            _report.Say(Texts.Format("UninstallLineRemoved", path), counts: true);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No install record in {Folder}: cleaning up by known file names")]
    private static partial void LogNoRecord(ILogger logger, string folder);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The install record in {Folder} is damaged: kept as {Name}")]
    private static partial void LogDamagedKept(ILogger logger, string folder, string name);
}

/// <summary>A name a component's DLL may sit under, relative to the install folder, and what its content must say it is to go.</summary>
/// <param name="Path">The name.</param>
/// <param name="Kinds">What the file may be to go.</param>
internal sealed record ContentRule(string Path, params IReadOnlyCollection<ProxyContent> Kinds)
{
    /// <summary>Whether the name is <c>d3d9.dll</c>, in whatever folder: a Remix runtime's own name.</summary>
    public bool IsD3d9 => System.IO.Path.GetFileName(Path).Equals(KnownFiles.D3d9, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the file at <paramref name="full"/> is one of <see cref="Kinds"/> by what it carries.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<bool> SaysComponentAsync(string full, CancellationToken cancellationToken) =>
        ContentMarks.IsAnyOfAsync(full, Kinds, cancellationToken);
}

/// <summary>The names uninstall goes by with no record: the tool's own, those it cannot tell from a game's, and its backups.</summary>
internal static class KnownNames
{
    /// <summary>The names the reference lists beside the components' own (<c>installer.py:5433-5460</c>): their configs and shaders.</summary>
    private static readonly string[] _alsoOurs =
    [
        PlanNames.BridgeConfig, PlanNames.FeederConfig, PlanNames.Shaders + "/" + StandaloneComponent.StandaloneShader,
        PlanNames.Shaders + "/" + Path.GetFileName(BranchSnapshots.VortMotion), PlanNames.Textures + "/" + Path.GetFileName(BranchSnapshots.VortTexture),
    ];

    /// <summary>
    /// Names unique to the tool's components, relative to the install folder: every route's add-ons, the feeder's,
    /// GITC-Uplift's shaders and RTX40MFG-Unlock's files where their sources list them, and the reference's others;
    /// never the names games ship themselves, nor dgVoodoo2's, nor the standalone route's <c>nvngx.dll</c>, a name
    /// other tools use.
    /// </summary>
    public static readonly IReadOnlyList<string> Ours =
    [
        .. RouteAddOns.All.Where(name => !name.Equals(StandaloneComponent.StandaloneForwarder, StringComparison.OrdinalIgnoreCase))
            .Concat(FeederRelease.LooseNames.Select(FeederPath))
            .Concat(ListedComponents.UpliftShaders.Select(name => PlanNames.Shaders + "/" + name))
            .Concat(ListedComponents.MfgFiles)
            .Concat(ListedComponents.MfgFiles.Where(name => !name.EndsWith(".addon64", StringComparison.OrdinalIgnoreCase)).Select(name => FolderSurvey.Join(MultiFrameGeneration.Plugins, name)))
            .Concat(_alsoOurs)
            .Distinct(StringComparer.OrdinalIgnoreCase),
    ];

    /// <summary>Names games and people commonly have themselves: never deleted by name alone. No route writes a marker that proves one ours yet.</summary>
    public static readonly IReadOnlyList<string> CommonlyShipped = [KnownFiles.Dlss, KnownFiles.FrameGeneration, KnownFiles.NeuralRendering, PlanNames.ReShadeIni, PlanNames.ReShadePreset];

    /// <summary>
    /// Names a component's DLL may sit under, and what its content must say it is to go: ReShade's and DXVK's proxy
    /// names, DXVK's <c>d3d9.dll</c> in a Source engine game's renderer folders, and REFramework's loader. A hand-installed
    /// OptiScaler or Special K stays, whatever else it names.
    /// </summary>
    public static readonly IReadOnlyList<ContentRule> ByContent =
    [
        .. PlanNames.ReShadeProxies.Union(KnownFiles.DxvkProxies, StringComparer.OrdinalIgnoreCase).Select(name => new ContentRule(name, ProxyKinds(name))),
        .. SourceEngine.Folders.Select(folder => new ContentRule(FolderSurvey.Join(folder, KnownFiles.D3d9), ProxyContent.Dxvk)),
        new(KnownFiles.Dinput8, ProxyContent.Reframework),
    ];

    /// <summary>The suffixes of the tool's backups of a game's own file, both restored.</summary>
    private static readonly IReadOnlyList<string> _suffixes = [.. Enum.GetValues<BackupKind>().Select(OriginalFile.SuffixOf)];

    /// <summary>The swapped runtimes' backups, put back wherever in the game folder they are.</summary>
    private static readonly HashSet<string> _runtimeBackups = [with(StringComparer.OrdinalIgnoreCase), .. KnownFiles.NgxRuntimes.Select(name => name + RecordNames.BackupSuffix)];

    // What a file under one of ReShade's or DXVK's proxy names may be to go.
    private static ProxyContent[] ProxyKinds(string name) =>
    [
        .. PlanNames.ReShadeProxies.Contains(name, StringComparer.OrdinalIgnoreCase) ? [ProxyContent.ReShade] : Array.Empty<ProxyContent>(),
        .. KnownFiles.DxvkProxies.Contains(name, StringComparer.OrdinalIgnoreCase) ? [ProxyContent.Dxvk] : Array.Empty<ProxyContent>(),
    ];

    // The feeder's shader goes with ReShade's shaders, its helper in its own folder, the rest beside the game.
    private static string FeederPath(string name) => Path.GetExtension(name).ToUpperInvariant() switch
    {
        ".FX" => PlanNames.Shaders + "/" + name,
        ".EXE" => RecordNames.HelperFolder + "/" + name,
        _ => name,
    };

    // The tool's backups in the install folder, and a swapped runtime's anywhere in the game folder, in one bounded walk as detection makes it.
    /// <summary>
    /// The tool's backups to put back, from one bounded walk of the game folder as detection makes it, and whether
    /// an RTX Remix runtime is installed there.
    /// </summary>
    public static (List<string> Backups, bool Remix) Scan(string gameFolder, string installFolder, CancellationToken cancellationToken)
    {
        SharedListings listings = new();
        List<string> backups = Backups(gameFolder, installFolder, listings, cancellationToken);
        return (backups, RemixRuntime.Find([installFolder, gameFolder], listings, cancellationToken) is not null);
    }

    /// <summary>The files of <paramref name="names"/> there are in <paramref name="installFolder"/>, full.</summary>
    public static IEnumerable<string> PresentIn(string installFolder, IEnumerable<string> names) =>
        names.Select(name => Path.GetFullPath(Path.Join(installFolder, name))).Where(File.Exists);

    private static List<string> Backups(string gameFolder, string installFolder, SharedListings listings, CancellationToken cancellationToken) =>
    [
        .. RuntimeWalk.Search(gameFolder, IsBackupName, [], listings, cancellationToken).Hits
            .Select(hit => Path.GetFullPath(hit.Path))
            .Where(full => _runtimeBackups.Contains(Path.GetFileName(full)) || PathParts.IsAtOrBelow(installFolder, full))
            .Distinct(StringComparer.OrdinalIgnoreCase),
    ];

    private static bool IsBackupName(string name) =>
        _suffixes.Any(suffix => name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

    /// <summary>The game's file <paramref name="backup"/>, named by one of the tool's suffixes, keeps.</summary>
    public static string OriginalOf(string backup) =>
        backup[..^_suffixes.First(suffix => backup.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)).Length];
}

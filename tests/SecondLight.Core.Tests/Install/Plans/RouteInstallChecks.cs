using System.IO.Enumeration;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>What a preview must leave as it was: the game folder, the tool's data folder, the download cache, and the network unasked.</summary>
internal sealed class Untouched(PlanBed bed, GatherBed gather)
{
    private readonly int _requests = gather.Components.Server.Requests.Count;
    private readonly TreeSnapshot _data = TreeSnapshot.Of(bed.Bed.DataFolder);
    private readonly string _cache = Listing(gather.Components.Net.CacheRoot);

    /// <summary>The game folder as it was.</summary>
    public TreeSnapshot Folder { get; } = bed.Bed.Snapshot();

    /// <summary>Fails the test unless nothing changed and no request was made since, naming <paramref name="what"/>.</summary>
    public void AssertSame(string what)
    {
        Assert.AreEqual(_requests, gather.Components.Server.Requests.Count, $"{what} made a request");
        AssertFolderSame(what);
        Assert.AreEqual(_cache, Listing(gather.Components.Net.CacheRoot), $"{what} changed the download cache");
    }

    /// <summary>Fails the test unless the game folder and the data folder are as they were, naming <paramref name="what"/>.</summary>
    public void AssertFolderSame(string what)
    {
        Assert.IsNull(Folder.Difference(bed.Bed.Snapshot()), $"{what} changed the game folder");
        Assert.IsNull(_data.Difference(TreeSnapshot.Of(bed.Bed.DataFolder)), $"{what} changed the data folder");
    }

    /// <summary>Uninstalls, then fails the test unless the game folder is as it was, byte for byte, but for the files edited in place.</summary>
    public Task AssertUninstallLeavesItAsync(CancellationToken cancellationToken) => bed.AssertUninstallLeavesAsync(Folder, cancellationToken, OwnFiles.EditedInPlace);

    /// <summary>
    /// Fails the test unless the install that ended as <paramref name="outcome"/> committed, as <paramref name="preview"/> said
    /// it would, exactly the preview's changes.
    /// </summary>
    public void AssertAsPreviewed(RoutePreview preview, RouteInstallOutcome outcome)
    {
        Assert.IsTrue(preview.Check.CanInstall, $"the preview refused: {preview.Check.Lines()}");
        Assert.IsTrue(outcome is RouteTransactionRan { Outcome: InstallCommitted }, RouteOutcomes.Said(outcome));
        Assert.AreEqual("", PreviewedChanges.Mismatch(preview.Check, Folder, bed.Bed.Snapshot()));
    }

    // Every file below root, by name, size and modified time: a download the cache took or dropped, without reading its bytes.
    private static string Listing(string root) =>
        string.Join("\n", new DirectoryInfo(root).EnumerateFiles("*", SearchOption.AllDirectories).Select(file => $"{Path.GetRelativePath(root, file.FullName)} {file.Length} {file.LastWriteTimeUtc.Ticks}").Order(StringComparer.Ordinal));
}

/// <summary>A preview's lists against what an install did to the folder, read from snapshots before and after.</summary>
internal static class PreviewedChanges
{
    /// <summary>
    /// How what the install did differs from what the preview of <paramref name="check"/> said; empty when it does not. The files written
    /// are the preview's, a pattern line standing for exactly the files it matches that no other line names; the files whose
    /// keys were edited changed in place; each file backed up is under a backup name with its bytes; what was cleaned up and
    /// not written again is gone.
    /// </summary>
    public static string Mismatch(InstallCheck check, TreeSnapshot before, TreeSnapshot after)
    {
        var preview = InstallPreview.Of(check);
        TreeChange change = before.Change(after);
        string[] edited = Edited(check);
        string[] backups = Backups(preview);
        string[] written = [.. change.Added.Concat(change.Changed).Except([RecordNames.InstallRecord, .. edited, .. backups], StringComparer.OrdinalIgnoreCase)];
        string[] listed = [.. preview.Written.Where(file => !file.IsPattern).Select(file => file.Path)];
        string[] patterns = [.. preview.Written.Where(file => file.IsPattern).Select(file => file.Path)];
        string[] byPattern = [.. written.Except(listed, StringComparer.OrdinalIgnoreCase)];
        return string.Join("; ", new[]
        {
            Differ("listed and not written", listed.Except(written, StringComparer.OrdinalIgnoreCase)),
            Differ("written and no pattern matches", byPattern.Where(path => !patterns.Any(pattern => Matches(pattern, path)))),
            Differ("patterns matching nothing written", patterns.Where(pattern => !byPattern.Any(path => Matches(pattern, path)))),
            Differ("edited and not changed", edited.Except(change.Changed, StringComparer.OrdinalIgnoreCase)),
            Differ("backed up and no backup holds it", preview.BackedUp.Where(path => !backups.Any(backup => backup.StartsWith(path, StringComparison.OrdinalIgnoreCase) && after.HashOf(backup) is { } kept && kept == before.HashOf(path)))),
            Differ("gone and not cleaned up", change.Removed.Except(preview.CleanedUp, StringComparer.OrdinalIgnoreCase)),
            Differ("cleaned up and still there", preview.CleanedUp.Except(written, StringComparer.OrdinalIgnoreCase).Where(path => after.HashOf(path) is not null && after.HashOf(path) == before.HashOf(path))),
        }.Where(part => part.Length > 0));
    }

    // The files whose keys the install edits.
    private static string[] Edited(InstallCheck check) =>
        [.. check.Resolved!.Actions.OfType<EditConfigKey>().Select(edit => edit.Path).Distinct(StringComparer.OrdinalIgnoreCase)];

    // Every name a backup of a file the preview backs up may have.
    private static string[] Backups(InstallPreview preview) =>
        [.. preview.BackedUp.SelectMany(path => Enum.GetValues<BackupKind>().Select(kind => path + OriginalFile.SuffixOf(kind)))];

    // A pattern line's folder and names, any case, against a written file's path.
    private static bool Matches(string pattern, string path) => FileSystemName.MatchesSimpleExpression(pattern, path, ignoreCase: true);

    private static string Differ(string label, IEnumerable<string> paths) =>
        paths.Any() ? $"{label}: {string.Join(", ", paths)}" : "";
}

/// <summary>The game's and the person's own files a survival test plants under the names an install touches.</summary>
internal static class OwnFiles
{
    /// <summary>When the game last changed its files.</summary>
    public static readonly DateTimeOffset GameTime = new(2024, 5, 6, 7, 8, 9, TimeSpan.Zero);

    /// <summary>The person's own <c>ReShade.ini</c>: their search path and the preset they named.</summary>
    public const string ReShadeIni = "[GENERAL]\r\nEffectSearchPaths=C:\\mine\\**\r\nPresetPath=.\\Mine.ini\r\n\r\n[INPUT]\r\nKeyOverlay=36,0,0,0\r\n";

    /// <summary>The person's own preset.</summary>
    public const string Preset = "Techniques=SMAA@SMAA.fx\r\n\r\n[SMAA.fx]\r\nEdgeDetectionThreshold=0.05\r\n";

    /// <summary>The person's own <c>OptiScaler.ini</c>.</summary>
    public const string OptiScalerIni = "[Upscalers]\r\nDx12Upscaler=xess\r\n\r\n[FrameGen]\r\nEnabled=false\r\n";

    /// <summary>The files an install edits in place, key by key, and its uninstall puts back: byte for byte, with a new modified time.</summary>
    public static readonly string[] EditedInPlace = [RecordNames.InstallRecord, "ReShade.ini", "Mine.ini", "OptiScaler.ini", "rtx.conf", "bin/rtx.conf"];

    /// <summary>
    /// The game's own file under each of <paramref name="touched"/>, every other one read-only, all from <see cref="GameTime"/>:
    /// a ReShade the person installed under a name ReShade loads as, a DLL of the game's under any other binary's name, text
    /// for the rest; and the person's <c>ReShade.ini</c>, preset and <c>OptiScaler.ini</c>. Left out: the tool's own names
    /// (a backup, a held file), which a file the record does not vouch for may not hold, and the names the person's own frame
    /// generation files go in under, which a file of another refuses (routes.md, "Frame generation").
    /// </summary>
    public static IEnumerable<TreeFile> Under(PlanBed bed, IEnumerable<string> touched) =>
        touched
            .Where(path => !IsToolName(path) && !IsOwnFrameGeneration(bed, path) && !path.Equals("ReShade.ini", StringComparison.OrdinalIgnoreCase) && !path.Equals("OptiScaler.ini", StringComparison.OrdinalIgnoreCase))
            .Select((path, index) => TreeFile.Bytes(path, Bytes(path)) with { ReadOnly = index % 2 == 0, Modified = GameTime })
            .Concat(
            [
                TreeFile.Text("ReShade.ini", ReShadeIni) with { Modified = GameTime },
                TreeFile.Text("Mine.ini", Preset) with { Modified = GameTime },
                TreeFile.Text("OptiScaler.ini", OptiScalerIni) with { ReadOnly = true, Modified = GameTime },
            ]);

    private static bool IsToolName(string path) =>
        new[] { RecordNames.BackupSuffix, RecordNames.DlssOffSuffix, RecordNames.HeldSuffix }.Any(suffix => path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

    private static bool IsOwnFrameGeneration(PlanBed bed, string path) =>
        bed.Settings.OwnFrameGeneration is { } files && files.FileNames().Contains(path, StringComparer.OrdinalIgnoreCase);

    private static byte[] Bytes(string path) => Path.GetExtension(path).ToUpperInvariant() switch
    {
        ".DLL" when PlanNames.ReShadeProxies.Contains(path, StringComparer.OrdinalIgnoreCase) => Markers.ReShadeDll,
        ".DLL" or ".ADDON64" or ".ADDON32" or ".EXE" or ".ASI" => GameFolders.Dll("the game's own " + path),
        _ => System.Text.Encoding.UTF8.GetBytes($"the game's own {path}\r\n"),
    };
}

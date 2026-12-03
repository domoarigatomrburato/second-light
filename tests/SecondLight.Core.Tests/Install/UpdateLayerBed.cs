using System.Text.Json;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Executables;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.DlssUpdates;
using SecondLight.Core.Tests.Records;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.SharedBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// A game whose DLSS runtimes the DLSS update replaces (install.md, "Layers"): one under the engine's plugin folder, one beside
/// the executable in <c>Binaries/Win64</c>, the install folder. Update plans written by hand, a route install with every part
/// outside its entries, the taking back of a layer, and what two beds are compared by.
/// </summary>
internal static class UpdateLayerBed
{
    public const string Dlss = "Engine/Plugins/DLSS/Win64/nvngx_dlss.dll";
    public const string Dlssg = "Binaries/Win64/nvngx_dlssg.dll";
    public const string Program = "Binaries/Win64/Game.exe";
    public const string RouteDxgi = "Binaries/Win64/dxgi.dll";
    public const string RouteShader = "Binaries/Win64/reshade-shaders/x.fx";

    public static readonly byte[] GameDlss = GameFolders.Dll("the game's dlss");
    public static readonly byte[] GameDlssg = GameFolders.Dll("the game's dlssg");
    public static readonly byte[] NvidiaDlss = GameFolders.Dll("NVIDIA's newest dlss");
    public static readonly byte[] NvidiaDlssg = GameFolders.Dll("NVIDIA's newest dlssg");
    public static readonly byte[] NewerDlss = GameFolders.Dll("NVIDIA's dlss, newer still");
    public static readonly byte[] PatchedDlss = GameFolders.Dll("the game's dlss, patched");
    public static readonly byte[] RouteDlss = GameFolders.Dll("the route's pinned dlss");

    private static readonly byte[] _dxgi = GameFolders.Dll("the route's dxgi");
    private static readonly byte[] _shader = "float4 main() : SV_Target { return 1; }"u8.ToArray();

    /// <summary>The game's files, each modified at <see cref="Switches.GameTime"/>: what a record keeps of an original is the same in every bed.</summary>
    public static TreeFile[] GameFiles =>
    [
        TreeFile.Bytes(Program, GameFolders.Dll("the game")) with { Modified = Switches.GameTime },
        TreeFile.Bytes(Dlss, GameDlss) with { Modified = Switches.GameTime },
        TreeFile.Bytes(Dlssg, GameDlssg) with { Modified = Switches.GameTime, ReadOnly = true },
        GameFolders.RtxConfAt("rtx.conf", RtxConf.KeyFalse) with { Modified = Switches.GameTime },
    ];

    /// <summary>A bed holding the game, its install folder <c>Binaries/Win64</c>, with the shared places.</summary>
    public static TransactionBed New() => new TransactionBed(GameFiles) { InstallFolder = "Binaries/Win64" }.WithSharedPlaces();

    /// <summary>A new bed with the route install R when <paramref name="route"/>, then the update of both runtimes.</summary>
    public static async Task<TransactionBed> InstalledAsync(bool route, CancellationToken cancellationToken)
    {
        TransactionBed bed = New();
        if (route)
        {
            _ = await bed.CommitAsync(bed.Route(), cancellationToken);
        }

        _ = await bed.CommitAsync(bed.UpdateBoth(), cancellationToken);
        return bed;
    }

    /// <summary>A DLSS update plan placing <paramref name="steps"/>: no replay, no components.</summary>
    public static InstallPlan Update(this TransactionBed bed, params PlanStep[] steps) => new(
        bed.Tree.Root,
        bed.Tree.PathOf(bed.InstallFolder),
        new PlanHeader("1.0.0-update", ["Game.exe"], null, new Dictionary<string, string>(), ["updated"], [], []),
        [new PlanGroup("DLSS", steps)])
    {
        Kind = PlanKind.DlssUpdate,
    };

    /// <summary>The update of both runtimes to NVIDIA's newest.</summary>
    public static InstallPlan UpdateBoth(this TransactionBed bed) => bed.Update(PlanBeds.Place(Dlss, NvidiaDlss), PlanBeds.Place(Dlssg, NvidiaDlssg));

    /// <summary>
    /// The route install R: a proxy, a shader in a folder it creates, a key of <c>rtx.conf</c>, the 64-bit Vulkan layer and the
    /// game's graphics preference, and <paramref name="more"/>; it leaves the runtimes alone unless <paramref name="more"/> names them.
    /// </summary>
    public static InstallPlan Route(this TransactionBed bed, params PlanStep[] more) => bed.Plan(
        Bitness.Bits64,
        [
            PlanBeds.Place(RouteDxgi, _dxgi),
            PlanBeds.Place(RouteShader, _shader, EntryClass.Config),
            new SetConfigKey("rtx.conf", null, GameFolders.RtxNeuralKey, "True"),
            Layer(RegisteredLayer.VulkanLayer64),
            Preference(Program),
            .. more,
        ]);
}

/// <summary>The taking back of a layer on a bed, as the service runs it.</summary>
internal static class TakeBacks
{
    /// <summary>A take-back over the bed.</summary>
    public static LayerTakeBack TakeBack(this TransactionBed bed, IProgress<string>? lines = null) => new(bed.Parts()) { Lines = lines };

    /// <summary>
    /// Takes <paramref name="layer"/> back as the service does, through the bed's steps: the DLSS 5 install removed, the DLSS
    /// update's layer restored, every runtime of it.
    /// </summary>
    public static async Task TakeBackAsync(this TransactionBed bed, RecordLayer layer, CancellationToken cancellationToken)
    {
        if (layer == RecordLayer.Dlss5)
        {
            _ = await bed.UninstallAsync(cancellationToken);
        }
        else
        {
            _ = await bed.RestoreLayerAsync(cancellationToken);
        }
    }

    /// <summary>Takes <paramref name="layer"/> back as <see cref="TakeBackAsync"/> does, which the test expects to run to its end.</summary>
    public static async Task TookBackAsync(this TransactionBed bed, RecordLayer layer, CancellationToken cancellationToken)
    {
        if (layer == RecordLayer.Dlss5)
        {
            _ = await bed.UninstallFinishedAsync(cancellationToken);
        }
        else
        {
            _ = await bed.RestoredLayerAsync(cancellationToken);
        }
    }

    /// <summary>Restore original of the runtimes at <paramref name="paths"/>, every one when none, through the bed's steps.</summary>
    public static Task<DlssRestoreOutcome> RestoreLayerAsync(this TransactionBed bed, CancellationToken cancellationToken, params string[] paths) =>
        bed.RestoreAsync(paths.Length == 0 ? RuntimeFamilies.All : [.. paths.Select(path => RuntimeFamilies.Of(Path.GetFileName(path))).OfType<RuntimeFamily>()], cancellationToken);

    /// <summary>Restore original of the runtimes at <paramref name="paths"/>, which the test expects to go ahead: its rows.</summary>
    public static async Task<IReadOnlyList<RestoredRuntime>> RestoredLayerAsync(this TransactionBed bed, CancellationToken cancellationToken, params string[] paths)
    {
        DlssRestoreOutcome outcome = await bed.RestoreLayerAsync(cancellationToken, paths);
        return outcome.Refusal is null ? outcome.Restored : throw new AssertFailedException($"the restore was refused: {outcome.Refusal.Text}");
    }

    /// <summary>The record's entries as <c>path layer</c>, joined by <c>|</c>.</summary>
    public static async Task<string> LayersAsync(this TransactionBed bed, CancellationToken cancellationToken) =>
        string.Join("|", (await bed.RecordAsync(cancellationToken)).Entries.Select(Layered));

    /// <summary>An entry as <c>path layer</c>, the layer <c>dlss5</c> or <c>update</c>.</summary>
    public static string Layered(RecordEntry entry) => $"{entry.Path} {(entry.Layer == RecordLayer.Dlss5 ? "dlss5" : "update")}";
}

/// <summary>A file another program holds only at the commit's tail.</summary>
internal static class CommitHolds
{
    /// <summary>Has another program open the held file of the entry at <paramref name="relative"/> as the commit's tail comes to delete it.</summary>
    public static void HoldAtCommit(this TransactionBed bed, string relative)
    {
        string held = Path.GetFullPath(InstallPaths.HeldOf(bed.Tree.PathOf(relative)));
        HeldPaths holds = new();
        bed.Seam = holds.Seam;
        bed.Steps = new StepHook(
            (_, step) => step.Kind == WriteKind.Delete && string.Equals(Path.GetFullPath(step.Path), held, StringComparison.OrdinalIgnoreCase),
            () => holds.Hold(held));
    }
}

/// <summary>Two beds compared as the layers' commutation compares them.</summary>
internal static class LayerComparison
{
    /// <summary>
    /// Checks <paramref name="bed"/> holds what <paramref name="expected"/> does, byte for byte: the game folder (the files the tool
    /// writes may carry another modified time), the layer folder, the registry and the record, but its tool version, each
    /// bed's folders read as tokens.
    /// </summary>
    public static async Task AssertSameAsync(this TransactionBed bed, TransactionBed expected, string at, CancellationToken cancellationToken)
    {
        string record = Path.Join(bed.InstallFolder, RecordNames.InstallRecord).Replace('\\', '/');
        TreeChange change = expected.Snapshot().Change(bed.Snapshot(), UpdateLayerBed.Dlss, UpdateLayerBed.Dlssg, "rtx.conf", UpdateLayerBed.RouteDxgi, UpdateLayerBed.RouteShader);
        Assert.AreEqual(
            "added: ; removed: ; changed: ",
            $"added: {string.Join(", ", change.Added)}; removed: {string.Join(", ", change.Removed)}; changed: {string.Join(", ", change.Changed.Where(path => !string.Equals(path, record, StringComparison.OrdinalIgnoreCase)))}",
            $"{at}: the game folder, its record compared below");
        Assert.AreEqual(expected.LayerFiles(), bed.LayerFiles(), at);
        Assert.AreEqual(Tokened(expected, expected.User().Snapshot()), Tokened(bed, bed.User().Snapshot()), at);
        Assert.AreEqual(await RecordTextAsync(expected, cancellationToken), await RecordTextAsync(bed, cancellationToken), at);
    }

    // The record as written, its tool version left out and the bed's folders as tokens; none when there is no record.
    private static async Task<string> RecordTextAsync(TransactionBed bed, CancellationToken cancellationToken) =>
        await bed.FindAsync(cancellationToken) is { Record: { } record }
            ? Tokened(bed, JsonSerializer.Serialize(record with { ToolVersion = "" }, RecordJsonContext.Default.InstallRecord))
            : "none";

    // The bed's folders as tokens, in a record's JSON or in plain text.
    private static string Tokened(TransactionBed bed, string text) =>
        new TokenMap(new Dictionary<string, string> { ["<data>"] = bed.DataRoot, ["<game>"] = bed.Tree.Root }).Tokened(text, json: text.StartsWith('{', StringComparison.Ordinal));
}

/// <summary>The files beside a runtime, as tests set and read them.</summary>
internal static class LayerDisk
{
    /// <summary>The backup of the game's own file at <paramref name="path"/>.</summary>
    public static string Backup(string path) => path + RecordNames.BackupSuffix;

    /// <summary>The superseded copies of the file at <paramref name="path"/>, by name, joined by <c>|</c>.</summary>
    public static string Superseded(this TransactionBed bed, string path)
    {
        string full = bed.Tree.PathOf(path);
        return string.Join("|", Directory.GetFiles(Path.GetDirectoryName(full)!, Path.GetFileName(full) + RecordNames.SupersededSuffix + "*").Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    /// <summary>Whether the recorded original of the entry at <paramref name="path"/> is <paramref name="content"/>.</summary>
    public static async Task<bool> OriginalIsAsync(this TransactionBed bed, string path, byte[] content, CancellationToken cancellationToken) =>
        (await bed.RecordAsync(cancellationToken)).Entries.Single(entry => entry.Path == path).Original?.Facts == FileFacts.Of(content);

    /// <summary>The lines of the preview of <paramref name="plan"/> over the folder as it is now.</summary>
    public static async Task<IReadOnlyList<string>> PreviewLinesAsync(this TransactionBed bed, InstallPlan plan, CancellationToken cancellationToken) =>
        InstallPreview.Of(new InstallCheck([], []) { Resolved = await bed.ResolveAsync(plan, cancellationToken) }).Lines();
}

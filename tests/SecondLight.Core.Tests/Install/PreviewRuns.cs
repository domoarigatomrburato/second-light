using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>A preview of a plan that registers something outside the game folder.</summary>
internal static class OutsideEffects
{
    /// <summary>The preview of a plan registering a Vulkan layer, over <paramref name="gameFolder"/>.</summary>
    public static InstallPreview Preview(string gameFolder) =>
        InstallPreview.Of(new InstallCheck([], []) { Resolved = new(new InstallPaths(gameFolder), gameFolder, Recorded.Install(), [new ResolvedGroup("Vulkan layer", [new OutsideAction()])]) });

    // An action changing something outside the game folder, as a registration does.
    private sealed record OutsideAction() : InstallAction("")
    {
        public override IEnumerable<RecordEntry> Journal => [];

        public override PreviewLists Preview => PreviewLists.None;

        public override RouteMessage? Outside => new("DiskFullPlace", "the Vulkan layer", "every Vulkan application of this account", "'uninstall' removes it");

        public override IReadOnlyList<DiskChange> Changes(InstallPaths paths) => [];
    }
}

/// <summary>A preview, then the install it previewed, on a refusal bed.</summary>
internal static class PreviewRuns
{
    /// <summary>
    /// Records a previous install that placed <c>old.addon64</c>, then previews <see cref="PreviewScenes.Plan"/> and installs
    /// it: the preview, and how the install differs from it (<see cref="PreviewedChanges.Mismatch"/>).
    /// </summary>
    public static async Task<(InstallPreview Preview, string Mismatch)> PreviewThenInstallAsync(this RefusalBed bed, CancellationToken cancellationToken)
    {
        PlantPrevious(bed);
        InstallPlan plan = PreviewScenes.Plan(bed);
        InstallCheck check = await bed.CheckAsync(bed.Request(plan), cancellationToken);
        TreeSnapshot before = bed.Bed.Snapshot();
        _ = await bed.Bed.InstallAsync(plan, cancellationToken);
        return (InstallPreview.Of(check), PreviewedChanges.Mismatch(check, before, bed.Bed.Snapshot()));
    }

    // The previous install's record, vouching for old.addon64.
    private static void PlantPrevious(RefusalBed bed) =>
        Recorded.Plant(bed.Tree.Root, Recorded.Install("", Recorded.Ours("old.addon64", PlanBeds.Facts(PreviewScenes.Ours))));
}

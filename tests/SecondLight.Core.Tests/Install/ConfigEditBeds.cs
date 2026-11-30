using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>A Remix game folder whose <c>rtx.conf</c> an install edits: one add-on placed and the neural key set.</summary>
internal static class ConfigEditBeds
{
    /// <summary>The line the plan writes.</summary>
    public const string Written = $"{GameFolders.RtxNeuralKey} = True";

    private static readonly byte[] _addon = GameFolders.Dll("an add-on");

    /// <summary>A bed holding the Remix folder whose <c>rtx.conf</c> is <paramref name="conf"/>.</summary>
    public static TransactionBed Remix(RtxConf conf) => new(GameFolders.Remix(conf));

    /// <summary>The add-on placed and the neural key of <c>rtx.conf</c> set to <paramref name="value"/>.</summary>
    public static InstallPlan Edit(this TransactionBed bed, string value = "True") => bed.Plan(RouteId.Native, [.. EditSteps(value)]);

    /// <summary>As <see cref="Edit"/>, and a second key of the same <c>rtx.conf</c> set: <c>rtx.fallbackLightMode = 3</c>.</summary>
    public static InstallPlan EditTwo(this TransactionBed bed) =>
        bed.Plan(RouteId.Native, [.. EditSteps("True"), new SetConfigKey("rtx.conf", null, "rtx.fallbackLightMode", "3")]);

    private static PlanStep[] EditSteps(string value) =>
        [PlanBeds.Place("some.addon64", _addon), new SetConfigKey("rtx.conf", null, GameFolders.RtxNeuralKey, value)];

    /// <summary>The add-on placed, and no key set.</summary>
    public static InstallPlan NoEdit(this TransactionBed bed) => bed.Plan(RouteId.Native, PlanBeds.Place("some.addon64", _addon));

    /// <summary>Commits <see cref="Edit"/>, and gives the tree as it was before.</summary>
    public static async Task<TreeSnapshot> EditedAsync(this TransactionBed bed, CancellationToken cancellationToken)
    {
        TreeSnapshot before = bed.Snapshot();
        _ = await bed.CommitAsync(bed.Edit(), cancellationToken);
        return before;
    }

    /// <summary>Installs <paramref name="plan"/> with the drive filling at the step after <c>rtx.conf</c> is written, so it rolls back.</summary>
    public static async Task FailedAfterTheEditAsync(this TransactionBed bed, InstallPlan plan, CancellationToken cancellationToken)
    {
        List<WriteStep> steps = [.. await bed.MadeStepsAsync(plan, cancellationToken)];
        bed.Steps = DiskFullPoints.At(steps.FindLastIndex(step => step.Path.EndsWith("rtx.conf", StringComparison.Ordinal)) + 2);
        _ = await bed.InstallAsAsync<InstallFailed>(plan, cancellationToken);
    }

    /// <summary><c>rtx.conf</c> as text.</summary>
    public static string Conf(this TransactionBed bed) => bed.Read("rtx.conf");

    /// <summary>Fails the test unless the tree is <paramref name="before"/>, <c>rtx.conf</c> byte for byte with a new modified time.</summary>
    public static void AssertBack(this TransactionBed bed, TreeSnapshot before) => before.AssertSame(bed.Snapshot(), "rtx.conf");
}

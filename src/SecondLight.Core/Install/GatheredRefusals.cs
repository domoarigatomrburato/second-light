using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install;

/// <summary>
/// The refusals that need a version only known once the components are gathered, as functions of that version:
/// still before the first write, since gathering writes only to the download cache.
/// </summary>
internal static class GatheredRefusals
{
    /// <summary>The first ReShade GITC-Uplift runs on under Vulkan and OpenGL.</summary>
    private static readonly ComponentVersion _upliftReShade = new("6.8.0");

    /// <summary>
    /// Every refusal of <paramref name="route"/> for a game of <paramref name="facts"/> with <paramref name="settings"/> that needs
    /// the versions <paramref name="gathered"/> holds: the one entry point the post-gather check asks, one case per route. A version
    /// the gather did not record refuses nothing.
    /// </summary>
    public static IReadOnlyList<InstallBlocker> For(RouteId route, RouteFacts facts, RouteSettings settings, PlanFiles gathered) => route switch
    {
        RouteId.Feeder when VersionOf(gathered, ComponentIds.Feeder) is { } feeder => FeederBuild(feeder, facts.Api, ShownSettings.Reset(route, facts, settings)),
        RouteId.Uplift when VersionOf(gathered, ComponentIds.ReShade) is { } reShade && UpliftReShade(reShade, facts.Api) is { } refused => [refused],
        _ => [],
    };

    /// <summary>
    /// The refusals that need, beside what <paramref name="gathered"/> holds, the folder as <paramref name="survey"/> read it (null
    /// for a plan built by hand, which refuses nothing here): a Remix runtime swap that is needed and whose download failed.
    /// </summary>
    public static IReadOnlyList<InstallBlocker> OverSurvey(RouteId route, RouteFacts facts, RouteSettings settings, PlanFiles gathered, FolderSurvey? survey) =>
        route == RouteId.Remix && survey is not null && RemixRuntimeSwap.Failed(survey, gathered, ShownSettings.Reset(route, facts, settings).SwapRemixRuntime)
            ? [new(BlockerKind.RemixRuntimeNotGathered, Texts.Format("RefusalRemixRuntimeNotGathered", gathered.Failure(ComponentIds.RemixRuntime)))]
            : [];

    /// <summary>
    /// What the feeder build <paramref name="feeder"/> refuses for a game on <paramref name="api"/> with <paramref name="read"/>:
    /// Direct3D 10, the helper process and the built-in provider each need a first build. Wired once the build is gathered.
    /// </summary>
    public static IReadOnlyList<InstallBlocker> FeederBuild(ComponentVersion feeder, GraphicsApi api, RouteSettings read)
    {
        List<FeederNeed> needs = [];
        if (api == GraphicsApi.DX10)
        {
            needs.Add(FeederNeed.Direct3D10);
        }

        if (read.HelperProcess)
        {
            needs.Add(FeederNeed.HelperProcess);
        }

        if (read.MotionProvider == MotionProvider.BuiltIn)
        {
            needs.Add(FeederNeed.BuiltInProvider);
        }

        return [.. FeederPins.Check(feeder, needs).Refusals.Select(text => new InstallBlocker(BlockerKind.FeederBuild, text))];
    }

    /// <summary>Why GITC-Uplift cannot go onto a game on <paramref name="api"/> with the ReShade the PC can get, <paramref name="reShade"/>; null when it can.</summary>
    public static InstallBlocker? UpliftReShade(ComponentVersion reShade, GraphicsApi api) =>
        api is GraphicsApi.Vulkan or GraphicsApi.OpenGL && reShade.CompareTo(_upliftReShade) == VersionOrder.Older
            ? new(BlockerKind.UpliftReShade, Texts.Format("RefusalUpliftReShade", reShade.Label, _upliftReShade.Label))
            : null;

    private static ComponentVersion? VersionOf(PlanFiles gathered, string id) =>
        gathered.Versions.TryGetValue(id, out string? label) ? new(label) : null;
}

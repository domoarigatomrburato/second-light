using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// What every ReShade route installs before its own part (routes.md, "Every ReShade route"): ReShade under its proxy name
/// or as the Vulkan layer, every other ReShade and every other route's add-on out of its reach, the game's older compiler
/// aside, DXVK when the game goes through it, REFramework on an RE Engine game, <c>ReShade.ini</c>, and the runtimes.
/// </summary>
internal static class ReShadeBase
{
    /// <summary>
    /// The name ReShade loads as on <paramref name="route"/>: the person's choice, else <c>d3d9.dll</c> for Direct3D 9,
    /// <c>opengl32.dll</c> for OpenGL, <c>dxgi.dll</c> otherwise. Null for a Vulkan game, or one going through DXVK: it gets
    /// the layer and no proxy.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <param name="facts">The game.</param>
    /// <param name="read">The settings as the route reads them (<see cref="ShownSettings.Reset"/>).</param>
    public static string? ProxyName(RouteId route, RouteFacts facts, RouteSettings read)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(read);
        if (facts.Api == GraphicsApi.Vulkan || RouteComponents.UsesDxvk(route, facts, read.Dxvk))
        {
            return null;
        }

        return read.ReShadeLoadsAs?.FileName() ?? facts.Api switch
        {
            GraphicsApi.DX9 => KnownFiles.D3d9,
            GraphicsApi.OpenGL => KnownFiles.OpenGL,
            _ => KnownFiles.Dxgi,
        };
    }

    /// <summary>Adds the base's groups to <paramref name="draft"/>, in their order; <paramref name="ownIni"/> sets the route's own keys in <c>ReShade.ini</c>.</summary>
    public static void Add(PlanDraft draft, Action<IniText>? ownIni)
    {
        string? proxy = ProxyName(draft.Request.Route, draft.Request.Facts, draft.Read);
        draft.Group("PlanStepCleanUp", CleanUpSteps.Of(draft, proxy));
        draft.Group("PlanStepCompiler", BaseSteps.Compiler(draft));
        draft.Group("PlanStepDxvk", DxvkSteps.Of(draft));
        draft.Group("PlanStepReframework", BaseSteps.Reframework(draft));
        draft.Group(proxy is null ? "PlanStepReShadeLayer" : "PlanStepReShade", [ReShade(draft, proxy)]);
        draft.Group("PlanStepReShadeIni", [ReShadeIni.Of(draft, ownIni)]);
        draft.Group("PlanStepDlssnr", [draft.Place(draft.Runtime(KnownFiles.NeuralRendering), ComponentIds.Dlssnr, KnownFiles.NeuralRendering)]);
        draft.Group("PlanStepDlss", BaseSteps.Dlss(draft));
        draft.Group("PlanStepDlssd", BaseSteps.RayReconstruction(draft));
    }

    // ReShade for the game's architecture under the proxy name, or, for a Vulkan game, as its layer.
    private static PlanStep ReShade(PlanDraft draft, string? proxy)
    {
        RegisteredLayer layer = draft.Request.Facts.Bitness == Bitness.Bits32 ? RegisteredLayer.VulkanLayer32 : RegisteredLayer.VulkanLayer64;
        var kind = LayerKind.Of(layer);
        if (proxy is not null)
        {
            return draft.Place(draft.Survey.Beside(proxy), ComponentIds.ReShade, kind.Library);
        }

        PlacedBytes bytes = draft.Bytes(ComponentIds.ReShade, kind.Library);
        return new RegisterLayer(layer, bytes.Facts, bytes.Source, bytes.Source is PendingSource ? ReadOnlyMemory<byte>.Empty : Manifest(draft.Files, kind));
    }

    // The setup's manifest of kind rewritten for the layer folder; one that is not a manifest is a setup whose layout changed.
    private static byte[] Manifest(PlanFiles files, LayerKind kind)
    {
        try
        {
            return kind.Rewrite(files.Content(ComponentIds.ReShade, kind.Manifest));
        }
        catch (InvalidDataException)
        {
            throw ComponentCatalog.Of(ComponentIds.ReShade).ManifestChanged(files.Versions.GetValueOrDefault(ComponentIds.ReShade, "?"), kind.Manifest);
        }
    }
}

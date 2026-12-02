using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>The folder and the plan the preview tests show, and what a transaction did to a folder.</summary>
internal static class PreviewScenes
{
    public static readonly byte[] Ours = GameFolders.Dll("ours");

    /// <summary>The executable, a ReShade of the person's as <c>dxgi.dll</c>, and another route's add-on nobody recorded.</summary>
    public static TreeFile[] Folder() =>
    [
        TreeFile.Bytes("Game.exe", GameFolders.Dll()),
        TreeFile.Bytes("dxgi.dll", Markers.ReShadeDll),
        TreeFile.Bytes("dlss5-bridge.addon64", GameFolders.Dll("bridge")),
    ];

    /// <summary>ReShade over the <c>dxgi.dll</c> there with its ini, then the add-on and the runtime, the bridge's add-on set aside.</summary>
    public static InstallPlan Plan(RefusalBed bed) => bed.Bed.Plan(
        RouteId.Native,
        new PlanGroup("ReShade", [PlanBeds.Place("dxgi.dll", Ours), PlanBeds.Place("ReShade.ini", "[ADDON]\r\n"u8.ToArray(), EntryClass.Config)]),
        new PlanGroup("Add-on", [PlanBeds.Place("renodx-dlss5.addon64", Ours), PlanBeds.Place("nvngx_dlssnr.dll", Ours), new MoveAside("dlss5-bridge.addon64", BackupKind.Backup)]));

    /// <summary><see cref="Plan"/>'s request, on a route that is beta on this game.</summary>
    public static BedRequest BetaRequest(RefusalBed bed) => bed.Request(Plan(bed)) with { Offer = RefusalGames.Offer(RouteId.Native, RouteReliability.Beta) };

    /// <summary>A shader file and a pattern for the files only the download names, beside it.</summary>
    public static InstallPlan PatternPlan(RefusalBed bed) =>
        bed.Bed.Plan(RouteId.Feeder, new PlanGroup("Shaders", [new PlacePattern("reshade-shaders/Shaders/lumenite_*.fxh", ComponentIds.Lumenite, "Shaders"), PlanBeds.Place("reshade-shaders/Shaders/DLSS5_Feed.fx", Ours)]));
}

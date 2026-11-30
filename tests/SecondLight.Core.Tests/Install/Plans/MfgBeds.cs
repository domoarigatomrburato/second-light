using SecondLight.Core.Graphics;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>Games the RTX 40 multi-frame generation unlock goes onto.</summary>
internal static class MfgBeds
{
    /// <summary>The unlock's group's name.</summary>
    public const string Group = "Placing the RTX 40 multi-frame generation unlock";

    /// <summary>The unlock's own three files: two in <c>plugins</c>, the add-on beside the executable.</summary>
    public static readonly string[] UnlockPaths = ["plugins/RTX40MFGCore.dll", "plugins/RTX40MFG.asi", "RTX40MFG-UI.addon64"];

    /// <summary>The unlock's own three files, as the group lists them.</summary>
    public static readonly string Unlock = string.Join(", ", UnlockPaths.Select(path => "place " + path));

    /// <summary>A Direct3D 12 game on an RTX 40, running <c>Game.exe</c>.</summary>
    public static RouteFacts Facts => RouteFactsBeds.Rtx40Game(GraphicsApi.DX12) with { ExecutableName = "Game.exe" };

    /// <summary>A Direct3D 12 game on an RTX 40 with its own frame generation, its executable importing <paramref name="imports"/>, the box on.</summary>
    public static PlanBed Game(string[] imports, params TreeFile[] files) =>
        new([TreeFile.Bytes("Game.exe", new TestPe().WithImports(["kernel32.dll", .. imports]).ToBytes()), TreeFile.Bytes(KnownFiles.FrameGeneration, GameFolders.Dll("the game's dlssg")), .. files])
        {
            Settings = RouteSettings.Default with { MultiFrameGeneration = true },
            Facts = Facts,
        };

    /// <summary>Cyber Engine Tweaks' Ultimate ASI Loader under <paramref name="name"/>, with the <c>.asi</c> it reads in <c>plugins</c>.</summary>
    public static TreeFile[] ForeignLoader(string name) =>
        [TreeFile.Bytes(name, GameFolders.Dll("Cyber Engine Tweaks")), TreeFile.Bytes("plugins/cyber_engine_tweaks.asi", GameFolders.Dll("CET"))];
}

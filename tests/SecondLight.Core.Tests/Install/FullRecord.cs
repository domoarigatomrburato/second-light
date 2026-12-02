using System.Text.Json;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>A record holding something in every part, every entry state, both backup kinds and a previous install, and a check that two records say the same.</summary>
internal static class FullRecord
{
    private static readonly FileFacts _ours = new("6b86b273ff34fce19d6b804eff5a3f5747ada4eaa22f1d49c01e52ddb7875b4b", 214_016);

    private static readonly FileFacts _games = new("d4735e3a265e16eee03f59718b9b5d03019c07d8b6c51f90da3a666eec13ab35", 180_224);

    /// <summary>The record, installed in <c>Binaries/Win64</c>.</summary>
    public static InstallRecord Value => WithEffects(Replay.Onto(Recorded.Install("Binaries/Win64", Entries) with
    {
        ToolVersion = "1.2.3",
        State = RecordState.Installing,
        Game = new RecordedGame(["Game.exe", "GameExpansion.exe"]),
        Components = new Dictionary<string, string> { ["reshade"] = "6.4.1", ["optiscaler"] = "0.7.9" },
        Previous = Recorded.Install("Binaries/Win64", Recorded.Ours("Binaries/Win64/dxgi.dll", _ours)) with { ToolVersion = "1.1.0" },
    }));

    /// <summary>The replay <see cref="Value"/> holds: OptiScaler with every choice away from its default, for a Battle.net game.</summary>
    public static InstallReplay Replay => new(RouteId.OptiScaler, FullChoices.Value, Bitness.Bits64, GraphicsApi.DX12, GameSource.BattleNet);

    // What the install did beyond its entries, and what it said.
    private static InstallRecord WithEffects(InstallRecord record) => FullShared.Onto(record) with
    {
        ConfigEdits = [new("rtx.conf", null, GameFolders.RtxNeuralKey, $"{GameFolders.RtxNeuralKey} = False", false, false, "True", false)],
        CreatedFolders = ["Binaries/Win64/reshade-shaders", "Binaries/Win64/reshade-shaders/Shaders"],
        Notes = ["ReShade loads into this game only."],
        Warnings = ["The layer loads into every Vulkan application."],
        Skipped = ["VR: the OpenXR layer is 64-bit only - skipped"],
    };

    private static RecordEntry[] Entries =>
    [
        new("Binaries/Win64/dxgi.dll", EntryClass.Component, EntryState.Written, _ours, Original(FileAttributes.ReadOnly | FileAttributes.Hidden, BackupKind.Backup)),
        new("Binaries/Win64/OptiScaler.ini", EntryClass.Config, EntryState.Pending, _ours, null),
        new("Binaries/Win64/d3dcompiler_47.dll", EntryClass.Component, EntryState.MovedAside, null, Original(FileAttributes.Normal, BackupKind.Dlss5Off)),
        new("Plugins/nvngx_dlss.dll", EntryClass.Component, EntryState.RestoreFailed, _ours, Original(FileAttributes.Archive, BackupKind.Backup)),
        new("Binaries/Win64/nvngx.dll", EntryClass.Component, EntryState.Stuck, _ours, null),
        new("Binaries/Win64/dxgi.dll", EntryClass.Component, EntryState.Held, _games, null),
        new("Binaries/Win64/version.dll", EntryClass.Component, EntryState.Restored, null, Original(FileAttributes.Normal, BackupKind.Backup)) { Superseded = 2 },
    ];

    /// <summary>Checks <paramref name="actual"/> says what <paramref name="expected"/> does, part by part.</summary>
    public static void AssertSame(InstallRecord expected, InstallRecord actual)
    {
        Assert.AreEqual((expected.FormatVersion, expected.ToolVersion, expected.State, expected.InstallFolder), (actual.FormatVersion, actual.ToolVersion, actual.State, actual.InstallFolder));
        Assert.AreEqual(expected.Replay(), actual.Replay());
        SameReplayJson(expected, actual);
        CollectionAssert.AreEquivalent(expected.Components.ToList(), actual.Components.ToList());
        SameLists(expected, actual);
        FullShared.AssertSame(expected, actual);
        Assert.AreEqual(expected.Previous is null, actual.Previous is null, "a previous install on one side only");
        if (expected.Previous is { } previous)
        {
            AssertSame(previous, actual.Previous!);
        }
    }

    // The replay's values as JSON, each the same value: what a record keeps of a replay it cannot read.
    private static void SameReplayJson(InstallRecord expected, InstallRecord actual)
    {
        JsonElement?[] expectedValues = [expected.Route, expected.Choices, expected.Game.Bitness, expected.Game.Api, expected.Game.Kind];
        JsonElement?[] actualValues = [actual.Route, actual.Choices, actual.Game.Bitness, actual.Game.Api, actual.Game.Kind];
        foreach ((JsonElement? one, JsonElement? other) in expectedValues.Zip(actualValues))
        {
            Assert.IsTrue(one is null ? other is null : other is { } found && JsonElement.DeepEquals(one.Value, found), $"replay value {one?.GetRawText()} read as {other?.GetRawText()}");
        }
    }

    private static void SameLists(InstallRecord expected, InstallRecord actual)
    {
        CollectionAssert.AreEqual(expected.Game.Executables.ToList(), actual.Game.Executables.ToList());
        CollectionAssert.AreEqual(expected.Entries.ToList(), actual.Entries.ToList());
        CollectionAssert.AreEqual(expected.ConfigEdits.ToList(), actual.ConfigEdits.ToList());
        CollectionAssert.AreEqual(expected.CreatedFolders.ToList(), actual.CreatedFolders.ToList());
        CollectionAssert.AreEqual(expected.Notes.ToList(), actual.Notes.ToList());
        CollectionAssert.AreEqual(expected.Warnings.ToList(), actual.Warnings.ToList());
        CollectionAssert.AreEqual(expected.Skipped.ToList(), actual.Skipped.ToList());
    }

    private static OriginalFile Original(FileAttributes attributes, BackupKind kind) =>
        new(_games, attributes, new DateTime(2025, 3, 4, 5, 6, 7, DateTimeKind.Utc), kind);
}

/// <summary>
/// What a record says outside the game folder, holding something in every part: registrations, graphics preferences and
/// what a committed install still releases; and a check that two records say the same there.
/// </summary>
internal static class FullShared
{
    public static InstallRecord Onto(InstallRecord record) => record with
    {
        Registrations = [new(RegisteredLayer.VulkanLayer64, false, @"C:\Users\p\AppData\Local\second-light\reshade-vulkan\ReShade64.json"), new(RegisteredLayer.OpenXr, true, @"C:\Program Files\ReShade\ReShade64_XR.json")],
        GraphicsPreferences = [new(@"C:\Games\Game\Binaries\Win64\Game.exe", "SwapEffectUpgradeEnable=1;", "SwapEffectUpgradeEnable=1;GpuPreference=2;"), new(@"C:\Games\Game\host64\dlss5-feed-host64.exe", null, "GpuPreference=2;")],
        Releasing = new(
            [new(RegisteredLayer.VulkanLayer32, false, @"C:\Users\p\AppData\Local\second-light\reshade-vulkan\ReShade32.json")],
            [new(@"C:\Games\Game\gitc-uplift-helper64.exe", "GpuPreference=0;", "GpuPreference=0;GpuPreference=2;")]),
    };

    public static void AssertSame(InstallRecord expected, InstallRecord actual)
    {
        CollectionAssert.AreEqual(expected.Registrations.ToList(), actual.Registrations.ToList());
        CollectionAssert.AreEqual(expected.GraphicsPreferences.ToList(), actual.GraphicsPreferences.ToList());
        Assert.AreEqual(expected.Releasing is null, actual.Releasing is null, "something to release on one side only");
        if (expected.Releasing is { } releasing)
        {
            CollectionAssert.AreEqual(releasing.Registrations.ToList(), actual.Releasing!.Registrations.ToList());
            CollectionAssert.AreEqual(releasing.GraphicsPreferences.ToList(), actual.Releasing.GraphicsPreferences.ToList());
        }
    }
}

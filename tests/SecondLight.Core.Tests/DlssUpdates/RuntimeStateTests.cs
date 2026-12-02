using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>A game's runtimes with their states, read through the games service (dlss-updates.md, "The states of a file").</summary>
[TestClass]
public sealed class RuntimeStateTests(TestContext testContext)
{
    [TestMethod]
    public async Task A_file_no_entry_names_is_the_games_own_and_behind_NVIDIAs_newest()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"), At("nvngx_dlssd.dll", "310.9.1"));
        NewestRuntimes newest = await bed.NewService().Dlss.NewestRuntimesAsync(testContext.CancellationToken);

        GameRuntimeStates states = await bed.ReadAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 3.7.20 Original own: none behind|RayReconstruction nvngx_dlssd.dll 310.9.1 Original own: none current", Text(states, newest.Newest));
    }

    [TestMethod]
    public async Task A_file_the_update_replaced_reads_updated_with_the_games_own_version_from_its_backup()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        _ = await bed.UpdatedAsync();

        GameRuntimeStates states = await bed.ReadAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 310.4.0 Updated own: 3.7.20 current", Text(states, await NewestAsync(bed)));
    }

    [TestMethod]
    public async Task A_file_the_DLSS_5_install_swapped_reads_install_and_is_never_behind()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        await UpdateStacks.InstallBridgeAsync(bed, keepGameDlss: false, testContext.CancellationToken);

        GameRuntimeStates states = await bed.ReadAsync();

        Assert.AreEqual(RuntimeState.Install, states.Files.Single().State);
        Assert.IsFalse(states.Files.Single().IsBehind(await NewestAsync(bed)));
    }

    [TestMethod]
    public async Task A_file_gone_beside_its_backup_is_listed_from_its_entry_as_missing()
    {
        using UpdateBed bed = new(testContext, At("Plugins/nvngx_dlss.dll", "3.7.20"));
        _ = await bed.UpdatedAsync();
        File.Delete(bed.PathOf("Plugins/nvngx_dlss.dll"));

        GameRuntimeStates states = await bed.ReadAsync();

        Assert.AreEqual("SuperResolution Plugins/nvngx_dlss.dll  Missing own: 3.7.20 current", Text(states, await NewestAsync(bed)));
    }

    [TestMethod]
    public async Task A_runtime_the_DLSS_5_install_placed_where_the_game_had_none_is_not_listed()
    {
        using UpdateBed bed = new(testContext);
        await UpdateStacks.InstallBridgeAsync(bed, keepGameDlss: false, testContext.CancellationToken);

        GameRuntimeStates states = await bed.ReadAsync();

        Assert.Contains("nvngx_dlss.dll dlss5", await bed.LayersAsync());
        Assert.IsEmpty(states.Files);
    }

    [TestMethod]
    public async Task A_read_writes_nothing()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));
        _ = await bed.UpdatedAsync(RuntimeFamily.SuperResolution);
        File.Delete(bed.PathOf("nvngx_dlss.dll"));
        TreeSnapshot before = bed.Folder();

        _ = await bed.ReadAsync();

        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task An_update_entry_naming_no_runtime_is_not_listed()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"), TreeFile.Text("other.dll", "not a runtime"));
        _ = await bed.UpdatedAsync();
        await RenamedEntryAsync(bed, "nvngx_dlss.dll", "other.dll");

        GameRuntimeStates states = await bed.ReadAsync();

        Assert.IsEmpty(states.Files.Where(file => file.Path == "other.dll"));
        Assert.AreEqual("nvngx_dlss.dll Original", string.Join("|", states.Files.Select(file => $"{file.Path} {file.State}")));
    }

    private async Task<RuntimeStamps?> NewestAsync(UpdateBed bed) => (await bed.NewService().Dlss.NewestRuntimesAsync(testContext.CancellationToken)).Newest;

    // The record's entry at from moved to path, as a record another build wrote could name it.
    private async Task RenamedEntryAsync(UpdateBed bed, string from, string path)
    {
        string folder = bed.Root;
        InstallRecord record = (await UpdateJobs.Records().FindAsync(folder, testContext.CancellationToken))!.Record!;
        await UpdateJobs.Records().SaveAsync(folder, record with { Entries = [.. record.Entries.Select(entry => entry.Path == from ? entry with { Path = path } : entry)] }, testContext.CancellationToken);
    }

    private static string Text(GameRuntimeStates states, RuntimeStamps? newest) =>
        string.Join("|", states.Files.Select(file => $"{file.Family} {file.Path} {file.Version} {file.State} own: {file.OwnVersion ?? "none"} {(file.IsBehind(newest) ? "behind" : "current")}"));
}

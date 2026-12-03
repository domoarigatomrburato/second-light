using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>Whose the standalone add-on's log can be: one file for every game, this folder's only when no other standalone install could have written it since this install.</summary>
[TestClass]
public sealed class StandaloneOwnerTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task With_no_other_standalone_install_a_log_written_since_the_install_is_this_folder_s()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        bed.Known(bed.Other, RouteId.Native);

        StandaloneReading reading = (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(StandaloneOwner.OnlyThisFolder, reading.Owner);
        Assert.IsTrue(reading.AboutThisFolder);
        Assert.IsTrue(reading.Log.Evidence!.Has(StandaloneLog.Frame));
    }

    [TestMethod]
    public async Task Another_standalone_install_may_have_written_the_log()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        bed.Known(bed.Other, RouteId.Standalone);

        StandaloneReading reading = (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(StandaloneOwner.OtherInstalls, reading.Owner);
        Assert.IsFalse(reading.AboutThisFolder);
    }

    [TestMethod]
    public async Task An_unreadable_record_among_the_others_leaves_the_owner_unknown()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        bed.Known(bed.Other, route: null);

        StandaloneReading reading = (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(StandaloneOwner.Unknown, reading.Owner);
        Assert.IsFalse(reading.AboutThisFolder);
    }

    [TestMethod]
    public async Task A_folder_whose_own_record_is_another_route_is_not_the_log_s()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        bed.Known(bed.Here.Root, RouteId.Native);
        bed.Known(bed.Other, RouteId.Native);

        StandaloneReading reading = (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(StandaloneOwner.NotThisFolder, reading.Owner);
        Assert.IsFalse(reading.AboutThisFolder);
    }

    [TestMethod]
    public async Task A_folder_whose_own_record_is_unreadable_leaves_the_owner_unknown()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        bed.Known(bed.Here.Root, route: null);

        Assert.AreEqual(StandaloneOwner.Unknown, (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!.Owner);
    }

    [TestMethod]
    public async Task A_state_file_the_store_skips_leaves_the_owner_unknown_unless_another_standalone_install_is_known()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        await File.WriteAllTextAsync(Path.Join(bed.StoreGames, "damaged.json"), "{ not json", System.Text.Encoding.UTF8, TestContext.CancellationToken);

        StandaloneOwner skipped = (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!.Owner;
        bed.Known(bed.Other, RouteId.Standalone);
        StandaloneOwner other = (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!.Owner;

        Assert.AreEqual(StandaloneOwner.Unknown, skipped);
        Assert.AreEqual(StandaloneOwner.OtherInstalls, other);
    }

    [TestMethod]
    public async Task A_store_that_cannot_be_listed_leaves_the_owner_unknown()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        Access.Deny(bed.StoreGames);

        Assert.AreEqual(StandaloneOwner.Unknown, (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!.Owner);
    }

    [TestMethod]
    public async Task A_log_older_than_the_install_or_with_no_install_time_is_not_this_folder_s()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(-5));

        StandaloneReading stale = (await bed.ReadAsync(_installed, TestContext.CancellationToken)).Evidence!;
        StandaloneReading undated = (await bed.ReadAsync(null, TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(LogAge.BeforeInstall, stale.Log.Age);
        Assert.IsFalse(stale.AboutThisFolder);
        Assert.AreEqual(LogAge.Undated, undated.Log.Age);
        Assert.IsFalse(undated.AboutThisFolder);
    }

    [TestMethod]
    public async Task Without_local_app_data_there_is_no_log()
    {
        using var bed = new StandaloneBed(_installed);

        StandaloneReading reading = (await StandaloneLog.ReadAsync(new HostFolders(null, null, null, null, null), bed.Here.Root, _installed, bed.Store, bed.Records, TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(LogState.Missing, reading.Log.State);
        Assert.IsFalse(reading.AboutThisFolder);
    }

    [TestMethod]
    public async Task An_owner_check_that_throws_is_a_reader_failure()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        bed.Known(bed.Other, RouteId.Native);

        EvidenceReading<StandaloneReading> reading = await bed.ReadAsync(_installed, TestContext.CancellationToken, new ThrowingRecords());

        Assert.IsInstanceOfType<IOException>(reading.Failure);
        Assert.IsNull(reading.Evidence);
    }

    private sealed class ThrowingRecords : IInstallRecords
    {
        public Task<RecordedInstall?> FindAsync(string folder, CancellationToken cancellationToken) => throw new IOException("held");
    }
}

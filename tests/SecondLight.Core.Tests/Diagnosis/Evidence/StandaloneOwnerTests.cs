using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;
using SecondLight.Core.Routes;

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

        StandaloneReading reading = await bed.ReadAsync(_installed, TestContext.CancellationToken);

        Assert.AreEqual(StandaloneOwner.OnlyThisFolder, reading.Owner);
        Assert.IsTrue(reading.AboutThisFolder);
        Assert.IsTrue(reading.Log.Evidence!.Has(StandaloneLog.Frame));
    }

    [TestMethod]
    public async Task Another_standalone_install_may_have_written_the_log()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        bed.Known(bed.Other, RouteId.Standalone);

        StandaloneReading reading = await bed.ReadAsync(_installed, TestContext.CancellationToken);

        Assert.AreEqual(StandaloneOwner.OtherInstalls, reading.Owner);
        Assert.IsFalse(reading.AboutThisFolder);
    }

    [TestMethod]
    public async Task An_unreadable_record_among_the_others_leaves_the_owner_unknown()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(5));
        bed.Known(bed.Other, route: null);

        StandaloneReading reading = await bed.ReadAsync(_installed, TestContext.CancellationToken);

        Assert.AreEqual(StandaloneOwner.Unknown, reading.Owner);
        Assert.IsFalse(reading.AboutThisFolder);
    }

    [TestMethod]
    public async Task A_log_older_than_the_install_or_with_no_install_time_is_not_this_folder_s()
    {
        using var bed = new StandaloneBed(_installed.AddMinutes(-5));

        StandaloneReading stale = await bed.ReadAsync(_installed, TestContext.CancellationToken);
        StandaloneReading undated = await bed.ReadAsync(null, TestContext.CancellationToken);

        Assert.IsTrue(stale.Log.Stale);
        Assert.IsFalse(stale.AboutThisFolder);
        Assert.IsFalse(undated.Log.Stale);
        Assert.IsFalse(undated.AboutThisFolder);
    }

    [TestMethod]
    public async Task Without_local_app_data_there_is_no_log()
    {
        using var bed = new StandaloneBed(_installed);

        StandaloneReading reading = await StandaloneLog.ReadAsync(new HostFolders(null, null, null, null, null), bed.Here.Root, _installed, bed.Store, bed.Records, TestContext.CancellationToken);

        Assert.AreEqual(LogState.Missing, reading.Log.State);
        Assert.IsFalse(reading.AboutThisFolder);
    }
}

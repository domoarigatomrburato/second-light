namespace SecondLight.Core.Tests.State;

/// <summary>The store blocks its caller, so a wait inside it never needs the caller's thread back.</summary>
[TestClass]
public sealed class StoreOnUiThreadTests(TestContext testContext)
{
    private CancellationToken Cancellation => testContext.CancellationToken;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_held_file_retried_on_a_UI_thread_never_blocks_it(bool damaged)
    {
        using StateBed bed = new();
        bed.Set("attempts", 1, Cancellation);
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            Assert.Inconclusive("taking delete access away is a Unix file mode here, and a privileged process keeps it");
            return;
        }

        if (damaged)
        {
            bed.Plant("{not json");
        }

        string games = Path.GetDirectoryName(bed.File)!;
        File.SetUnixFileMode(games, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            // A UI thread runs its posted continuations only once the call returns: a store that waits for one never does.
            Thread ui = new(() =>
            {
                SynchronizationContext.SetSynchronizationContext(new NeverPumped());
                bed.Store.Drop(bed.Game, Cancellation);
            })
            { IsBackground = true };
            ui.Start();

            Assert.IsTrue(ui.Join(TimeSpan.FromSeconds(3)), "the store blocked its own thread");
            Assert.IsTrue(File.Exists(bed.File));
        }
        finally
        {
            File.SetUnixFileMode(games, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}

/// <summary>A UI thread's context that is never pumped while the thread is blocked: whatever is posted to it waits.</summary>
internal sealed class NeverPumped : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state)
    {
        // Dropped: the thread that would run it is the one blocked waiting.
    }
}

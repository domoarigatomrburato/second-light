using System.Runtime.Versioning;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Storage;

/// <summary>
/// The errors Windows gives for a file another handle holds or the user may not open, as the tool classifies them: a held
/// file is retried and then named, never taken for a damaged one. Windows only: elsewhere a held file is an advisory lock.
/// </summary>
[TestClass]
public sealed class HeldFileErrorTests : IDisposable
{
    private readonly GameTree _tree = new();

    public void Dispose() => _tree.Dispose();

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void A_file_another_handle_opened_alone_is_a_sharing_violation_and_held()
    {
        string dll = Planted();
        using FileStream theirs = new(dll, FileMode.Open, FileAccess.Read, FileShare.None);

        Exception refused = Assert.Throws<Exception>(() => File.Delete(dll));

        Assert.IsTrue(IoErrors.IsSharingViolation(refused), WindowsProbes.Describe(refused));
        Assert.IsTrue(HeldFileRetry.IsHeld(refused), WindowsProbes.Describe(refused));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [SupportedOSPlatform("windows")]
    public void A_range_another_handle_locked_is_a_lock_violation_and_held()
    {
        string dll = Planted();
        using FileStream theirs = new(dll, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        theirs.Lock(0, 6);
        using FileStream ours = new(dll, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        Exception refused = Assert.Throws<Exception>(() => ours.ReadExactly(new byte[6]));

        Assert.IsTrue(IoErrors.IsSharingViolation(refused), WindowsProbes.Describe(refused));
        Assert.IsTrue(HeldFileRetry.IsHeld(refused), WindowsProbes.Describe(refused));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void A_file_the_user_may_not_open_is_access_denied_which_the_retry_takes_for_held()
    {
        string dll = Planted();
        Access.Deny(dll);

        Exception refused = Assert.Throws<Exception>(() => File.OpenRead(dll).Dispose());

        Assert.IsInstanceOfType<UnauthorizedAccessException>(refused, WindowsProbes.Describe(refused));
        Assert.IsTrue(HeldFileRetry.IsHeld(refused));
        Assert.IsFalse(IoErrors.IsSharingViolation(refused));
    }

    private string Planted() => _tree.Add(TreeFile.Text("dxgi.dll", "theirs")).PathOf("dxgi.dll");
}

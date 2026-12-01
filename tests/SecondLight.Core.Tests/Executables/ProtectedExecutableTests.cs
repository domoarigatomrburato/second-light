using SecondLight.Core.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Executables;

/// <summary>
/// A store game's executable that Windows refuses to open while its folder is readable; on macOS
/// and Linux, a file whose permissions refuse reading stands in for it.
/// </summary>
[TestClass]
public sealed class ProtectedExecutableTests(TestContext testContext) : ExecutableTestBase(testContext)
{
    [TestMethod]
    public async Task A_listed_executable_whose_content_is_refused_is_protected()
    {
        string path = Write(new TestPe());
        Access.Deny(path);

        ExecutableReading reading = await Executable.ReadAsync(path, Ct);

        _ = Assert.IsInstanceOfType<ProtectedExecutable>(reading);
    }

    [TestMethod]
    public async Task A_refused_file_has_no_version_and_cannot_be_read_for_it()
    {
        string path = Write(new TestPe());
        Access.Deny(path);

        PeException failure = await FailsAsync(PeFailure.Unreadable, () => Executable.FileVersionAsync(path, Ct));

        Assert.IsInstanceOfType<UnauthorizedAccessException>(failure.InnerException);
    }
}

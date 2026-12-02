using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Tests.TestBeds;

/// <summary>
/// Real files changed the host's way, for the tests of the file behaviour the install rests on (install.md, "To verify against
/// primary sources"): the install's own disk, a refusal told with its Windows code, and a delete as the host permits it.
/// </summary>
internal static class HostFiles
{
    /// <summary>The install disk as production builds it: the real file system and clock, every held file tried as usual.</summary>
    public static InstallDisk Disk => new(new InstallRecords(NullLogger<InstallRecords>.Instance, TimeProvider.System), NoWriteSteps.Instance, TimeProvider.System, DiskSeam.Real);

    /// <summary>Writes <paramref name="text"/> at <paramref name="path"/> through the install disk: a new file, or over the person's.</summary>
    public static Task WriteAsync(string path, string text, bool over, CancellationToken cancellationToken)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return Disk.RunAsync(new WriteFile(path, FileFacts.Of(bytes), new GeneratedSource(bytes)) { Over = over }, cancellationToken);
    }

    /// <summary>What <paramref name="change"/> throws; it must throw.</summary>
    public static Exception Refusal(Action change) => Assert.Throws<Exception>(change);

    /// <summary>The refusal must be one the tool retries as a held file, a sharing or lock violation or not as <paramref name="sharing"/> says.</summary>
    public static void AssertHeld(Exception refusal, bool sharing)
    {
        string described = string.Create(CultureInfo.InvariantCulture, $"{refusal.GetType().Name} 0x{refusal.HResult:X8}: {refusal.Message}");
        Assert.IsTrue(HeldFileRetry.IsHeld(refusal), described);
        Assert.AreEqual(sharing, IoErrors.IsSharingViolation(refusal), described);
    }

    /// <summary>Deletes the file at <paramref name="path"/> if any, read-only or not: Windows deletes no read-only file as it is.</summary>
    public static void Delete(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
        File.Delete(path);
    }
}

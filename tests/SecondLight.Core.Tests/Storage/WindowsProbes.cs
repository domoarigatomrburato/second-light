using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Install;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Tests.Storage;

/// <summary>
/// What the probes of the Windows file behaviour the install rests on (install.md, "To verify against primary sources")
/// share: the install's own disk on real files, and a failure told with its Windows code.
/// </summary>
internal static class WindowsProbes
{
    /// <summary>The install disk as production builds it: the real file system and clock, every held file tried as usual.</summary>
    public static InstallDisk Disk => new(new InstallRecords(NullLogger<InstallRecords>.Instance, TimeProvider.System), NoWriteSteps.Instance, TimeProvider.System, DiskSeam.Real);

    /// <summary>Writes <paramref name="text"/> at <paramref name="path"/> through the install disk: a new file, or over the person's.</summary>
    public static Task WriteAsync(string path, string text, bool over, CancellationToken cancellationToken)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return Disk.RunAsync(new WriteFile(path, FileFacts.Of(bytes), new GeneratedSource(bytes)) { Over = over }, cancellationToken);
    }

    /// <summary>The failure as a line for an assertion: its type, its code and its message.</summary>
    public static string Describe(Exception? failure) =>
        failure is null ? "no failure" : string.Create(CultureInfo.InvariantCulture, $"{failure.GetType().Name} 0x{failure.HResult:X8}: {failure.Message}");
}

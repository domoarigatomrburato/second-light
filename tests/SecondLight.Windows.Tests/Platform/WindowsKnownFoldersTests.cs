using SecondLight.Core.Platform;
using SecondLight.Windows.Platform;

namespace SecondLight.Windows.Tests.Platform;

/// <summary>The known folders as the shell gives them. Runs on Windows only.</summary>
[TestClass]
public sealed class WindowsKnownFoldersTests
{
    [TestMethod]
    public void Every_known_folder_is_read_and_exists()
    {
        HostFolders folders = WindowsKnownFolders.Read();

        string?[] read = [folders.ProgramData, folders.LocalAppData, folders.AppData, folders.ProgramFiles, folders.ProgramFilesX86, folders.Desktop, folders.Downloads, folders.Documents];

        Assert.IsTrue(read.All(folder => folder is not null && Directory.Exists(folder)), string.Join("\n", read));
    }

    [TestMethod]
    public void The_local_app_data_folder_is_the_one_dotnet_names() =>
        Assert.AreEqual(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), WindowsKnownFolders.Read().LocalAppData, ignoreCase: true);
}

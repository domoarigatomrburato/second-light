using System.Text;
using SecondLight.Core.Net;
using SecondLight.Windows.Signatures;

namespace SecondLight.Windows.Tests.Signatures;

// TEMPORARY (M5 a): which System32 files carry an embedded signature, and whose; reported as an inconclusive message.
[TestClass]
public sealed class SignerProbe(TestContext testContext)
{
    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task Which_system_files_are_embedded_signed()
    {
        string system = Environment.SystemDirectory;
        string[] names = ["notepad.exe", "cmd.exe", "ntoskrnl.exe", "kernel32.dll", "ucrtbase.dll", "vcruntime140.dll", "msvcp140.dll", "d3dcompiler_47.dll", "MRT.exe", "curl.exe", "tar.exe", "wsl.exe", "dxgi.dll", "version.dll", "OpenSSH\\ssh.exe", "WindowsPowerShell\\v1.0\\powershell.exe", "msedge_proxy.exe", "MicrosoftEdgeUpdate.exe", "winget.exe", "xcopy.exe", "robocopy.exe", "certutil.exe", "msiexec.exe", "regedit.exe", "sfc.exe", "wuauclt.exe", "mstsc.exe", "OneDriveSetup.exe", "dxdiag.exe", "D3D12.dll", "d3d11.dll", "vulkan-1.dll", "msvcp140_1.dll", "vcruntime140_1.dll", "concrt140.dll", "mfc140u.dll", "ucrtbased.dll", "msvcr120.dll", "msvcr100.dll"];
        StringBuilder found = new("SIGNERS ");
        AuthenticodeVerifier verifier = new();
        foreach (string name in names)
        {
            string path = Path.Join(system, name);
            if (!File.Exists(path))
            {
                continue;
            }

            SignatureCheck check = await verifier.CheckAsync(path, testContext.CancellationToken);
            _ = found.Append(name).Append('=').Append(check.Status).Append('/').Append(check.Signer).Append("; ");
        }

        Assert.Inconclusive(found.ToString());
    }
}

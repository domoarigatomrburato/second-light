using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.Gpu;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Cli.Tests;

/// <summary>Whole outputs against the checked-in transcripts: <c>--check</c> for a few route families (cli.md, "Fixtures"), an install and its uninstall.</summary>
[TestClass]
public sealed class TranscriptTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task An_install_of_the_bridge()
    {
        using CliBed bed = new(testContext);

        Transcripts.AssertSame("install-bridge", await bed.RunAsync(Ct, bed.Root, "--route", "bridge"));
    }

    [TestMethod]
    public async Task An_uninstall()
    {
        using CliBed bed = new(testContext);
        Assert.AreEqual(0, (await bed.RunAsync(Ct, bed.Root, "--route", "bridge")).Code);

        Transcripts.AssertSame("remove-bridge", await bed.RunAsync(Ct, bed.Root, "--remove"));
    }

    [TestMethod]
    public async Task A_ready_direct3d_12_game()
    {
        using CliBed bed = new(testContext);

        Transcripts.AssertSame("ready-dx12", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task A_game_that_ships_dlss()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("nvngx_dlss.dll", GameFolders.Dll()));

        Transcripts.AssertSame("ships-dlss", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task An_amd_machine()
    {
        using CliBed bed = new(testContext);
        bed.Bed.Fakes.Card.Reading = new([GpuReadings.Adapter(GpuReadings.Amd, "AMD Radeon RX 7900 XTX")], null, []);

        Transcripts.AssertSame("amd", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task A_folder_with_no_executable()
    {
        using var bed = CliBed.WithoutExecutable(testContext);

        Transcripts.AssertSame("no-executable", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task A_32_bit_direct3d_9_game()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", new TestPe(TestPe.I386).WithImports("d3d9.dll").ToBytes()));

        Transcripts.AssertSame("32-bit-dx9", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task The_feeder_asked_for_on_a_32_bit_game()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", new TestPe(TestPe.I386).WithImports("d3d9.dll").ToBytes()));

        Transcripts.AssertSame("32-bit-feeder", await bed.RunAsync(Ct, bed.Root, "--check", "--route", "feeder"));
    }

    [TestMethod]
    public async Task A_direct3d_11_game()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", ServiceBed.Executable("d3d11.dll")));

        Transcripts.AssertSame("dx11", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task A_card_without_tensor_cores()
    {
        using CliBed bed = new(testContext);
        bed.Bed.Fakes.Card.Reading = new([GpuReadings.Card("NVIDIA GeForce GTX 1660 SUPER")], null, []);

        Transcripts.AssertSame("gtx-16", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task An_executable_of_an_architecture_the_tool_cannot_serve()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", new TestPe(TestPe.Arm64).WithImports("d3d12.dll").ToBytes()));

        Transcripts.AssertSame("arm64", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task A_vulkan_game()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", ServiceBed.Executable("vulkan-1.dll")));

        Transcripts.AssertSame("vulkan", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task An_opengl_game()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", ServiceBed.Executable("opengl32.dll")));

        Transcripts.AssertSame("opengl", await bed.RunAsync(Ct, bed.Root, "--check"));
    }

    [TestMethod]
    public async Task A_game_whose_api_cannot_be_read()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", ServiceBed.Executable("kernel32.dll")));

        Transcripts.AssertSame("api-unread", await bed.RunAsync(Ct, bed.Root, "--check"));
    }
}

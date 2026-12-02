using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>Which of NVIDIA's DLSS runtimes a game holds, with their versions, read from built game folders.</summary>
[TestClass]
public sealed class GameRuntimeFilesTests(TestContext testContext)
{
    private const string NestedDlss = "Engine/Plugins/Runtime/Nvidia/DLSS/Binaries/ThirdParty/Win64/nvngx_dlss.dll";
    private const string ExeFolder = "Alpha/Binaries/Win64";

    // The walk lists at most this many folders.
    private const int FolderBudget = 6000;

    [TestMethod]
    public async Task Alpha_Unreal_lists_its_nested_super_resolution_and_the_frame_generation_beside_the_executable()
    {
        using var tree = GameTree.Of(Runtime(NestedDlss, "3.7.20.0"), Runtime(ExeFolder + "/nvngx_dlssg.dll", "3.5.0.0"));

        GameRuntimeFiles read = await Read(tree, ExeFolder);

        Assert.AreEqual(
            $"SuperResolution {Rel(NestedDlss)} 3.7.20 | FrameGeneration {Rel(ExeFolder + "/nvngx_dlssg.dll")} 3.5.0",
            Lines(read));
        Assert.IsFalse(read.SearchStoppedEarly);
    }

    [TestMethod]
    public async Task Two_copies_of_one_build_are_each_listed()
    {
        using var tree = GameTree.Of(Runtime("Golf/bin/nvngx_dlss.dll", "310.2.1.0"), Runtime("Golf/storage/bin/nvngx_dlss.dll", "310.2.1.0"));

        GameRuntimeFiles read = await Read(tree, "Golf/bin");

        Assert.AreEqual($"SuperResolution {Rel("Golf/bin/nvngx_dlss.dll")} 310.2.1 | SuperResolution {Rel("Golf/storage/bin/nvngx_dlss.dll")} 310.2.1", Lines(read));
    }

    [TestMethod]
    public async Task A_32_bit_runtime_in_a_64_bit_game_is_not_listed()
    {
        using var tree = GameTree.Of(
            Runtime("nvngx_dlss.dll", "310.2.1.0"),
            TreeFile.Bytes("x86/nvngx_dlssg.dll", new TestPe(TestPe.I386).WithVersion(new VersionBlock("3.5.0.0")).ToBytes()));

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 310.2.1", Lines(await Read(tree, "")));
    }

    [TestMethod]
    public async Task A_file_under_the_helper_folder_is_not_listed_even_when_the_caller_names_it()
    {
        using var tree = GameTree.Of(Runtime("host64/nvngx_dlss.dll", "310.9.1.0"), Runtime("bin/host64/nvngx_dlssd.dll", "310.9.1.0"));

        GameRuntimeFiles read = await Read(tree, "", "host64/nvngx_dlss.dll", "bin\\host64\\nvngx_dlssd.dll");

        Assert.IsEmpty(read.Files);
    }

    [TestMethod]
    public async Task One_file_reached_through_a_link_and_named_by_the_caller_is_listed_once()
    {
        using var tree = GameTree.Of(Runtime("bin/nvngx_dlss.dll", "310.2.1.0"));
        _ = Directory.CreateSymbolicLink(tree.PathOf("linked"), tree.PathOf("bin"));

        GameRuntimeFiles read = await Read(tree, "linked", "bin/nvngx_dlss.dll", tree.PathOf("bin/nvngx_dlss.dll"), "BIN\\NVNGX_DLSS.DLL");

        Assert.HasCount(1, read.Files);
        Assert.AreEqual("310.2.1", read.Files[0].Version);
    }

    [TestMethod]
    public async Task A_file_the_walk_never_reaches_is_listed_when_the_caller_names_it_and_a_missing_one_is_not()
    {
        using var tree = GameTree.Of(Runtime("1/2/3/4/5/6/7/8/9/10/nvngx_dlssd.dll", "310.3.0.0"));

        GameRuntimeFiles walked = await Read(tree, "");
        GameRuntimeFiles named = await Read(tree, "", "1/2/3/4/5/6/7/8/9/10/nvngx_dlssd.dll", "gone/nvngx_dlss.dll");

        Assert.IsEmpty(walked.Files);
        Assert.AreEqual($"RayReconstruction {Rel("1/2/3/4/5/6/7/8/9/10/nvngx_dlssd.dll")} 310.3.0", Lines(named));
    }

    [TestMethod]
    public async Task A_named_path_leading_out_of_the_game_folder_is_ignored()
    {
        using GameTree tree = GameTree.Of(Runtime("Game/nvngx_dlss.dll", "310.2.1.0")).Folder("Game/Sub");
        using var outside = GameTree.Of(Runtime("nvngx_dlssg.dll", "310.2.1.0"));
        string game = tree.PathOf("Game");

        GameRuntimeFiles read = await GameRuntimeFilesReader.ReadAsync(
            tree.PathOf("Game/Sub"), tree.PathOf("Game/Sub"), ["../nvngx_dlss.dll", "..\\nvngx_dlss.dll", outside.PathOf("nvngx_dlssg.dll"), game + "/../Game/nvngx_dlss.dll"], testContext.CancellationToken);

        Assert.IsEmpty(read.Files);
    }

    [TestMethod]
    public async Task A_named_path_leaving_the_game_folder_through_a_link_is_ignored()
    {
        using var tree = GameTree.Of(Runtime("nvngx_dlss.dll", "310.2.1.0"));
        using var outside = GameTree.Of(Runtime("nvngx_dlssg.dll", "310.2.1.0"));
        TestFiles.LinkOrSkip(tree.PathOf("out"), outside.Root);

        GameRuntimeFiles read = await Read(tree, "", "out/nvngx_dlssg.dll", tree.PathOf("out/nvngx_dlssg.dll"));

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 310.2.1", Lines(read));
    }

    [TestMethod]
    public async Task An_install_folder_outside_the_game_folder_is_not_looked_in()
    {
        using var tree = GameTree.Of(Runtime("nvngx_dlss.dll", "310.2.1.0"));
        using var outside = GameTree.Of(Runtime("nvngx_dlssg.dll", "310.2.1.0"));
        TestFiles.LinkOrSkip(tree.PathOf("out"), outside.Root);

        GameRuntimeFiles elsewhere = await GameRuntimeFilesReader.ReadAsync(tree.Root, outside.Root, [], testContext.CancellationToken);
        GameRuntimeFiles linked = await Read(tree, "out");

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 310.2.1", Lines(elsewhere));
        Assert.AreEqual("SuperResolution nvngx_dlss.dll 310.2.1", Lines(linked));
    }

    [TestMethod]
    public async Task A_runtime_that_cannot_be_read_is_listed_with_the_empty_version()
    {
        using var tree = GameTree.Of(Runtime("nvngx_dlss.dll", "310.2.1.0"));
        Access.Deny(tree.PathOf("nvngx_dlss.dll"));

        Assert.AreEqual("SuperResolution nvngx_dlss.dll ", Lines(await Read(tree, "")));
    }

    [TestMethod]
    public async Task A_file_with_no_version_is_listed_with_the_empty_version()
    {
        using var tree = GameTree.Of(TreeFile.Bytes("nvngx_dlss.dll", new TestPe(TestPe.Amd64).ToBytes()));

        Assert.AreEqual("SuperResolution nvngx_dlss.dll ", Lines(await Read(tree, "")));
    }

    [TestMethod]
    public async Task A_file_by_a_runtimes_name_that_is_no_program_is_not_listed()
    {
        using var tree = GameTree.Of(Runtime("nvngx_dlss.dll", "310.2.1.0"), TreeFile.Text("nvngx_dlssg.dll", "not a program"));

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 310.2.1", Lines(await Read(tree, "")));
    }

    [TestMethod]
    public async Task The_families_are_listed_in_their_order_and_names_match_in_any_case()
    {
        using var tree = GameTree.Of(Runtime("NVNGX_DLSSD.DLL", "1.0.0.0"), Runtime("Nvngx_Dlssg.dll", "2.0.0.0"), Runtime("a/nvngx_dlss.dll", "3.0.0.1"));

        Assert.AreEqual($"SuperResolution {Rel("a/nvngx_dlss.dll")} 3.0.0.1 | FrameGeneration Nvngx_Dlssg.dll 2.0.0 | RayReconstruction NVNGX_DLSSD.DLL 1.0.0", Lines(await Read(tree, "")));
    }

    [TestMethod]
    [Timeout(20_000, CooperativeCancellation = true)] // 6000 folders are made on disk first.
    public async Task A_tree_within_the_folder_budget_is_read_whole_and_one_folder_more_stops_the_search_early()
    {
        // The game folder, 5998 folders directly in it and the one holding the runtime: the walk lists all 6000.
        using GameTree tree = Wide(FolderBudget - 2);
        _ = tree.Add(Runtime("zz/nvngx_dlss.dll", "310.2.1.0"));

        GameRuntimeFiles whole = await Read(tree, "");
        _ = tree.Folder("d5998");
        GameRuntimeFiles stopped = await Read(tree, "zz");

        Assert.IsFalse(whole.SearchStoppedEarly);
        Assert.AreEqual($"SuperResolution {Rel("zz/nvngx_dlss.dll")} 310.2.1", Lines(whole));
        Assert.IsTrue(stopped.SearchStoppedEarly);
        Assert.AreEqual($"SuperResolution {Rel("zz/nvngx_dlss.dll")} 310.2.1", Lines(stopped), "the install folder is looked in directly");
    }

    private static TreeFile Runtime(string path, string version) =>
        TreeFile.Bytes(path, new TestPe(TestPe.Amd64).WithVersion(new VersionBlock(version)).ToBytes());

    // A game folder with this many empty folders directly in it, named before "zz".
    private static GameTree Wide(int folders)
    {
        GameTree tree = new();
        for (int i = 0; i < folders; i++)
        {
            _ = tree.Folder($"d{i:D4}");
        }

        return tree;
    }

    // A path relative to the game folder as the host spells it.
    private static string Rel(string path) => TestFiles.Under("", path);

    private static string Lines(GameRuntimeFiles read) => string.Join(" | ", read.Files.Select(file => $"{file.Family} {file.Path} {file.Version}"));

    private Task<GameRuntimeFiles> Read(GameTree tree, string install, params string[] extra) =>
        GameRuntimeFilesReader.ReadAsync(tree.Root, tree.PathOf(install), extra, testContext.CancellationToken);
}

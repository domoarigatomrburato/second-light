using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The bounded walk of the game's own files: its roots and names, what counts, the container climb and the caps.</summary>
[TestClass]
public sealed class GameWritesTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _after = _installed.AddMinutes(10);

    [TestMethod]
    public void The_roots_are_the_per_user_data_folders_that_are_set()
    {
        string local = Path.Join("C", "AppData", "Local");

        CollectionAssert.AreEqual(
            (string[])[local, local + "Low", "Roaming", Path.Join("Docs", "My Games"), Path.Join("Me", "Saved Games")],
            GameWritesWalk.UserDataRoots(new HostFolders(null, local + Path.DirectorySeparatorChar, "Roaming", null, null, Documents: "Docs"), "Me").Select(Path.TrimEndingDirectorySeparator).ToArray());
        Assert.IsEmpty(GameWritesWalk.UserDataRoots(new HostFolders(null, null, null, null, null), null));
    }

    [TestMethod]
    [DataRow("Stalker2-Win64-Shipping.exe", "Stalker2")]
    [DataRow("ArkClient.exe", "ArkClient|Ark")]
    [DataRow("witcher3_x64.exe", "witcher3_x64|witcher3|witcher3_x")]
    [DataRow("Arma64.exe", "Arma64|Arma")]
    [DataRow("Game.exe", "")]
    [DataRow("64.exe", "64")]
    public void The_names_come_from_the_executable_s_stem_without_its_engine_ending(string executable, string names) =>
        CollectionAssert.AreEqual(names.Split('|', StringSplitOptions.RemoveEmptyEntries).Append("Folder").ToArray(), GameWritesWalk.UserDataNames(Path.Join("Lib", "Folder"), executable).ToArray());

    [TestMethod]
    public void The_names_climb_the_container_folders_to_the_game_s_root_and_skip_store_names()
    {
        string install = Path.Join("steamapps", "common", "Stalker2", "Stalker2", "Binaries", "Win64");

        CollectionAssert.AreEqual(
            (string[])["Stalker2"],
            GameWritesWalk.UserDataNames(install, @"Stalker2\Binaries\Win64\Stalker2-Win64-Shipping.exe").ToArray());
        CollectionAssert.AreEqual((string[])["Witcher"], GameWritesWalk.UserDataNames(Path.Join("Steam", "steamapps", "common"), "Witcher.exe").ToArray());

        // The climb goes three containers up at most: the game's root four up is not reached.
        CollectionAssert.AreEqual((string[])["Run"], GameWritesWalk.UserDataNames(Path.Join("Deep", "bin", "x64", "Win64", "bin64"), "Run.exe").ToArray());
    }

    [TestMethod]
    public void A_file_the_game_wrote_in_its_per_user_folder_after_the_install_counts()
    {
        using var user = GameTree.Of(
            Written("Stalker2/Saved/SaveGames/slot1.dat", _after),
            Written("Stalker2/Saved/Logs/early.log", _installed.AddSeconds(30)));
        using var game = new GameTree("Win64");

        GameWrites writes = Walk(game.Root, "Stalker2-Win64-Shipping.exe", user.Root);

        Assert.AreEqual(new GameWrite(Path.Join("Saved", "SaveGames", "slot1.dat"), _after), writes.Newest);
        Assert.IsFalse(writes.Stopped);
    }

    [TestMethod]
    public void Our_files_code_archives_and_sidecars_do_not_count()
    {
        using var game = GameTree.Of(
            Written("ReShade.log", _after),
            Written("OptiScaler.ini", _after),
            Written("second-light.json", _after),
            Written("dxgi.dll", _after),
            Written("Game.exe", _after),
            Written("shaders.zip", _after),
            Written("nvngx_dlss.dll.second-light-backup", _after),
            Written("settings.cfg.dlss5-part", _after),
            Written("render.tmp", _after),
            Written("recorded.cfg", _after),
            Written("Config/user.ini", _installed.AddMinutes(5)));

        GameWrites writes = GameWritesWalk.Walk(game.Root, "Game.exe", _installed, [], [@"sub\recorded.cfg"], new StepClock(TimeSpan.Zero)).Evidence!;

        Assert.AreEqual(new GameWrite(Path.Join("Config", "user.ini"), _installed.AddMinutes(5)), writes.Newest);
    }

    [TestMethod]
    public void The_walk_climbs_container_folders_to_the_game_s_named_sub_folders_and_stops_at_its_root()
    {
        using var tree = GameTree.Of(
            Written("Stalker2/Saved/Logs/Stalker2.log", _after),
            Written("Stalker2/Binaries/Win64/Logs/old.log", _installed),
            Written("Stalker2/Saved.log", _after.AddMinutes(1)),
            Written("Other game/Saved/Logs/newer.log", _after.AddHours(1)));

        GameWrites writes = Walk(tree.PathOf("Stalker2/Binaries/Win64"), "Stalker2.exe", userData: null);

        Assert.AreEqual(new GameWrite(Path.Join("Saved", "Logs", "Stalker2.log"), _after), writes.Newest);
    }

    [TestMethod]
    public void A_parent_s_own_files_are_not_read()
    {
        using var tree = GameTree.Of(Written("Binaries/settings.cfg", _after), Written("Binaries/Win64/Game.exe", _installed));

        Assert.IsNull(Walk(tree.PathOf("Binaries/Win64"), "Game.exe", userData: null).Newest);
    }

    [TestMethod]
    public void The_walk_stops_at_its_entry_caps()
    {
        using var game = new GameTree();
        // Twelve distinct folders the walk looks in, 400 entries each: past the 4,000 cap.
        foreach (string folder in (string[])["", "Saved/Logs", "Saved/SaveGames", "Saved/Config/WindowsClient", "Saved/Config/Windows", "Saved", "Logs", "Config", "SavedGames", "profiles", "UserData", "savegames"])
        {
            _ = Directory.CreateDirectory(Path.Join(game.Root, folder));
            for (int file = 0; file < GameWritesWalk.PerFolder + 10; file++)
            {
                File.WriteAllText(Path.Join(game.Root, folder, $"f{file}.txt"), "", System.Text.Encoding.UTF8);
            }
        }

        GameWrites writes = Walk(game.Root, "Game.exe", userData: null);

        Assert.IsTrue(writes.Stopped);
        Assert.AreEqual(GameWritesWalk.MaxEntries, writes.Entries);
    }

    [TestMethod]
    public void The_walk_stops_when_its_time_is_spent()
    {
        using var game = GameTree.Of(Written("a.txt", _after), Written("b.txt", _after), Written("c.txt", _after));

        GameWrites writes = GameWritesWalk.Walk(game.Root, "Game.exe", _installed, [], [], new StepClock(TimeSpan.FromMilliseconds(400))).Evidence!;

        Assert.IsTrue(writes.Stopped);
        Assert.AreEqual(2, writes.Entries);
    }

    [TestMethod]
    public void A_walk_that_ends_on_its_4000th_entry_left_nothing_unvisited()
    {
        using var game = new GameTree();
        // Every folder the walk looks in, 400 entries each with the sub-folders counted: exactly the 4,000 cap, all of it read.
        foreach (string folder in (string[])["Saved/Logs", "Saved/SaveGames", "Logs", "Config", "SavedGames", "profiles", "UserData", "savegames"])
        {
            _ = Directory.CreateDirectory(Path.Join(game.Root, folder));
        }

        foreach (string folder in (string[])["", "Saved/Logs", "Saved/SaveGames", "Saved", "Logs", "Config", "SavedGames", "profiles", "UserData", "savegames"])
        {
            Fill(Path.Join(game.Root, folder), GameWritesWalk.PerFolder);
        }

        GameWrites writes = Walk(game.Root, "Game.exe", userData: null);

        Assert.AreEqual(GameWritesWalk.MaxEntries, writes.Entries);
        Assert.IsFalse(writes.Stopped);
    }

    [TestMethod]
    public void A_folder_past_its_own_cap_leaves_entries_unvisited()
    {
        using var game = new GameTree();
        Fill(game.Root, GameWritesWalk.PerFolder + 1);

        GameWrites writes = Walk(game.Root, "Game.exe", userData: null);

        Assert.AreEqual(GameWritesWalk.PerFolder, writes.Entries);
        Assert.IsTrue(writes.Stopped);
    }

    [TestMethod]
    public void A_walk_whose_time_runs_out_after_its_last_entry_left_nothing_unvisited()
    {
        using var game = GameTree.Of(Written("a.txt", _after), Written("b.txt", _after));

        GameWrites writes = GameWritesWalk.Walk(game.Root, "Game.exe", _installed, [], [], new StepClock(TimeSpan.FromMilliseconds(400))).Evidence!;

        Assert.AreEqual(2, writes.Entries);
        Assert.IsFalse(writes.Stopped);
    }

    [TestMethod]
    public void A_walk_that_fails_says_so_rather_than_finding_nothing()
    {
        using var game = GameTree.Of(Written("a.txt", _after));

        EvidenceReading<GameWrites> reading = GameWritesWalk.Walk(game.Root, "Game.exe", _installed, [], [], new BrokenClock());

        Assert.IsNull(reading.Evidence);
        Assert.IsInstanceOfType<InvalidOperationException>(reading.Failure);
    }

    // Files in folder until it holds entries entries, its sub-folders counted.
    private static void Fill(string folder, int entries)
    {
        int there = Directory.EnumerateFileSystemEntries(folder).Count();
        for (int file = there; file < entries; file++)
        {
            File.WriteAllText(Path.Join(folder, $"f{file}.txt"), "", System.Text.Encoding.UTF8);
        }
    }

    private static TreeFile Written(string path, DateTimeOffset at) => new(path) { Content = "x"u8.ToArray(), Modified = at };

    private static GameWrites Walk(string install, string executable, string? userData) =>
        GameWritesWalk.Walk(install, executable, _installed, userData is null ? [] : [userData], [], new StepClock(TimeSpan.Zero)).Evidence!;

    // A clock that moves on by step each time it is read.
    private sealed class StepClock(TimeSpan step) : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            long now = _ticks;
            _ticks += step.Ticks;
            return now;
        }
    }

    // A clock that cannot be read.
    private sealed class BrokenClock : TimeProvider
    {
        public override long GetTimestamp() => throw new InvalidOperationException("no clock");
    }
}

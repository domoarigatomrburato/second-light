using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// Config edits across an install whose game folder is not the previous one's (the record sits in <c>bin</c>, first below the
/// game folder, now the game folder itself): every edit the commit keeps or releases, and every one a rollback hands back, names
/// its file from the folder of the record that holds it.
/// </summary>
[TestClass]
public sealed class ConfigEditFolderTests
{
    private static readonly string _game = Path.Join(Path.GetTempPath(), "Game");
    private static readonly string _bin = Path.Join(_game, "bin");

    [TestMethod]
    public void The_commit_releases_what_the_previous_install_still_released_named_from_the_new_game_folder()
    {
        InstallRecord committed = Releases.Committed(Open(), Prior());

        Assert.IsTrue(committed.Releasing is { ConfigEdits: [{ File: "rtx.conf" }, { File: "dxvk.conf" }] });
    }

    [TestMethod]
    public void A_rollback_hands_back_an_edit_it_could_not_undo_named_from_the_previous_game_folder() =>
        Assert.AreEqual("bin/rtx.conf", Prior().Back(Edit("rtx.conf")).File);

    // The previous install, its game folder above bin: its own edit, and one it still released.
    private static PriorInstall Prior() => PriorInstall.Before(Open(), _bin, new InstallPaths(_bin), NullLogger.Instance);

    private static InstallRecord Open() => Recorded.Install() with
    {
        State = RecordState.Installing,
        Previous = Recorded.Install("bin") with
        {
            ConfigEdits = [Edit("bin/rtx.conf")],
            Releasing = new([], []) { ConfigEdits = [Edit("bin/dxvk.conf")] },
        },
    };

    private static ConfigEdit Edit(string file) => new(file, null, GameFolders.RtxNeuralKey, null, false, true, "True", true);
}

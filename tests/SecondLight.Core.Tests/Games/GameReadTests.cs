using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Games;

/// <summary>
/// Reading a game through the service: the view holds what the pieces give when each is read on its own, whatever the
/// folder's record says, and reading writes nothing. A folder holding no executable is a view that says so, and its install
/// is refused with the library's verdict.
/// </summary>
[TestClass]
public sealed class GameReadTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow(RecordShape.None)]
    [DataRow(RecordShape.Readable)]
    [DataRow(RecordShape.Newer)]
    [DataRow(RecordShape.Damaged)]
    public async Task The_view_holds_what_the_pieces_give_apart_whatever_the_record_says(RecordShape shape)
    {
        using ServiceBed bed = new(testContext, TreeFile.Bytes("nvngx_dlss.dll", GameFolders.Dll("the game's own DLSS")));
        RecordShapes.Plant(bed.Root, shape);
        TreeSnapshot before = bed.Folder();

        GameView view = await bed.ReadAsync(Ct);

        Assert.AreEqual(await ServiceViews.ApartAsync(bed, view.Entry, Ct), ServiceViews.Text(view));
        Assert.AreEqual(RecordShapes.Installed(shape), view.Installed);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_record_whose_route_this_version_no_longer_knows_reads_as_installed_route_unknown()
    {
        using ServiceBed bed = new(testContext);
        Recorded.Plant(bed.Root, Recorded.Install().WithUnknownReplay());

        GameView view = await bed.ReadAsync(Ct);

        Assert.IsTrue(view is { Installed: true, RouteUnknown: true });
    }

    [TestMethod]
    public async Task A_record_this_version_reads_whole_is_installed_with_its_route_known()
    {
        using ServiceBed bed = new(testContext);
        Recorded.Plant(bed.Root, Recorded.Install());

        GameView view = await bed.ReadAsync(Ct);

        Assert.IsTrue(view is { Installed: true, RouteUnknown: false });
    }

    [TestMethod]
    public async Task The_runtimes_leave_out_what_the_record_lists_as_ours()
    {
        using ServiceBed bed = new(testContext, TreeFile.Bytes("nvngx_dlss.dll", GameFolders.Dll("ours")));
        RecordShapes.Plant(bed.Root, RecordShape.Readable);

        GameView view = await bed.ReadAsync(Ct);

        Assert.IsFalse(view.Runtimes!.OwnDlss);
    }

    [TestMethod]
    public async Task A_folder_without_an_executable_is_a_view_that_says_so_and_its_install_is_refused()
    {
        using var bed = ServiceBed.WithoutExecutable(testContext);

        GameView view = await bed.ReadAsync(Ct);
        RouteInstallOutcome outcome = await bed.InstallAsync(view, RouteId.Bridge, Ct);
        RoutePreview preview = await bed.PreviewAsync(view, RouteId.Bridge, Ct);

        Assert.IsNotNull(view.Entry.Unsupported);
        Assert.IsFalse(preview.Check.CanInstall);
        Assert.IsTrue(view is { Runtimes: null, Facts: null, Offer: null });
        Assert.AreEqual(BlockerKind.Game, RouteOutcomes.RefusedAs(outcome));
    }
}

/// <summary>The states a folder's record can be in, as a read sees them.</summary>
public enum RecordShape
{
    /// <summary>No record.</summary>
    None,

    /// <summary>An installed record listing <c>nvngx_dlss.dll</c> as ours.</summary>
    Readable,

    /// <summary>A record from a newer build.</summary>
    Newer,

    /// <summary>A file that is not a record.</summary>
    Damaged,
}

/// <summary>Records planted in a game folder, one per <see cref="RecordShape"/>.</summary>
internal static class RecordShapes
{
    /// <summary>Plants the record <paramref name="shape"/> names in <paramref name="folder"/>.</summary>
    public static void Plant(string folder, RecordShape shape)
    {
        switch (shape)
        {
            case RecordShape.Readable:
                Recorded.Plant(folder, Recorded.Install("", Recorded.Ours("nvngx_dlss.dll", FileFacts.Of(File.ReadAllBytes(Path.Join(folder, "nvngx_dlss.dll"))))));
                break;
            case RecordShape.Newer:
                Recorded.Plant(folder, Recorded.Install() with { FormatVersion = InstallRecords.Format + 1 });
                break;
            case RecordShape.Damaged:
                File.WriteAllText(Path.Join(folder, RecordNames.InstallRecord), "not a record");
                break;
            case RecordShape.None:
            default:
                break;
        }
    }

    /// <summary>Whether a folder with the record <paramref name="shape"/> names reads as installed.</summary>
    public static bool Installed(RecordShape shape) => shape == RecordShape.Readable;
}

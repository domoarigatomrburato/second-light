using SecondLight.Core.Games;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Games;

/// <summary>
/// What a game's folder says about the routes, as the view's facts read it: an RE Engine game by its marker, and whether the
/// multi-frame generation unlock's loader can go in under a name the executable imports.
/// </summary>
[TestClass]
public sealed class FolderFactsTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow(LoaderShape.Free, false, true)]
    [DataRow(LoaderShape.TakenBySomebodyElse, false, false)]
    [DataRow(LoaderShape.HeldByOurs, false, true)]
    [DataRow(LoaderShape.DirectInputOnRe, true, false)]
    [DataRow(LoaderShape.DirectInputElsewhere, false, true)]
    public async Task The_facts_say_whether_the_loader_has_a_name_free_and_whether_the_game_is_re_engine(LoaderShape shape, bool reEngine, bool free)
    {
        using ServiceBed bed = new(testContext, LoaderShapes.Files(shape));
        LoaderShapes.Plant(bed.Root, shape);

        GameView view = await bed.ReadAsync(Ct);

        Assert.AreEqual(reEngine, view.Facts!.IsReEngine);
        Assert.AreEqual(free, view.Facts.LoaderNameFree);
    }

    [TestMethod]
    [DataRow(LoaderShape.Free)]
    [DataRow(LoaderShape.TakenBySomebodyElse)]
    [DataRow(LoaderShape.HeldByOurs)]
    [DataRow(LoaderShape.DirectInputOnRe)]
    [DataRow(LoaderShape.DirectInputElsewhere)]
    public async Task The_facts_loader_name_agrees_with_the_plans_choice_over_the_whole_survey(LoaderShape shape)
    {
        using ServiceBed bed = new(testContext, LoaderShapes.Files(shape));
        LoaderShapes.Plant(bed.Root, shape);

        GameView view = await bed.ReadAsync(Ct);

        Assert.AreEqual(await LoaderShapes.PlanChoiceAsync(bed, view, Ct), view.Facts!.LoaderNameFree);
    }
}

/// <summary>Game folders for the multi-frame generation loader.</summary>
public enum LoaderShape
{
    /// <summary>The executable imports <c>version.dll</c>, and nothing is under that name.</summary>
    Free,

    /// <summary>The executable imports <c>version.dll</c>, and somebody else's file is under that name.</summary>
    TakenBySomebodyElse,

    /// <summary>The executable imports <c>version.dll</c>, and our own loader from an earlier install is under that name.</summary>
    HeldByOurs,

    /// <summary>An RE Engine game whose executable imports only <c>dinput8.dll</c>, which REFramework takes.</summary>
    DirectInputOnRe,

    /// <summary>Any other game whose executable imports only <c>dinput8.dll</c>.</summary>
    DirectInputElsewhere,
}

/// <summary>The folders of <see cref="LoaderShape"/>.</summary>
internal static class LoaderShapes
{
    private static readonly byte[] _loader = GameFolders.Dll("a loader");

    /// <summary>The game folder's files.</summary>
    public static TreeFile[] Files(LoaderShape shape) => shape switch
    {
        LoaderShape.Free => [Exe("version.dll")],
        LoaderShape.TakenBySomebodyElse or LoaderShape.HeldByOurs => [Exe("version.dll"), TreeFile.Bytes("version.dll", _loader)],
        LoaderShape.DirectInputOnRe => [Exe("dinput8.dll"), TreeFile.Bytes("re_chunk_000.pak", [1, 2, 3])],
        _ => [Exe("dinput8.dll")],
    };

    /// <summary>The record an earlier install left, when <paramref name="shape"/> has one.</summary>
    public static void Plant(string folder, LoaderShape shape)
    {
        if (shape == LoaderShape.HeldByOurs)
        {
            Recorded.Plant(folder, Recorded.Install("", Recorded.Ours("version.dll", FileFacts.Of(_loader))));
        }
    }

    /// <summary>Whether the plans' own choice, over the whole survey of <paramref name="view"/>'s folder with its record, finds the loader a name.</summary>
    public static async Task<bool> PlanChoiceAsync(ServiceBed bed, GameView view, CancellationToken cancellationToken)
    {
        SurveyRequest request = new(bed.Root, view.InstallFolder, view.Record, bed.Host.SystemFolder)
        {
            Executable = view.Entry.Executable,
            RemixRuntime = null,
        };
        FolderSurvey survey = await FolderSurvey.ReadAsync(request, cancellationToken);
        return MultiFrameGeneration.CanGoIn(LoaderFolder.Of(survey), view.Facts!.IsReEngine);
    }

    private static TreeFile Exe(string loader) => TreeFile.Bytes("Game.exe", ServiceBed.Executable("d3d12.dll", loader));
}

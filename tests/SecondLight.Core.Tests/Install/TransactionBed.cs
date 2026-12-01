using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.State;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// A game folder, the tool's data folder with its per-game state, and install transactions over them: plans
/// built by hand, run with crash, full-drive, cancel and lock points, and the record and note read back.
/// </summary>
internal sealed class TransactionBed : IDisposable
{
    private readonly GameTree _data;

    public TransactionBed(params IEnumerable<TreeFile> files)
        : this(GameTree.Of(files), new GameTree("second-light"))
    {
    }

    private readonly bool _ownsData = true;

    private TransactionBed(GameTree tree, GameTree data)
    {
        Tree = tree;
        _data = data;
        Store = new GameStateStore(_data.Root, Time);
    }

    // Another game folder beside first's: the same data folder, per-game state, clock and shared places.
    private TransactionBed(GameTree tree, TransactionBed first)
    {
        Tree = tree;
        _data = first._data;
        _ownsData = false;
        Store = first.Store;
        Time = first.Time;
        Shared = first.Shared;
    }

    /// <summary>The tool's data folder.</summary>
    public string DataRoot => _data.Root;

    /// <summary>The registry and layer folder the next transaction's layer and graphics preference steps change; none by default.</summary>
    public SharedPlaces? Shared { get; set; }

    /// <summary>A bed for another game holding <paramref name="files"/>, sharing this one's data folder, state store and shared places.</summary>
    public TransactionBed Beside(params IEnumerable<TreeFile> files) => new(GameTree.Of(files), this);

    public GameTree Tree { get; }

    public RecordingTimers Time { get; private init; } = new();

    public GameStateStore Store { get; }

    /// <summary>The tool's data folder, where the store keeps its notes.</summary>
    public string DataFolder => _data.Root;

    /// <summary>The programs running: start one from the game folder to see a refusal.</summary>
    public FakeProcesses Processes { get; } = new();

    public FakeLogger Log { get; } = new();

    /// <summary>The install folder, relative to the game folder.</summary>
    public string InstallFolder { get; init; } = "";

    /// <summary>The failure note the folder has.</summary>
    public FailureNote? Note => FailureNotes.Read(Store, GameIdentity.Of(Tree.PathOf(InstallFolder)));

    /// <summary>Told before every change the next transaction makes: crash, full-drive, cancel and look points.</summary>
    public IWriteSteps Steps { get; set; } = NoWriteSteps.Instance;

    /// <summary>The renames and deletes transactions go through: hold a file with <see cref="HeldPaths"/>.</summary>
    public DiskSeam Seam { get; set; } = SimulatedCrashDisk.Seam;

    /// <summary>Where the next transaction reports its progress.</summary>
    public IProgress<InstallProgress>? Progress { get; set; }

    /// <summary>The records over the bed's clock.</summary>
    public InstallRecords Records() => new(NullLogger<InstallRecords>.Instance, Time);

    public InstallTransaction Transaction() =>
        new(Records(), Store, FakeFreeSpace.OneDrive, Processes, Time, Log, Steps, Seam) { Shared = Shared };

    public Task<InstallOutcome> InstallAsync(InstallPlan plan, CancellationToken cancellationToken) =>
        Transaction().RunAsync(plan, Progress, cancellationToken);

    /// <summary>A new transaction's recovery of the folder, and nothing else, with every step going ahead.</summary>
    public Task<InstallOutcome?> RecoverAsync(CancellationToken cancellationToken)
    {
        Steps = NoWriteSteps.Instance;
        return Transaction().RecoverAsync(Tree.Root, Tree.PathOf(InstallFolder), "1.0.0-test", cancellationToken);
    }

    public TreeSnapshot Snapshot() => TreeSnapshot.Of(Tree.Root);

    /// <summary>A bed holding a copy of this one's game folder and data folder, attributes and times included: one installed template, many runs.</summary>
    public TransactionBed Clone()
    {
        TransactionBed clone = new(new GameTree(), new GameTree("second-light")) { InstallFolder = InstallFolder };
        Copy(Tree.Root, clone.Tree.Root);
        Copy(_data.Root, clone._data.Root);
        return clone;
    }

    public void Dispose()
    {
        Tree.Dispose();
        if (_ownsData)
        {
            _data.Dispose();
        }
    }

    private static void Copy(string from, string to)
    {
        foreach (string folder in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
        {
            _ = Directory.CreateDirectory(Path.Join(to, Path.GetRelativePath(from, folder)));
        }

        foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Join(to, Path.GetRelativePath(from, file));
            File.Copy(file, copy);
            File.SetLastWriteTimeUtc(copy, File.GetLastWriteTimeUtc(file));
            File.SetAttributes(copy, File.GetAttributes(file));
        }
    }
}

/// <summary>A bed's shared places for a copy of its data folder.</summary>
internal static class SharedCopies
{
    /// <summary>
    /// Empty registries and <paramref name="shared"/>'s layer folder moved from below <paramref name="data"/> to below
    /// <paramref name="copy"/>; null when <paramref name="shared"/> is. A registration names its manifest and its program by
    /// full path, in the registry and in the record, so registries holding any value cannot follow a copy.
    /// </summary>
    /// <exception cref="InvalidOperationException">The registries hold a value.</exception>
    public static SharedPlaces? Copy(SharedPlaces? shared, string data, string copy)
    {
        if (shared is null)
        {
            return null;
        }

        if (!((FakeUserRegistry)shared.User).IsEmpty || !((Library.Stores.FakeRegistry)shared.Machine).IsEmpty)
        {
            throw new InvalidOperationException("a bed with shared registrations cannot be cloned: build it per crash point");
        }

        return new(new FakeUserRegistry(), new Library.Stores.FakeRegistry(), shared.LayerFolder is { } layers ? Path.Join(copy, Path.GetRelativePath(data, layers)) : null);
    }
}

/// <summary>
/// The real disk without the flush to it: a crash the beds simulate (a write point that throws) never loses what the
/// system had not written yet, so the durability only a power cut tests is left out, and with it the waits for the disk.
/// </summary>
internal static class SimulatedCrashDisk
{
    public static DiskSeam Seam { get; } = DiskSeam.Real with { Flush = static _ => { } };
}

/// <summary>A file another program holds: renames from or to it, and deletes of it, fail with a sharing violation.</summary>
internal sealed class HeldPaths
{
    private readonly HashSet<string> _held = [with(StringComparer.OrdinalIgnoreCase)];

    public DiskSeam Seam => SimulatedCrashDisk.Seam with
    {
        Move = (from, to) =>
        {
            Check(from);
            Check(to);
            File.Move(from, to, overwrite: false);
        },
        Delete = path =>
        {
            Check(path);
            File.Delete(path);
        },
        Replace = (from, to) =>
        {
            Check(from);
            Check(to);
            File.Move(from, to, overwrite: true);
        },
    };

    public HeldPaths Hold(string path)
    {
        _ = _held.Add(Path.GetFullPath(path));
        return this;
    }

    public void Release(string path) => _held.Remove(Path.GetFullPath(path));

    private void Check(string path)
    {
        if (_held.Contains(Path.GetFullPath(path)))
        {
            throw new IOException($"The process cannot access the file '{path}' because it is being used by another process.", unchecked((int)0x80070020));
        }
    }
}

/// <summary>Write steps that run an action as a chosen step arrives, then let it go ahead.</summary>
internal sealed class StepHook(Func<int, WriteStep, bool> at, Action act) : IWriteSteps
{
    private int _steps;

    public void Before(WriteStep step)
    {
        if (at(++_steps, step))
        {
            act();
        }
    }
}

/// <summary>Two write steps in turn: a look at the folder, then a full drive, say.</summary>
internal sealed class BothSteps(IWriteSteps first, IWriteSteps second) : IWriteSteps
{
    public void Before(WriteStep step)
    {
        first.Before(step);
        second.Before(step);
    }
}

/// <summary>Where the commit falls among a transaction's steps.</summary>
internal static class TransactionSteps
{
    /// <summary>The commit's save among <paramref name="steps"/>, the steps of a whole run, counted from 1: the step that makes the install <see cref="RecordState.Installed"/>.</summary>
    public static int CommitStep(IReadOnlyList<WriteStep> steps)
    {
        int firstHeldDelete = steps.ToList().FindIndex(step => step.Kind is WriteKind.Delete or WriteKind.SetAttributes && step.Path.EndsWith(KnownFiles.HeldSuffix, StringComparison.Ordinal));
        return firstHeldDelete < 0 ? steps.Count : firstHeldDelete;
    }
}

/// <summary>Transactions run on a bed as tests expect them to end.</summary>
internal static class BedRuns
{
    /// <summary>Installs <paramref name="plan"/>, which the test expects to end as <typeparamref name="T"/>.</summary>
    public static async Task<T> InstallAsAsync<T>(this TransactionBed bed, InstallPlan plan, CancellationToken cancellationToken)
        where T : InstallOutcome
    {
        InstallOutcome outcome = await bed.InstallAsync(plan, cancellationToken);
        return outcome as T ?? throw new AssertFailedException($"the install ended as {outcome}, not {typeof(T).Name}");
    }

    /// <summary>Installs <paramref name="plan"/>, which the test expects to commit.</summary>
    public static Task<InstallCommitted> CommitAsync(this TransactionBed bed, InstallPlan plan, CancellationToken cancellationToken) => bed.InstallAsAsync<InstallCommitted>(plan, cancellationToken);

    /// <summary>Installs <paramref name="plan"/> with the drive filling at its commit, after <see cref="TransactionBed.Steps"/> saw each step.</summary>
    public static async Task<InstallFailed> FailAtCommitAsync(this TransactionBed bed, InstallPlan plan, CancellationToken cancellationToken)
    {
        bed.Steps = new BothSteps(bed.Steps, DiskFullPoints.At(await bed.CommitStepAsync(plan, cancellationToken)));
        return await bed.InstallAsAsync<InstallFailed>(plan, cancellationToken);
    }

    /// <summary>Has the next transaction run <paramref name="look"/> as <paramref name="plan"/>'s commit arrives; the box gets the answer.</summary>
    public static async Task<StrongBox<T?>> LookAtCommitAsync<T>(this TransactionBed bed, InstallPlan plan, Func<TransactionBed, T> look, CancellationToken cancellationToken)
    {
        int commit = await bed.CommitStepAsync(plan, cancellationToken);
        StrongBox<T?> seen = new();
        bed.Steps = new StepHook((step, _) => step == commit, () => seen.Value = look(bed));
        return seen;
    }
}

#if WINDOWS
using SecondLight.Core.Games;
using SecondLight.Core.Gpu;
using SecondLight.Core.Library;
using SecondLight.Core.Net;
using SecondLight.Core.Platform;

namespace SecondLight.Cli;

/// <summary>
/// What <see cref="CliRoot"/> takes from its caller to compose a run: the process's own, or a test's, which replaces each for its
/// own reason. Windows' running programs, folder access, machine registry and free space are not here: the root always builds them.
/// </summary>
/// <param name="Http">Makes the one transport every request goes through: a test's serves fixtures, tests being offline.</param>
/// <param name="Gpu">The graphics adapters and the driver: a test's reports a card a runner has none of.</param>
/// <param name="Signatures">Checks the publishers' signatures on downloads: a test's passes fixtures no publisher signed.</param>
/// <param name="User">The current user's registry: a test's is never the real one of the machine it runs on.</param>
/// <param name="Time">The clock.</param>
/// <param name="Choices">The person's choices per game folder.</param>
/// <param name="Folders">The machine's known folders: the tool's data folder lies below the local app data folder.</param>
/// <param name="SystemFolder">Windows' <c>System32</c> folder, full.</param>
/// <param name="Service">Makes the run's one service over the host: a test's holds a job lock of its own.</param>
internal sealed record CliSeams(
    Func<HttpMessageHandler> Http,
    IGpuReader Gpu,
    ISignatureVerifier Signatures,
    IUserRegistry User,
    TimeProvider Time,
    IGameChoices Choices,
    HostFolders Folders,
    string SystemFolder,
    MakeService Service);

/// <summary>The run's one service over <paramref name="host"/>, told where a wait for the job lock is reported.</summary>
/// <param name="host">The service's seams, as the root composed them.</param>
/// <param name="waiting">Where a wait for the job lock is reported.</param>
internal delegate GameService MakeService(ServiceHost host, IProgress<JobWaiting> waiting);
#endif

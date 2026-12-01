using SecondLight.Core.Games;

namespace SecondLight.Cli;

/// <summary>What a run on a game folder needs of the process: the tool's data folder and the service.</summary>
/// <param name="DataFolder">The tool's data folder, full: the stored frame generation sets live below it (<see cref="Core.Routes.SettingNames.OwnFrameGenerationStore"/>).</param>
/// <param name="Service">Builds the one service of the run, telling it where a wait for the job lock is reported.</param>
internal sealed record CliHost(string DataFolder, Func<IProgress<JobWaiting>, GameService> Service);

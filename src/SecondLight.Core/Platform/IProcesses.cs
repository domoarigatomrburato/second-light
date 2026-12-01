namespace SecondLight.Core.Platform;

/// <summary>The processes running on the machine, so an install can refuse while the game runs.</summary>
public interface IProcesses
{
    /// <summary>Every running process this user can see, with its image path where it can be read.</summary>
    IReadOnlyList<RunningProcess> List();
}

/// <summary>
/// A running process: its id, and the full path of its executable image, whoever runs it (another user, elevated,
/// protected); null when the process has no image file or has gone, or its volume is mounted nowhere.
/// </summary>
public sealed record RunningProcess(int Id, string? ImagePath);

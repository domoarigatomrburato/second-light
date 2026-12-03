namespace SecondLight.Core.Platform;

/// <summary>One listing of the running programs, answered again and again: what several games are checked against at once.</summary>
/// <param name="listed">The listing.</param>
internal sealed class ListedProcesses(IReadOnlyList<RunningProcess> listed) : IProcesses
{
    /// <summary>What <paramref name="processes"/> lists now.</summary>
    public static ListedProcesses Of(IProcesses processes) => new(processes.List());

    public IReadOnlyList<RunningProcess> List() => listed;
}

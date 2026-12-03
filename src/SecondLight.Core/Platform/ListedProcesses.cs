namespace SecondLight.Core.Platform;

/// <summary>One listing of the running programs, answered again and again: what several games are checked against at once.</summary>
internal sealed class ListedProcesses(IReadOnlyList<RunningProcess> listed) : IProcesses
{
    public static ListedProcesses Of(IProcesses processes) => new(processes.List());

    public IReadOnlyList<RunningProcess> List() => listed;
}

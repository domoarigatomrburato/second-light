namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>
/// What a running game had loaded, written down while it ran (watch.md, "The sighting"); M7's watcher produces it.
/// <see cref="Refused"/> means the module list is unknown, never "none loaded"; <see cref="Graphics"/> is null when the list was
/// not looked at, which is not "none". <see cref="Ours"/> and <see cref="Missing"/> are file names, <see cref="Elsewhere"/> full
/// paths of files named as ours loaded from another folder.
/// </summary>
internal sealed record Sighting(
    DateTimeOffset At,
    string Exe,
    string? Refused,
    int Modules,
    IReadOnlyList<string> Ours,
    IReadOnlyList<string> Elsewhere,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string>? Graphics);

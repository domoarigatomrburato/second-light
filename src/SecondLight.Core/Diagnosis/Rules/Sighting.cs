namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>What a running game had loaded, written down while it ran (watch.md, "The sighting"); M7's watcher produces it.</summary>
/// <param name="At">When the module list was read.</param>
/// <param name="Exe">The process's image path.</param>
/// <param name="Refused">Why the module list could not be read: unknown, never "none loaded". Null when it was read.</param>
/// <param name="Modules">How many DLLs were mapped in.</param>
/// <param name="Ours">Our files' names loaded from our folder.</param>
/// <param name="Elsewhere">The paths of files named as ours loaded from another folder.</param>
/// <param name="Missing">Our files' names loaded from nowhere.</param>
/// <param name="Graphics">Null when the list was not looked at, which is not "none".</param>
internal sealed record Sighting(
    DateTimeOffset At,
    string Exe,
    string? Refused,
    int Modules,
    IReadOnlyList<string> Ours,
    IReadOnlyList<string> Elsewhere,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string>? Graphics);

namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>
/// A fault Windows recorded for the game (diagnosis.md, "The Windows crash record"), handed over already attributed to this
/// session and counted: the closing-fault exemption is applied before it gets here. Its module is a file name, or a full path
/// when the event gave one.
/// </summary>
internal sealed record WindowsFault(string Exe, string Module, string? Code, DateTimeOffset At);

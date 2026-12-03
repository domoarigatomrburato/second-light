namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A value a reader read off a log, with the line it came from, so a finding can cite it.</summary>
/// <typeparam name="T">The value's type.</typeparam>
/// <param name="Value">What the line says.</param>
/// <param name="Line">The line it was read from.</param>
internal sealed record Fact<T>(T Value, LogLine Line);

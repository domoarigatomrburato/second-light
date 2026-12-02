namespace SecondLight.Core.Install;

/// <summary>The names an install gives its own files that the record does not derive (<see cref="Records.RecordNames"/> holds those).</summary>
internal static class InstallNames
{
    /// <summary>An old original replaced by a newer one the game shipped; no restore ever touches it (a taken name gains <c>.2</c>, <c>.3</c> ...).</summary>
    public const string SupersededSuffix = ".second-light-superseded";
}

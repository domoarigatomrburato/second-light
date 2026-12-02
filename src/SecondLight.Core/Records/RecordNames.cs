namespace SecondLight.Core.Records;

/// <summary>The names the record holds or derives: the record's own file, the suffixes of what an install keeps beside a path, and the helper's folder.</summary>
internal static class RecordNames
{
    /// <summary>The install record, in the install folder.</summary>
    public const string InstallRecord = "second-light.json";

    /// <summary>The game's own file the tool replaced or removed, kept beside it; restored by uninstall.</summary>
    public const string BackupSuffix = ".second-light-backup";

    /// <summary>The game's <c>d3dcompiler_47.dll</c>, renamed so Windows' newer one loads; restored by uninstall as a backup.</summary>
    public const string DlssOffSuffix = ".dlss5-off";

    /// <summary>A file of the previous install, kept beside itself until the install over it commits; no longer loaded by ReShade.</summary>
    public const string HeldSuffix = ".second-light-held";

    /// <summary>An old original replaced by a newer one the game shipped; no restore ever touches it (a taken name gains <c>.2</c>, <c>.3</c> ...).</summary>
    public const string SupersededSuffix = ".second-light-superseded";

    /// <summary>
    /// The 32-bit feeder's helper folder, in the install folder: ours, never a game's. It is here, below the areas that read it,
    /// because Routes (the runtime walk) and the Library (the executable walk) skip it and may not reference Install.
    /// </summary>
    public const string HelperFolder = "host64";
}

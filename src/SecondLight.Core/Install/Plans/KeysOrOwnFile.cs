namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The settings a route needs in a config file that may be the person's: a file of theirs gets its keys set one by one, byte
/// exact, and uninstall puts them back; with none there, or one an earlier install of ours wrote, the route writes its own,
/// which uninstall deletes while it is as written.
/// </summary>
internal static class KeysOrOwnFile
{
    /// <summary>The steps setting <paramref name="keys"/> in <paramref name="section"/> of the file at <paramref name="path"/>, or placing <paramref name="generated"/> there.</summary>
    public static IEnumerable<PlanStep> At(FolderSurvey survey, string path, string? section, IEnumerable<(string Key, string Value)> keys, byte[] generated) =>
        survey.At(path) is { Ours: false }
            ? keys.Select(key => new SetConfigKey(path, section, key.Key, key.Value))
            : [PlaceFile.Generated(path, EntryClass.Component, generated)];
}

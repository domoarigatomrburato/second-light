using SecondLight.Core.Records;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The settings a route needs in a config file that may be the person's: a file of theirs gets its keys set one by one, byte
/// exact, and uninstall puts them back; with none there, or one an earlier install of ours wrote, the route writes its own,
/// which uninstall deletes while it is as written.
/// </summary>
internal static class KeysOrOwnFile
{
    /// <summary>
    /// The steps setting <paramref name="keys"/> in <paramref name="section"/> of the file at <paramref name="path"/>, or placing
    /// our own file there, recorded as <paramref name="entryClass"/>: the keys as setting them one by one writes them into an
    /// empty file.
    /// </summary>
    public static IEnumerable<PlanStep> At(FolderSurvey survey, string path, string? section, IEnumerable<(string Key, string Value)> keys, EntryClass entryClass) =>
        survey.Foreign(path)
            ? keys.Select(key => new SetConfigKey(path, section, key.Key, key.Value))
            : [PlaceFile.Generated(path, entryClass, Own(path, section, keys))];

    // Our own file: the keys set one by one into an empty file.
    private static byte[] Own(string path, string? section, IEnumerable<(string Key, string Value)> keys)
    {
        var own = IniText.ParseOwned(ReadOnlyMemory<byte>.Empty);
        foreach ((string key, string value) in keys)
        {
            _ = own.SetOwned(path, section, key, value);
        }

        return own.ToBytes();
    }
}

namespace SecondLight.Core.Install.Plans;

/// <summary>Another install's <c>ReShade.ini</c> holding the person's keys and overlay settings, which the feeder carries over.</summary>
/// <param name="Folder">The install folder's name, as the note says it.</param>
/// <param name="Keys">Its keys in <see cref="ReShadeIni.CarriedSections"/>, each with its section, in the file's order.</param>
internal sealed record OtherReShadeIni(string Folder, IReadOnlyList<(string Section, string Key, string Value)> Keys)
{
    /// <summary>
    /// The newest <c>ReShade.ini</c> among <paramref name="others"/> (install folders, full) that holds keys of
    /// <see cref="ReShadeIni.CarriedSections"/>, <paramref name="installFolder"/>'s own left out; one that cannot be read is
    /// passed over. Null when none does.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<OtherReShadeIni?> NewestAsync(string installFolder, IReadOnlyList<string> others, CancellationToken cancellationToken)
    {
        foreach (FileInfo file in Candidates(installFolder, others))
        {
            if (await ReadAsync(file, cancellationToken) is { } bytes && Carried(bytes) is { Count: > 0 } keys)
            {
                return new(Path.GetFileName(file.DirectoryName!), keys);
            }
        }

        return null;
    }

    // Each other install's ReShade.ini that is there, newest first.
    private static IEnumerable<FileInfo> Candidates(string installFolder, IReadOnlyList<string> others)
    {
        return others
            .Where(folder => !SharedPaths.Same(folder, installFolder))
            .Select(folder => new FileInfo(Path.Join(folder, PlanNames.ReShadeIni)))
            .Where(file => file.Exists)
            .OrderByDescending(file => file.LastWriteTimeUtc);
    }

    private static async Task<byte[]?> ReadAsync(FileInfo file, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(file.FullName, cancellationToken);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static List<(string Section, string Key, string Value)> Carried(byte[] bytes)
    {
        var ini = IniText.Parse(bytes);
        return [.. ReShadeIni.CarriedSections.SelectMany(section => ini.KeysIn(section).Select(pair => (section, pair.Key, pair.Value)))];
    }
}

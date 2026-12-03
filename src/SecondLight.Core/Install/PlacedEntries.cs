using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>One placed entry of a record as the game folder holds it: inside it, with its full path, or leading outside it.</summary>
/// <param name="Entry">The entry, as recorded.</param>
/// <param name="Full">Its full path; null for an entry leading outside the game folder, by its spelling or through a link: never followed.</param>
internal sealed record PlacedEntry(RecordEntry Entry, string? Full);

/// <summary>
/// A record's placed entries, the one way every reader of a layer's entries takes them: one per path, the first of two naming one
/// path (as <see cref="OwnedFiles"/> keeps it), in the record's order, each inside the game folder once every link is followed or
/// outside it.
/// </summary>
internal static class PlacedEntries
{
    /// <summary>The entries of <paramref name="owned"/>, those of <paramref name="layer"/> when given, inside or outside <paramref name="paths"/>' game folder.</summary>
    public static IEnumerable<PlacedEntry> Of(OwnedFiles owned, InstallPaths paths, RecordLayer? layer = null) =>
        owned.Entries
            .Where(at => layer is null || at.Entry.Layer == layer)
            .Select(at => new PlacedEntry(at.Entry, paths.Contains(at.Full) ? at.Full : null));

    /// <summary>The entries of <paramref name="layer"/> in <paramref name="owned"/>, the files of <paramref name="recorded"/>, over its own game folder; none without a readable record.</summary>
    public static IEnumerable<PlacedEntry> Of(OwnedFiles owned, RecordedInstall? recorded, RecordLayer layer) =>
        recorded is { Record: not null, GameFolder: { } folder } ? Of(owned, new InstallPaths(folder), layer) : [];

    /// <summary>The entries of <paramref name="layer"/> in <paramref name="recorded"/>, over its own game folder; none without a readable record.</summary>
    public static IEnumerable<PlacedEntry> Of(RecordedInstall? recorded, RecordLayer layer) => Of(new OwnedFiles(recorded), recorded, layer);
}

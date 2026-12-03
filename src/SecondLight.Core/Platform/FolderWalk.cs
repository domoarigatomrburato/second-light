namespace SecondLight.Core.Platform;

/// <summary>How far a walk goes: levels below its root, folders listed, and files matched.</summary>
internal sealed record WalkBounds(int MaxDepth, int MaxFolders, int MaxMatches = int.MaxValue);

/// <summary>The files a walk matched, how many folders it listed, and whether a bound ended it with something left unseen.</summary>
internal sealed record WalkResult<TFile>(List<TFile> Matches, int FoldersListed, bool StoppedEarly);

/// <summary>One folder as a walk lists it: its files and the subfolders it may enter, each in the walk's order.</summary>
internal sealed record WalkListing<TFile>(IReadOnlyList<TFile> Files, IReadOnlyList<string> Folders);

/// <summary>Whether a walk enters <paramref name="child"/>, a subfolder of <paramref name="parent"/>, which lies <paramref name="parentDepth"/> levels below the root.</summary>
internal delegate bool EntersFolder(string parent, int parentDepth, string child);

/// <summary>
/// A bounded walk of a folder tree: breadth first, each folder listed once, its matching files taken in listing order. Only
/// the bounds and the token end it; no clock does, so the same tree always gives the same answer.
/// </summary>
internal static class FolderWalk
{
    public static WalkResult<TFile> Run<TFile>(
        string root, WalkBounds bounds, Func<string, WalkListing<TFile>> list, EntersFolder enters, Func<TFile, bool> matches, CancellationToken cancellationToken)
    {
        List<TFile> matched = [];
        Queue<(string Path, int Depth)> pending = new([(root, 0)]);
        int listed = 0;
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (listed == bounds.MaxFolders)
            {
                return new(matched, listed, StoppedEarly: true);
            }

            (string folder, int depth) = pending.Dequeue();
            listed++;
            WalkListing<TFile> listing = list(folder);
            foreach (TFile file in listing.Files.Where(matches))
            {
                if (matched.Count == bounds.MaxMatches)
                {
                    return new(matched, listed, StoppedEarly: true);
                }

                matched.Add(file);
            }

            if (depth < bounds.MaxDepth)
            {
                foreach (string child in listing.Folders.Where(child => enters(folder, depth, child)))
                {
                    pending.Enqueue((child, depth + 1));
                }
            }
        }

        return new(matched, listed, StoppedEarly: false);
    }
}

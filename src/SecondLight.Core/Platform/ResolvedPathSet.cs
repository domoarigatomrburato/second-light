namespace SecondLight.Core.Platform;

/// <summary>Folders compared by their <see cref="ResolvedPath"/>, ignoring case: one folder reached two ways is in once.</summary>
/// <param name="resolver">The operation's memo; each set without one resolves on its own.</param>
internal sealed class ResolvedPathSet(PathResolver? resolver = null)
{
    private readonly HashSet<string> _resolved = [with(StringComparer.OrdinalIgnoreCase)];

    public ResolvedPathSet(IEnumerable<string> paths, PathResolver? resolver = null)
        : this(resolver)
    {
        foreach (string path in paths)
        {
            _ = Add(path);
        }
    }

    /// <summary>Adds the path; false when it resolves to one already in.</summary>
    public bool Add(string path) => _resolved.Add(Resolve(path));

    public bool Contains(string path) => _resolved.Contains(Resolve(path));

    private string Resolve(string path) => resolver is null ? ResolvedPath.Of(path) : resolver.Of(path);
}

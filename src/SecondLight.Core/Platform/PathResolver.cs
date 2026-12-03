namespace SecondLight.Core.Platform;

/// <summary>
/// <see cref="ResolvedPath"/> for one operation (a scan, a reload, an add, an update-all choice): each folder along the
/// paths is asked for its link once. Never kept longer, since a link can change between operations.
/// </summary>
internal sealed class PathResolver
{
    private readonly Dictionary<string, string?> _targets = [with(StringComparer.Ordinal)];

    private readonly Dictionary<string, string> _resolved = [with(StringComparer.Ordinal)];

    public string Of(string path)
    {
        if (!_resolved.TryGetValue(path, out string? resolved))
        {
            resolved = ResolvedPath.Of(path, Target);
            _resolved[path] = resolved;
        }

        return resolved;
    }

    private string? Target(string folder)
    {
        if (!_targets.TryGetValue(folder, out string? target))
        {
            target = ResolvedPath.Target(folder);
            _targets[folder] = target;
        }

        return target;
    }
}

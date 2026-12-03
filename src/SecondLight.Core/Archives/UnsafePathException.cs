namespace SecondLight.Core.Archives;

/// <summary>A name that Windows would read as outside its folder, as a device or as a stream.</summary>
public sealed class UnsafePathException : Exception
{
    internal UnsafePathException(string name, string reason)
        : base($"'{name}' {reason}") => Name = name;

    public string Name { get; }
}

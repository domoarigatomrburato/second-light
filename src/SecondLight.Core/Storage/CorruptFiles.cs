namespace SecondLight.Core.Storage;

/// <summary>How a damaged file of the tool's is kept: moved aside beside itself as evidence, never deleted.</summary>
internal static class CorruptFiles
{
    /// <summary>The suffix a damaged file gains: the store's files and an install record alike.</summary>
    public const string Suffix = ".corrupt";
}

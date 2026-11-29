using SecondLight.Core.Library.Stores;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Library;

/// <summary>What a person reads for a source.</summary>
internal static class Sources
{
    public static string Label(GameSource source) => Texts.Text($"Source{source}");
}

using SecondLight.Core.Library.Stores;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Library;

internal static class Sources
{
    public static string Label(GameSource source) => Texts.Text($"Source{source}");
}

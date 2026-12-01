using SecondLight.Core.Resources;

namespace SecondLight.Core.Storage;

/// <summary>Sizes in bytes, as people read them.</summary>
internal static class ByteSizes
{
    /// <summary>A size as people read it: "1.5 GB", "120 MB", "512 bytes".</summary>
    internal static string HumanSize(long bytes)
    {
        string[] units = ["SizeKilobytes", "SizeMegabytes", "SizeGigabytes", "SizeTerabytes"];
        double size = bytes;
        int unit = -1;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }
        return unit < 0 ? Texts.Format("SizeBytes", bytes) : Texts.Format(units[unit], size);
    }
}

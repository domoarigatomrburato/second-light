using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>Compatibility flags Windows applies to an executable, from one registry list.</summary>
/// <param name="Root">The hive: the current user's, or the machine's (all users).</param>
/// <param name="View">The registry view the value was found in.</param>
/// <param name="Flags">The flags, the <c>~</c> marker left out (<c>RUNASADMIN</c>).</param>
internal sealed record CompatibilityFlags(RegistryRoot Root, RegistryView View, IReadOnlyList<string> Flags)
{
    /// <summary>Whether the flags make every start of the executable elevated.</summary>
    public bool RunsAsAdministrator => Flags.Contains("RUNASADMIN", StringComparer.OrdinalIgnoreCase);
}

/// <summary>A ReShade Vulkan layer registered on one of the lists the Vulkan loader reads.</summary>
/// <param name="Root">The list: the current user's, or the machine's, which a program started as administrator reads alone.</param>
/// <param name="View">The registry view: the machine's 32-bit view is the list 32-bit programs read.</param>
/// <param name="Manifest">The registered manifest's full path, the value's name.</param>
/// <param name="Enabled">Whether the value is 0, which the loader reads as active; anything else, or no DWORD, is disabled.</param>
/// <param name="ManifestThere">Whether the manifest file is there.</param>
/// <param name="Fits64">Whether a 64-bit program can load it, by its DLL's name (a name saying neither 32 nor 64 fits either).</param>
/// <param name="Fits32">Whether a 32-bit program can load it.</param>
internal sealed record VulkanLayerRegistration(RegistryRoot Root, RegistryView View, string Manifest, bool Enabled, bool ManifestThere, bool Fits64, bool Fits32);

/// <summary>What ReShade's layer registrations mean for a game.</summary>
internal static class VulkanLayerReach
{
    /// <summary>
    /// Whether a layer a game of <paramref name="bits32"/> bits can load is active on the machine's list, the one list a game started
    /// as administrator reads (the loader skips the user's for an elevated process); a 32-bit game reads the machine's 32-bit view.
    /// </summary>
    public static bool ReachesElevated(this IEnumerable<VulkanLayerRegistration> layers, bool bits32) =>
        layers.Any(layer =>
            layer is { Root: RegistryRoot.LocalMachine, Enabled: true, ManifestThere: true }
            && layer.View == (bits32 ? RegistryView.Registry32 : RegistryView.Registry64)
            && (bits32 ? layer.Fits32 : layer.Fits64));
}

/// <summary>
/// The machine's facts the diagnosis reads (diagnosis.md, "Every log and file the tool reads"): an executable's compatibility flags
/// and ReShade's Vulkan layer registrations, through <see cref="IRegistry"/>.
/// </summary>
internal static class MachineFacts
{
    /// <summary>Where Windows keeps each executable's compatibility flags, a value named by the executable's full path.</summary>
    public const string CompatibilityLayers = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";

    // Every hive in both views: a 32-bit writer lands in the other view.
    private static readonly (RegistryRoot Root, RegistryView View)[] _flagLists =
    [
        (RegistryRoot.CurrentUser, RegistryView.Registry64), (RegistryRoot.CurrentUser, RegistryView.Registry32),
        (RegistryRoot.LocalMachine, RegistryView.Registry64), (RegistryRoot.LocalMachine, RegistryView.Registry32),
    ];

    // The lists the Vulkan loader reads: the user's, and the machine's in each view, the 32-bit one for 32-bit programs.
    private static readonly (RegistryRoot Root, RegistryView View)[] _layerLists =
    [
        (RegistryRoot.CurrentUser, RegistryView.Registry64), (RegistryRoot.LocalMachine, RegistryView.Registry64), (RegistryRoot.LocalMachine, RegistryView.Registry32),
    ];

    /// <summary>The compatibility flags set for the executable at <paramref name="executable"/>, a full path, on every list that sets any; one answer per list and flags.</summary>
    public static EvidenceReading<IReadOnlyList<CompatibilityFlags>> CompatibilityFlagsOf(IRegistry registry, string executable)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return EvidenceReading.Of<IReadOnlyList<CompatibilityFlags>>(() =>
        [
            .. _flagLists
                .Select(list => new CompatibilityFlags(list.Root, list.View, Words(registry.ReadString(list.Root, list.View, CompatibilityLayers, executable))))
                .Where(flags => flags.Flags.Count > 0)
                .DistinctBy(flags => (flags.Root, string.Join(' ', flags.Flags))),
        ]);
    }

    /// <summary>Every ReShade layer registered on the lists the Vulkan loader reads: a value naming a <c>.json</c> with <c>reshade</c> in its file name.</summary>
    public static EvidenceReading<IReadOnlyList<VulkanLayerRegistration>> VulkanLayers(IRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        var bits64 = LayerKind.Of(RegisteredLayer.VulkanLayer64);
        var bits32 = LayerKind.Of(RegisteredLayer.VulkanLayer32);
        return EvidenceReading.Of<IReadOnlyList<VulkanLayerRegistration>>(() =>
        [
            .. _layerLists.SelectMany(list => registry.ValueNames(list.Root, list.View, LayerKind.VulkanKey)
                .Where(IsReShadeManifest)
                .Select(name => new VulkanLayerRegistration(
                    list.Root,
                    list.View,
                    name,
                    registry.ReadDword(list.Root, list.View, LayerKind.VulkanKey, name) == 0,
                    DrivePaths.IsFile(name),
                    bits64.Fits(name),
                    bits32.Fits(name)))),
        ]);
    }

    private static bool IsReShadeManifest(string name)
    {
        string file = PathParts.FileName(name);
        return file.Contains("reshade", StringComparison.OrdinalIgnoreCase) && file.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
    }

    private static string[] Words(string? value) => [.. (value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(word => word != "~")];
}

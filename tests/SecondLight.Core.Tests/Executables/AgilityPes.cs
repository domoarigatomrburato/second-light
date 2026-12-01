namespace SecondLight.Core.Tests.Executables;

/// <summary>Executables asking Windows for a Direct3D 12 Agility SDK, and Windows' own runtime.</summary>
internal static class AgilityPes
{
    /// <summary>An executable asking for version <paramref name="version"/> at <paramref name="path"/>, its path read through a pointer.</summary>
    public static TestPe Requesting(uint version, string path)
    {
        TestPe pe = new();
        return pe.WithExports(("D3D12SDKVersion", TestPe.U32(version)), ("D3D12SDKPath", pe.PointerTo(path)));
    }

    /// <summary>Windows' own <c>D3D12Core.dll</c> at version <paramref name="version"/>.</summary>
    public static TestPe SystemCore(uint version) => new TestPe().WithExports(("D3D12SDKVersion", TestPe.U32(version)), ("D3D12SDKPath", "\0"u8.ToArray()));
}

using SecondLight.Core.Platform;

namespace SecondLight.Core.Library.Stores;

/// <summary>
/// The EA app's and Origin's games: every <c>Electronic Arts\&lt;game&gt;</c> key's <c>Install Dir</c>,
/// every folder under <c>Program Files\EA Games</c>, and the installed games of the EA app's encrypted
/// install file, which needs the machine's <paramref name="hardware"/> identity and is skipped when
/// that cannot tell it. Named after the folder.
/// </summary>
public sealed class EaSource(IRegistry registry, HostFolders folders, IHardwareIdentity hardware) : IGameSource
{
    private const string EaKey = @"SOFTWARE\Electronic Arts";

    private static readonly RegistryView[] _views = [RegistryView.Registry32, RegistryView.Registry64];

    public GameSource Source => GameSource.Ea;

    public async Task<IReadOnlyList<StoreGame>> FindAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<string> eaDesktop = await EaDesktopFoldersAsync(cancellationToken);
        FoundGames found = new(GameSource.Ea);
        foreach (string folder in RegistryFolders().Concat(DefaultFolders()).Concat(eaDesktop))
        {
            cancellationToken.ThrowIfCancellationRequested();
            found.Add(null, folder);
        }

        return found.Games;
    }

    private async Task<IReadOnlyList<string>> EaDesktopFoldersAsync(CancellationToken cancellationToken) =>
        folders.ProgramData is { } programData && await hardware.ReadAsync(cancellationToken) is { } identity
            ? await EaDesktopInstalls.FoldersAsync(programData, identity, cancellationToken)
            : [];

    private IEnumerable<string> RegistryFolders() =>
        _views.SelectMany(view => registry.SubKeyNames(RegistryRoot.LocalMachine, view, EaKey)
            .Select(game => registry.ReadString(RegistryRoot.LocalMachine, view, $@"{EaKey}\{game}", "Install Dir"))
            .OfType<string>());

    private IEnumerable<string> DefaultFolders() =>
        new[] { folders.ProgramFiles, folders.ProgramFilesX86 }
            .OfType<string>()
            .SelectMany(programs => DrivePaths.Subfolders(Path.Join(programs, "EA Games")));
}

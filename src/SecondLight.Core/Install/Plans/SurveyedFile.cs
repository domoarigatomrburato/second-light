using SecondLight.Core.Executables;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>What a file under one of ReShade's proxy names carries, when it is not the previous install's.</summary>
internal enum ProxyContent
{
    /// <summary>ReShade.</summary>
    ReShade,

    /// <summary>OptiScaler installed by hand.</summary>
    OptiScaler,

    /// <summary>DXVK.</summary>
    Dxvk,

    /// <summary>REFramework.</summary>
    Reframework,

    /// <summary>Special K, which can load ReShade itself.</summary>
    SpecialK,

    /// <summary>Anything else: the game's own file, Special K, another injector.</summary>
    Other,
}

/// <summary>What the survey reads of a file it looks at, besides whether it is ours.</summary>
[Flags]
internal enum SurveyReads
{
    /// <summary>Only whether it is there and ours.</summary>
    None = 0,

    /// <summary>What it carries, when it is not ours: a name ReShade loads as.</summary>
    Proxy = 1,

    /// <summary>Its architecture.</summary>
    Architecture = 2,

    /// <summary>Its file version.</summary>
    Version = 4,

    /// <summary>Which DLSS 5 fork it is: a Remix runtime's <c>d3d9.dll</c>.</summary>
    RemixFlavour = 8,
}

/// <summary>
/// A file the survey found: whether the previous install wrote it (and it is unchanged), and what its row asked to read of it.
/// </summary>
/// <param name="Ours">Listed as written by the previous install, its content as written.</param>
/// <param name="Content">For a ReShade proxy name not <paramref name="Ours"/>, what the file is; null for any other name, and for ours.</param>
internal sealed record SurveyedFile(bool Ours, ProxyContent? Content)
{
    /// <summary>Its architecture, where its row reads it; null otherwise, or when it is no Windows binary that says one.</summary>
    public Bitness? Architecture { get; init; }

    /// <summary>Its file version, where its row reads it; null otherwise, or when it carries none.</summary>
    public string? Version { get; init; }

    /// <summary>Whether it is an OptiScaler, by the name its version resource gives.</summary>
    public bool IsOptiScaler => Content == ProxyContent.OptiScaler;

    /// <summary>Which DLSS 5 fork it is, where its row reads it (a Remix runtime); null otherwise, or when it cannot be read.</summary>
    public RemixFlavour? Flavour { get; init; }

    /// <summary>The file at <paramref name="full"/>: ours or not by <paramref name="prior"/>, and each fact <paramref name="reads"/> asks for, read once.</summary>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file could not be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static async Task<SurveyedFile> ReadAsync(PriorInstall prior, string full, SurveyReads reads, CancellationToken cancellationToken)
    {
        bool ours = await prior.IsOursAsync(prior.At(full), full, cancellationToken);
        return new(ours, reads.HasFlag(SurveyReads.Proxy) && !ours ? await ContentAsync(full, cancellationToken) : null)
        {
            Architecture = reads.HasFlag(SurveyReads.Architecture) ? await PeImage.BitnessOfAsync(full, cancellationToken) : null,
            Version = reads.HasFlag(SurveyReads.Version) ? await VersionAsync(full, cancellationToken) : null,
            Flavour = reads.HasFlag(SurveyReads.RemixFlavour) ? await RemixNeuralPass.FlavourAsync(full, cancellationToken) : null,
        };
    }

    // What the file carries, in one read: OptiScaler and Special K DLLs may name ReShade, and ReShade names neither.
    private static async Task<ProxyContent> ContentAsync(string full, CancellationToken cancellationToken)
    {
        IReadOnlySet<string> marks = await ContentMarks.MarksAsync(full, cancellationToken);
        return marks.Contains(ContentMarks.OptiScaler) ? ProxyContent.OptiScaler
            : marks.Contains(ContentMarks.SpecialK) ? ProxyContent.SpecialK
            : marks.Contains(ContentMarks.ReShade) ? ProxyContent.ReShade
            : marks.Contains(ContentMarks.Dxvk) ? ProxyContent.Dxvk
            : marks.Contains(ContentMarks.Reframework) ? ProxyContent.Reframework
            : ProxyContent.Other;
    }

    /// <summary>The version stamped in the file at <paramref name="path"/>; null when there is none there, or it carries none or is not a Windows binary.</summary>
    internal static async Task<string?> VersionAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return File.Exists(path) && await Executable.FileVersionAsync(path, cancellationToken) is { Length: > 0 } version ? version : null;
        }
        catch (PeException)
        {
            return null;
        }
    }
}

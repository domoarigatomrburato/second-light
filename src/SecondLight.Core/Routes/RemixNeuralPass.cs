using System.Text;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;

namespace SecondLight.Core.Routes;

/// <summary>Which DLSS 5 fork a Remix runtime is, read from the option prefix it embeds (remix.md, "Which fork").</summary>
internal enum RemixFlavour
{
    /// <summary>Neither prefix: NVIDIA's own runtime, which has no neural pass.</summary>
    None,

    /// <summary><c>rtx.neuralRendering</c>: lunks' drop-in, and any runtime carrying both prefixes.</summary>
    Neural,

    /// <summary><c>rtx.neuralUplift</c> alone: Kim2091's GTA IV fork.</summary>
    Uplift,
}

/// <summary>
/// Whether a Remix runtime carries a neural pass, and which fork it is, read from the option prefix its community fork embeds
/// as plain ASCII (remix.md, "Which fork"): <c>rtx.neuralRendering</c> (lunks' drop-in) or <c>rtx.neuralUplift</c> (Kim2091's
/// GTA IV fork). NVIDIA's own runtime has neither. The file (150 to 230 MB) is read in 4 MiB chunks that overlap by the
/// longest marker, never held whole, and no further than the newer fork's marker. A runtime that cannot be read answers
/// nothing: the install names the file rather than asking for the swap.
/// </summary>
internal static class RemixNeuralPass
{
    // The newer fork's marker first: once it shows, the scan stops.
    private static readonly byte[][] _marks = [Encoding.ASCII.GetBytes("rtx.neuralRendering"), Encoding.ASCII.GetBytes("rtx.neuralUplift")];

    /// <summary>The runtime's <c>d3d9.dll</c> in <paramref name="trex"/>.</summary>
    public static string RuntimeOf(string trex) => Path.Join(trex, KnownFiles.D3d9);

    /// <summary>Which fork the runtime file at <paramref name="runtime"/> is; null when it is missing or cannot be read.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<RemixFlavour?> FlavourAsync(string runtime, CancellationToken cancellationToken)
    {
        try
        {
            await using FileStream file = new(runtime, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
            bool[] found = await ContentMarks.ScanAsync(file, _marks, marks => marks[0], cancellationToken);
            return found[0] ? RemixFlavour.Neural : found[1] ? RemixFlavour.Uplift : RemixFlavour.None;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The <c>rtx.conf</c> key that switches <paramref name="flavour"/>'s neural pass on; null for a runtime without one.</summary>
    public static string? EnableKey(RemixFlavour flavour) => flavour switch
    {
        RemixFlavour.Neural => "rtx.neuralRendering.enable",
        RemixFlavour.Uplift => "rtx.neuralUplift.enable",
        _ => null,
    };
}

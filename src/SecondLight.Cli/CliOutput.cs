using System.Globalization;
using SecondLight.Core.Games;
using SecondLight.Core.Install;

namespace SecondLight.Cli;

/// <summary>Where a run prints: standard output and error, and whether the output is a terminal.</summary>
/// <param name="Out">Standard output.</param>
/// <param name="Error">Standard error.</param>
/// <param name="Terminal">Whether standard output is a terminal, which progress updates in place.</param>
internal sealed record CliOutput(TextWriter Out, TextWriter Error, bool Terminal)
{
    /// <summary>The width the labels of the game's lines are padded to (<c>game    :</c>).</summary>
    public const int GameLabels = 8;

    /// <summary>One <c>label : value</c> line on standard output.</summary>
    /// <remarks>A value of several lines keeps its later lines under its first.</remarks>
    public void Line(string label, string value, int width = GameLabels) => Out.WriteLine($"{label.PadRight(width)}: {Indented(value, width + 2)}");

    /// <summary>A line on standard output under the values of the game's lines.</summary>
    public void Below(string value) => Out.WriteLine(new string(' ', GameLabels + 2) + Indented(value, GameLabels + 2));

    // value with each line after its first moved in by width.
    private static string Indented(string value, int width) => value.ReplaceLineEndings(Environment.NewLine + new string(' ', width));

    /// <summary><c>error: <paramref name="message"/></c> on standard error.</summary>
    public void Fail(string message) => Error.WriteLine("error: " + message);
}

/// <summary>Prints each line of the uninstall on standard output as it is done.</summary>
internal sealed class PrintedLines(TextWriter output) : IProgress<string>
{
    public void Report(string value) => output.WriteLine(value);
}

/// <summary>Says once, on standard error, that the run waits for the app's job.</summary>
internal sealed class WaitingLine(TextWriter error) : IProgress<JobWaiting>
{
    private int _said;

    public void Report(JobWaiting value)
    {
        if (Interlocked.Exchange(ref _said, 1) == 0)
        {
            error.WriteLine(value.Holder is { } holder ? $"waiting for the app to finish {holder}" : "waiting for the app to finish");
        }
    }
}

/// <summary>
/// The install's progress: on a terminal, one line updated in place; otherwise a line each time it reaches the next ten
/// percent, so a redirected log reads line by line.
/// </summary>
internal sealed class ProgressLines(CliOutput output) : IProgress<InstallProgress>
{
    private const int Tenth = 10;
    private const int Whole = 100;

    private readonly Lock _gate = new();
    private int _lastTenth = -1;
    private bool _inPlace;
    private int _width;

    public void Report(InstallProgress value)
    {
        int percent = value.Count > 0 ? Math.Clamp(value.Step * Whole / value.Count, 0, Whole) : 0;
        string line = string.Create(CultureInfo.InvariantCulture, $"  {percent,3}%  {value.Name}");
        lock (_gate)
        {
            if (output.Terminal)
            {
                // A shorter line covers what is left of the longer one before it.
                output.Out.Write("\r" + line.PadRight(_width));
                _width = line.Length;
                _inPlace = true;
            }
            else if (percent / Tenth > _lastTenth)
            {
                _lastTenth = percent / Tenth;
                output.Out.WriteLine(line);
            }
        }
    }

    /// <summary>Ends the line updated in place, so what follows starts on a line of its own.</summary>
    public void End()
    {
        lock (_gate)
        {
            if (_inPlace)
            {
                output.Out.WriteLine();
                _inPlace = false;
            }
        }
    }
}

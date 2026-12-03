using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Library.Protection;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>What <see cref="ReportReader"/> reads off a report's printed lines into the typed facts the diagnosis takes.</summary>
internal static class ReportFacts
{
    // The printed verdicts only the "install did not finish" branch gives (replay_report.UNFINISHED, the network ones included).
    private static readonly string[] _unfinished =
    [
        "The install never finished - install again.",
        "The install stopped for a reason of its own - see below.",
        "The drive was full - free up space and install again.",
        "The uninstall left files behind - close the game and uninstall again.",
        "The install stopped: Windows blocked the download - allow this tool through the firewall, then install again.",
        "The install stopped: the download kept being cut off - try another network or turn off the VPN/proxy, then install again.",
        "The install stopped: this PC could not look up the download server - check the connection, then install again.",
        "The install stopped: the download server could not be reached - try another network, then install again.",
        "The install stopped: the download server did not answer in time - try again later or from another network.",
    ];

    // What install's reader would answer, null for no record. Whether the install finished is not in a report: an install-stopped
    // verdict says it did not, else a "Last error" out of the installer. An install that did not finish left a record saying so
    // whether or not the list names one of its files (#438, #956: the network stopped it before it wrote any).
    public static ReportRecord Record(string? proxy, string printed, bool installerError, bool present)
    {
        bool unfinished = printed.Length > 0 ? _unfinished.Contains(printed, StringComparer.Ordinal) : installerError;
        InstallState? state = unfinished
            ? printed.StartsWith("The uninstall left files behind", StringComparison.Ordinal) ? InstallState.Removing : InstallState.Installing
            : present ? InstallState.Installed : null;
        return new(proxy, state);
    }

    public static ReportAnswers Answers(string? started, string? happened, string? expected) => new(started, happened, expected, Answer(started));

    // said_started (body.py:793), with the tool's own "it started and ran", or a plain "yes", read as ran: the template's
    // "yes / no / ..." untouched, and anything else, is no answer, "yes, but crashed when enabling neural rendering" (#035) included.
    private static PersonsAnswer Answer(string? started)
    {
        string said = started ?? "";
        bool Says(string words) => said.Contains(words, StringComparison.OrdinalIgnoreCase);
        return said switch
        {
            _ when Says("yes / no") => PersonsAnswer.None,
            _ when Says("never started") => PersonsAnswer.NeverStarted,
            _ when Says("closed itself") => PersonsAnswer.ClosedItself,
            _ when Says("started and ran") || said.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase) => PersonsAnswer.Ran,
            _ => PersonsAnswer.None,
        };
    }

    public static ReportMachine Machine(ReportHeader header) => new(
        header.ThisTool?.Contains("administrator", StringComparison.Ordinal) == true,
        [.. (header.StartsAsAdministrator ?? header.CompatibilityFlags ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Flags)]);

    // "RUNASADMIN HIGHDPIAWARE (per user)": the flags, and the list in brackets.
    private static ReportFlags Flags(string list)
    {
        int bracket = list.IndexOf('(', StringComparison.Ordinal);
        string flags = bracket < 0 ? list : list[..bracket];
        return new(list.Contains("(all users)", StringComparison.Ordinal), flags.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    // Reports from before the anti-cheat line: the product the executable's name belongs to, as the live tool finds it too.
    public static string? AntiCheatOf(string? exe) => exe is null ? null : AntiCheatMarkers.ProductOf(PathParts.FileName(exe));
}

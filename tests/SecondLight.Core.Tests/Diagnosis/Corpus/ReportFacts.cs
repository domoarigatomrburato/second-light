using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Library.Protection;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>What <see cref="ReportReader"/> reads off a report's printed lines into the typed facts the diagnosis takes.</summary>
internal static class ReportFacts
{
    public static ReportAnswers Answers(string? started, string? happened, string? expected) => new(started, happened, expected, Answer(started));

    public static ReportRecord Record(bool present, bool finished, string? proxy, string printed) => new(present, finished, proxy, RecordState(present, finished, printed));

    // said_started (body.py:793), with the tool's own "it started and ran" (and a plain yes) read as ran: the template's
    // "yes / no / ..." untouched, and anything else, is no answer.
    private static PersonsAnswer Answer(string? started)
    {
        string said = started ?? "";
        bool Says(string words) => said.Contains(words, StringComparison.OrdinalIgnoreCase);
        return said switch
        {
            _ when Says("yes / no") => PersonsAnswer.None,
            _ when Says("never started") => PersonsAnswer.NeverStarted,
            _ when Says("closed itself") => PersonsAnswer.ClosedItself,
            _ when Says("started and ran") || said.StartsWith("yes", StringComparison.OrdinalIgnoreCase) => PersonsAnswer.Ran,
            _ => PersonsAnswer.None,
        };
    }

    // An install that did not finish left a record saying so, whether or not the list names one of its files.
    private static ReportRecordState RecordState(bool present, bool finished, string printed) =>
        (finished, present) switch
        {
            (false, _) when printed.StartsWith("The uninstall left files behind", StringComparison.Ordinal) => ReportRecordState.Removing,
            (false, _) => ReportRecordState.Installing,
            (true, true) => ReportRecordState.Installed,
            _ => ReportRecordState.None,
        };

    public static ReportMachine Machine(ReportHeader header, IReadOnlyList<FolderLine> layers) => new(
        layers.Any(layer => layer.State.Contains("machine's list", StringComparison.Ordinal)),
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

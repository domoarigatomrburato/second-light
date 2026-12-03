using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Library.Emulators;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Library;

/// <summary>What a game's executable says: its architecture, whether Windows protects it, and its graphics API.</summary>
internal static class ExecutableFacts
{
    /// <summary>
    /// Reads <paramref name="executable"/> once into <paramref name="entry"/>. A file that is not an
    /// executable this tool reads is the entry's error. A protected one takes its architecture from
    /// the person's choice; a readable one ignores that choice. Without a chosen API, the entry's
    /// emulator decides what the imports really mean. The files <paramref name="record"/> (the install
    /// record found for the game, or null) lists beside it are not the game's evidence.
    /// </summary>
    public static async Task<GameEntry> ReadAsync(GameEntry entry, string executable, GameChoices? choices, ApiSearch search, RecordedInstall? record, CancellationToken cancellationToken)
    {
        ExecutableReading reading;
        try
        {
            reading = await Executable.ReadAsync(executable, cancellationToken);
        }
        catch (PeException e)
        {
            return entry with { Error = new GameReadError(GameReadFailure.Unreadable, e.Message) };
        }

        ApiDecision detected = await GraphicsApiDecision.DecideAsync(executable, reading, search, record, cancellationToken);
        GameEntry read = entry with
        {
            Detected = detected,
            Protected = reading is ProtectedExecutable,
            Bitness = reading is ReadableExecutable readable ? readable.Bitness : null,
        };
        return WithChoices(read, choices);
    }

    /// <summary>
    /// A saved entry as a scan would find it today without reading its executable again: the emulator by its one rule, then
    /// the person's choices.
    /// </summary>
    public static GameEntry Rederive(GameEntry entry, GameChoices? choices) =>
        WithChoices(entry with { Emulator = entry.Executable is { } executable ? EmulatorProfiles.For(executable, entry.Source) : null }, choices);

    /// <summary>
    /// Applies the person's choices to an entry whose executable was read: the chosen API, else the
    /// automatic one by the entry's emulator; and for a protected executable, the chosen
    /// architecture. An entry whose executable was not read is returned as it is.
    /// </summary>
    public static GameEntry WithChoices(GameEntry entry, GameChoices? choices)
    {
        if (entry.Detected is not { } detected)
        {
            return entry;
        }

        GameEntry chosen = WithApi(entry, detected, choices?.ChosenApi);
        return chosen.Protected ? chosen with { Bitness = choices?.Bitness } : chosen;
    }

    // The import table can lie: R.U.S.E. links D3D11 and renders with D3D9, so a choice made by hand wins.
    private static GameEntry WithApi(GameEntry entry, ApiDecision detected, GraphicsApi? chosen)
    {
        if (chosen is { } api)
        {
            return entry with { Api = api, ApiExplanation = Texts.Format("GameApiSetByHand", ApiNames.Of(detected.Api)), Detected = detected, ApiSetByHand = true };
        }

        (GraphicsApi automatic, string explanation) = EmulatorApi.Automatic(detected, entry.Emulator);
        return entry with { Api = automatic, ApiExplanation = explanation, Detected = detected, ApiSetByHand = false };
    }
}

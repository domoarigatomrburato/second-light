using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>The renodx route's own keys in <c>ReShade.ini</c> (routes.md, the renodx row): ShortFuse's add-on keeps its settings in its own section.</summary>
internal static class ShortFuseRoute
{
    private const string Section = "RENODX-DLSS";
    private const string HookStage = "DirectNeuralRenderingHookStage";

    // The stage that hooks nothing yet: the overlay switches neural rendering on.
    private const string HookOff = "0";

    /// <summary>
    /// Neural rendering asked for up front only when absent, so a deliberate off survives; a game that closes itself at start
    /// begins with the hook off, a stage the person set otherwise left alone, each said in a note.
    /// </summary>
    public static Action<IniText> Ini(PlanDraft draft) => ini =>
    {
        _ = ini.SetIfAbsent(Section, "NeuralRenderingEnabled", "1");
        string executable = draft.Request.Facts.ExecutableName;
        if (RouteComponents.StartsHookOff(executable))
        {
            string? stage = ini.Value(Section, HookStage);
            if (stage is null)
            {
                _ = ini.Set(Section, HookStage, HookOff);
            }

            draft.Notes.Add(Texts.Format(stage is null or HookOff ? "PlanNoteHookStageSet" : "PlanNoteHookStageKept", executable));
        }
    };
}

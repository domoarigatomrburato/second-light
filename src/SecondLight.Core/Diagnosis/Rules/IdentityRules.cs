using SecondLight.Core.Install;

namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>Step 1 of the ladder, the identity of the folder.</summary>
internal static class IdentityRules
{
    private static readonly VerdictKind _nothing = VerdictCatalogue.Get("install.nothing");
    private static readonly FindingKind _nothingOfOurs = FindingCatalogue.Get("install.nothing-of-ours");

    /// <summary>
    /// 1.1: no record and none of our markers. A folder that could not be listed says nothing about markers, and a failure note of
    /// an install that crashed is 1.1's other half (<c>install.crashed</c>).
    /// </summary>
    public static Rule NothingOfOurs { get; } = new(
        "identity.nothing-of-ours",
        weighing => weighing.Input.Install.Folder.Evidence is { Recorded: null, Listed: true, Markers.Count: 0 } folder
            && folder.FailureNote is not { Kind: FailureKind.Unexpected },
        _ => new(Verdict.Of(_nothing), [Finding.Of(_nothingOfOurs, FindingLevel.Bad, null)], NeverRan: true));
}

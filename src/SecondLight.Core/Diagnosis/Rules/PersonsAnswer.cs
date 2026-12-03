namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>The person's answer to "did the game start?" (diagnosis.md, "The person's answer").</summary>
internal enum PersonsAnswer
{
    /// <summary>No answer, or the report template's line left untouched.</summary>
    None,
    Ran,
    ClosedItself,
    NeverStarted,
}

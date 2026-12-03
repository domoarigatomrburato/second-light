namespace SecondLight.Core.Library;

public enum GameReadFailure
{
    NoExecutable,

    /// <summary>The executable is not one this tool can read.</summary>
    Unreadable,
}

/// <summary>Why a game's executable could not be read, in words.</summary>
public sealed record GameReadError(GameReadFailure Failure, string Explanation);

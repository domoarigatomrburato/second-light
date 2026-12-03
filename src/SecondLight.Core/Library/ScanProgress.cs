using SecondLight.Core.Library.Stores;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Library;

public abstract record ScanProgress
{
    private protected ScanProgress()
    {
    }

    public abstract string Explain();
}

/// <summary>A source is about to be asked for its games.</summary>
public sealed record ScanningSource(GameSource Source) : ScanProgress
{
    public override string Explain() => Texts.Format("ScanSource", Sources.Label(Source));
}

/// <summary>Game <paramref name="Number"/> of <paramref name="Total"/> is about to be read.</summary>
public sealed record ReadingGame(int Number, int Total, string Name) : ScanProgress
{
    public override string Explain() => Texts.Format("ScanReadingGame", Number, Total, Name);
}

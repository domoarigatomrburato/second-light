namespace SecondLight.Cli.Tests;

/// <summary>Whole printed outputs, compared with the expected ones checked in under <c>Transcripts</c>.</summary>
internal static class Transcripts
{
    /// <summary>The exit code and both streams as one text, as the transcript files hold them.</summary>
    public static string Of(CliResult result) => $"exit: {result.Code}\n--- out\n{result.Out}--- err\n{result.Error}";

    /// <summary>Asserts that <paramref name="result"/> prints exactly the transcript <paramref name="name"/>.</summary>
    public static void AssertSame(string name, CliResult result)
    {
        string expected = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Transcripts", name + ".txt")).ReplaceLineEndings("\n");
        Assert.AreEqual(expected, Of(result), $"transcript {name}; printed:\n{Of(result)}");
    }
}

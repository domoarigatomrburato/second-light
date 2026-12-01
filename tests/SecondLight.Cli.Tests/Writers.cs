namespace SecondLight.Cli.Tests;

/// <summary>Standard output that presses Ctrl+C the first time it is given text holding <paramref name="marker"/>: the install's progress by default.</summary>
internal sealed class CtrlCOn(CancellationTokenSource cancel, string marker = "%") : StringWriter
{
    public override void Write(string? value)
    {
        Press(value);
        base.Write(value);
    }

    public override void WriteLine(string? value)
    {
        Press(value);
        base.WriteLine(value);
    }

    private void Press(string? value)
    {
        if (value?.Contains(marker, StringComparison.Ordinal) == true)
        {
            cancel.Cancel();
        }
    }
}

/// <summary>Standard error that tells the test when a line has been written.</summary>
internal sealed class WatchedLines : StringWriter
{
    private readonly TaskCompletionSource _written = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes once a line has been written.</summary>
    public Task Written => _written.Task;

    public override void WriteLine(string? value)
    {
        base.WriteLine(value);
        _ = _written.TrySetResult();
    }
}

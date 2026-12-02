using SecondLight.Cli.Tests;

namespace SecondLight.Tests;

/// <summary>
/// The command line's warm-up: one install of the default route and its removal, as a process composes them, before the first
/// test. On the laptop (2026-12-02) the first test of two gate runs, a check one time and an install the other, took 11 and 24
/// seconds against under one alone, while the Core suite and a fresh build loaded every core.
/// </summary>
public sealed partial class NoNetwork
{
    static partial void AddWarmUps(List<Func<TestContext, Task>> warmUps) => warmUps.Add(InstallAndRemoveAsync);

    private static async Task InstallAndRemoveAsync(TestContext context)
    {
        using CliBed bed = new(context);
#if WINDOWS
        CliRunOptions options = new() { Host = bed.Windows() };
#else
        CliRunOptions options = new();
#endif
        _ = await bed.RunAsync(options, context.CancellationToken, bed.Root);
        _ = await bed.RunAsync(options, context.CancellationToken, bed.Root, "--remove");
    }
}

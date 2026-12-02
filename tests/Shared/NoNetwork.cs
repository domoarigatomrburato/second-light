using System.Net;

namespace SecondLight.Tests;

/// <summary>
/// Unit tests run offline. Every default <see cref="HttpClient"/> goes through a proxy nobody
/// listens on, so a stray request fails instead of reaching a real server. A backstop only: code
/// that talks to the network takes its <see cref="HttpMessageHandler"/> from the caller.
/// The one assembly initializer of every test project, so it also runs the project's warm-ups.
/// </summary>
[TestClass]
public sealed partial class NoNetwork
{
    [AssemblyInitialize]
    public static async Task BlockNetwork(TestContext context)
    {
        HttpClient.DefaultProxy = new WebProxy("http://127.0.0.1:1");
        List<Func<TestContext, Task>> warmUps = [];
        AddWarmUps(warmUps);
        foreach (Func<TestContext, Task> warmUp in warmUps)
        {
            await warmUp(context);
        }
    }

    /// <summary>
    /// What a test project runs once before its first test, outside the tests' 5 seconds: the first run of a long path pays
    /// its JIT and first use, which a loaded machine stretches past the limit for whichever test comes first. None unless the
    /// project implements it.
    /// </summary>
    static partial void AddWarmUps(List<Func<TestContext, Task>> warmUps);
}

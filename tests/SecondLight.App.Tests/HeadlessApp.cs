using Avalonia;
using Avalonia.Headless;
using SecondLight.App.Tests;

[assembly: AvaloniaTestApplication(typeof(HeadlessApp))]

namespace SecondLight.App.Tests;

/// <summary>
/// The app on Avalonia's headless platform: nothing opens on the desktop. Every UI test shares
/// one session per test assembly, through <see cref="Session"/>.
/// </summary>
internal static class HeadlessApp
{
    public static HeadlessUnitTestSession Session =>
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(HeadlessApp).Assembly);

    public static AppBuilder BuildAvaloniaApp() => Program.Configure().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

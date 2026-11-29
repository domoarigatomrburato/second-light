using SecondLight.ViewModels;

namespace SecondLight.App;

/// <summary>
/// Builds the object graph.
/// </summary>
internal static class CompositionRoot
{
    public static MainWindow CreateMainWindow() => new() { DataContext = new MainWindowViewModel() };
}
